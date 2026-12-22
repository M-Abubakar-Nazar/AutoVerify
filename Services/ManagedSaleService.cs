using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;

namespace AutoVerifyMVC.Services;

public sealed class ManagedSaleService(ApplicationDbContext db, INotificationService notifications, UserManager<ApplicationUser> userManager) : IManagedSaleService
{
    public async Task<(bool Succeeded, string Message)> RequestAsync(int listingId, string sellerId, bool accepted, CancellationToken cancellationToken = default)
    {
        if (!accepted) return (false, "Accept the bilingual draft agreement before requesting managed selling.");
        var listing = await db.CarListings.FirstOrDefaultAsync(item => item.Id == listingId && item.SellerId == sellerId && item.Status == "Available", cancellationToken);
        if (listing is null) return (false, "Choose one of your available published listings.");
        var active = await db.ManagedSaleCases.AnyAsync(item => item.CarListingId == listingId && item.Status != "Sold" && item.Status != "Cancelled" && item.Status != "Expired" && item.Status != "Unsold" && item.Status != "EstimateDeclined" && item.Status != "ClosedWithSellerCharge", cancellationToken);
        if (active) return (false, "This listing already has an active managed-sale request.");
        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        active = await db.ManagedSaleCases.AnyAsync(item => item.CarListingId == listingId && item.Status != "Sold" && item.Status != "Cancelled" && item.Status != "Expired" && item.Status != "Unsold" && item.Status != "EstimateDeclined" && item.Status != "ClosedWithSellerCharge", cancellationToken);
        if (active) return (false, "This listing already has an active managed-sale request.");
        var managedCase = new ManagedSaleCase
        {
            CarListingId = listingId, SellerId = sellerId, Status = "EvaluationRequested",
            AgreementVersion = ManagedSaleAgreement.CurrentVersion,
            AgreementLanguageVersion = "en-ur-v1", AgreementAcceptedAtUtc = now,
            CreatedAtUtc = now, LastChangedAtUtc = now, LastChangedById = sellerId
        };
        db.ManagedSaleCases.Add(managedCase);
        Stamp(managedCase, sellerId, $"Seller accepted bilingual agreement {ManagedSaleAgreement.CurrentVersion}.", "AgreementAccepted");
        if (!await SaveIfCurrentAsync(cancellationToken)) return (false, "This case changed concurrently. Refresh and review its current status.");
        await transaction.CommitAsync(cancellationToken);
        await notifications.SendAsync(sellerId, "ManagedSaleAgreementAccepted", "Your bilingual agreement acceptance and managed-sale request were recorded.", "ManagedSaleCase", managedCase.Id, cancellationToken);
        return (true, "Request and agreement acceptance recorded. Admin will prepare a preliminary evaluation.");
    }

    public async Task<IReadOnlyList<ManagedSaleCase>> GetSellerCasesAsync(string sellerId, CancellationToken cancellationToken = default) =>
        await QueryCases().Where(item => item.SellerId == sellerId).OrderByDescending(item => item.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ManagedSaleCase>> GetAdminCasesAsync(CancellationToken cancellationToken = default) =>
        await QueryCases().OrderByDescending(item => item.CreatedAtUtc).Take(100).ToListAsync(cancellationToken);

    private IQueryable<ManagedSaleCase> QueryCases() => db.ManagedSaleCases.AsNoTracking().Include(item => item.CarListing).Include(item => item.Activities);

    public async Task<(bool Succeeded, string Message)> EvaluateAsync(int caseId, decimal marketValue, string adminId, CancellationToken cancellationToken = default)
    {
        if (marketValue <= 0) return (false, "Enter a positive estimated market value.");
        var item = await db.ManagedSaleCases.FirstOrDefaultAsync(row => row.Id == caseId && row.Status == "EvaluationRequested", cancellationToken);
        if (item is null) return (false, "This case is no longer awaiting evaluation.");
        item.EstimatedMarketValue = marketValue;
        var askingGuide = ManagedSalePricingRules.CalculateSuggestedAskingPriceRange(marketValue);
        item.SuggestedAskMinimum = askingGuide.Minimum;
        item.SuggestedAskMaximum = askingGuide.Maximum;
        item.EvaluationAtUtc = DateTime.UtcNow;
        item.Status = "AwaitingSellerAcceptance";
        Stamp(item, adminId, "Admin saved preliminary estimated value and 4–5% suggested asking guide.");
        if (!await SaveIfCurrentAsync(cancellationToken)) return (false, "This case changed concurrently. Refresh and review its current status.");
        await notifications.SendAsync(item.SellerId, "ManagedSaleEvaluationReady", $"Preliminary market estimate: PKR {marketValue:N0}; suggested asking-price guide: PKR {item.SuggestedAskMinimum:N0}–{item.SuggestedAskMaximum:N0}. Physical inspection may change it.", "ManagedSaleCase", item.Id, cancellationToken);
        return (true, "Evaluation saved and seller notified.");
    }

    public async Task<(bool Succeeded, string Message)> RespondToEstimateAsync(int caseId, string sellerId, bool accept, decimal? askingPrice, CancellationToken cancellationToken = default)
    {
        var item = await db.ManagedSaleCases.FirstOrDefaultAsync(row => row.Id == caseId && row.SellerId == sellerId && row.Status == "AwaitingSellerAcceptance", cancellationToken);
        if (item is null) return (false, "This case is not awaiting your response.");
        item.SellerAcceptedEstimate = accept;
        item.SellerAcceptedEstimateAtUtc = DateTime.UtcNow;
        if (accept)
        {
            if (askingPrice is null || item.SuggestedAskMinimum is null || item.SuggestedAskMaximum is null || askingPrice < item.SuggestedAskMinimum || askingPrice > item.SuggestedAskMaximum)
                return (false, "Choose an asking price within the suggested 4–5% guide.");
            item.Status = "InspectionPending";
            item.AcceptedAskingPrice = askingPrice;
        }
        else item.Status = "EstimateDeclined";
        Stamp(item, sellerId, accept ? $"Seller accepted the evaluation guide and chose PKR {askingPrice:N0}." : "Seller declined the preliminary estimate.");
        if (!await SaveIfCurrentAsync(cancellationToken)) return (false, "This case changed concurrently. Refresh and review its current status.");
        return (true, accept ? "Estimate accepted. Admin will arrange a physical inspection." : "You declined the preliminary estimate.");
    }

    public async Task<(bool Succeeded, string Message)> RespondToExtensionAsync(int caseId, string sellerId, bool accept, CancellationToken cancellationToken = default)
    {
        var item = await db.ManagedSaleCases
            .Include(row => row.CarListing)
            .Include(row => row.Activities)
            .FirstOrDefaultAsync(row => row.Id == caseId && row.SellerId == sellerId && row.Status == "ActiveMarketing", cancellationToken);
        if (item is null || item.CarListing.Status == "Sold")
            return (false, "This case is not eligible for an extension decision.");
        if (item.MarketingStartedAtUtc is not DateTime started)
            return (false, "Managed marketing has not started for this case.");

        var now = DateTime.UtcNow;
        var reminderOpensAt = started.AddDays(28);
        var deadline = started.AddDays(30);
        if (now < reminderOpensAt)
            return (false, "The 15-day extension decision opens on Day 28 of the managed-sale period.");
        if (now >= deadline)
            return (false, "The decision deadline for the 15-day extension has passed.");
        if (item.Activities.Any(a => a.EventType is "ExtensionAccepted" or "ExtensionDeclined"))
            return (false, "Your extension decision has already been recorded.");

        var eventType = accept ? "ExtensionAccepted" : "ExtensionDeclined";
        var deadlineLocal = PakistanTime.ToPakistanTime(deadline).ToString("MMM d, yyyy h:mm tt");
        var reason = accept
            ? $"Seller accepted the additional 15-day free extension (effective after {deadlineLocal} PKT if unsold)."
            : $"Seller declined the additional 15-day free extension; managed mandate ends on {deadlineLocal} PKT.";
        Stamp(item, sellerId, reason, eventType);
        if (!await SaveIfCurrentAsync(cancellationToken))
            return (false, "This case changed concurrently. Refresh and review its current status.");

        var notificationType = accept ? "ManagedSaleExtensionAccepted" : "ManagedSaleExtensionDeclined";
        var notificationMessage = accept
            ? $"You accepted the additional 15-day free listing and Sell It For Me extension. If your vehicle remains unsold on {deadlineLocal} PKT, the 15-day extension will activate automatically."
            : $"You declined the additional 15-day extension. Your Sell It For Me mandate will end on {deadlineLocal} PKT if unsold.";
        await notifications.SendAsync(sellerId, notificationType, notificationMessage, "ManagedSaleCase", item.Id, cancellationToken);
        return (true, accept ? "Additional 15-day extension accepted." : "Additional 15-day extension declined.");
    }

    public async Task<(bool Succeeded, string Message)> RequestCancellationAsync(int caseId, string sellerId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) return (false, "Enter a reason for the cancellation request.");
        var item = await db.ManagedSaleCases.FirstOrDefaultAsync(row => row.Id == caseId && row.SellerId == sellerId && (row.Status == "ActiveMarketing" || row.Status == "ExtendedFreePeriod") && row.CancellationRequestedAtUtc == null, cancellationToken);
        if (item is null) return (false, "Only an active managed-sale mandate can be cancelled.");
        item.CancellationRequestedAtUtc = DateTime.UtcNow;
        item.CancellationRequestReason = reason.Trim();
        Stamp(item, sellerId, reason.Trim(), "CancellationRequested");
        if (!await SaveIfCurrentAsync(cancellationToken)) return (false, "This case changed concurrently. Refresh and review its current status.");
        await notifications.SendAsync(sellerId, "ManagedSaleCancellationRequested", "Your cancellation request has been recorded for Admin review. The applicable outcome will be classified once.", "ManagedSaleCase", item.Id, cancellationToken);
        return (true, "Cancellation request recorded for Admin review.");
    }

    public async Task<(bool Succeeded, string Message)> ReportIndependentSaleAsync(int caseId, string sellerId, string reason, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) return (false, "Enter the independent sale details for Admin review.");
        var item = await db.ManagedSaleCases.FirstOrDefaultAsync(row => row.Id == caseId && row.SellerId == sellerId && (row.Status == "ActiveMarketing" || row.Status == "ExtendedFreePeriod") && row.IndependentSaleReportedAtUtc == null, cancellationToken);
        if (item is null) return (false, "This case is not available for an independent-sale report.");
        item.IndependentSaleReportedAtUtc = DateTime.UtcNow;
        item.IndependentSaleReportReason = reason.Trim();
        Stamp(item, sellerId, reason.Trim(), "IndependentSaleReported");
        if (!await SaveIfCurrentAsync(cancellationToken)) return (false, "This case changed concurrently. Refresh and review its current status.");
        foreach (var admin in await userManager.GetUsersInRoleAsync("Administrator"))
            await notifications.SendAsync(admin.Id, "ManagedSaleIndependentSaleReported", $"Seller reported an independent sale for case #{item.Id}. Admin must classify the single applicable outcome. {item.IndependentSaleReportReason}", "ManagedSaleCase", item.Id, cancellationToken);
        return (true, "Independent sale reported for Admin classification. Admin will mark the listing sold when recording the outcome.");
    }

    public async Task<(bool Succeeded, string Message)> CompletePhysicalInspectionAsync(int caseId, string adminId, CancellationToken cancellationToken = default)
    {
        var item = await db.ManagedSaleCases.Include(row => row.CarListing).FirstOrDefaultAsync(row => row.Id == caseId && row.Status == "InspectionPending", cancellationToken);
        if (item is null) return (false, "This case is not awaiting physical inspection.");
        if (item.CarListing.EngineCapacityCc is not int cc) return (false, "Enter the vehicle engine CC before calculating its inspection expense.");
        item.InspectionExpense = InspectionFeeCalculator.Calculate(item.CarListing).Fee;
        item.MarketingStartedAtUtc = DateTime.UtcNow;
        item.MandateEndsAtUtc = item.MarketingStartedAtUtc.Value.AddDays(30);
        item.Status = "ActiveMarketing";
        Stamp(item, adminId, "Admin recorded the physical inspection expense and began the initial 30-day managed mandate.");
        if (!await SaveIfCurrentAsync(cancellationToken)) return (false, "This case changed concurrently. Refresh and review its current status.");
        CarRepository.InvalidatePublicListings();
        await notifications.SendAsync(item.SellerId, "ManagedSaleMarketingStarted", $"Managed marketing has started. Recorded inspection expense: PKR {item.InspectionExpense:N0}. The initial mandate lasts 30 days, with an optional 15-day free extension offered on Day 28 if unsold.", "ManagedSaleCase", item.Id, cancellationToken);
        return (true, "Physical inspection expense recorded and managed marketing started.");
    }

    public async Task<(bool Succeeded, string Message)> RecordSaleAsync(int caseId, decimal salePrice, string adminId, CancellationToken cancellationToken = default)
    {
        var item = await db.ManagedSaleCases.Include(row => row.CarListing).FirstOrDefaultAsync(row => row.Id == caseId && (row.Status == "ActiveMarketing" || row.Status == "ExtendedFreePeriod"), cancellationToken);
        if (item is null) return (false, "Only an active managed-sale case can be settled.");
        ManagedSaleCommissionQuote quote;
        try { quote = ManagedSaleCommissionCalculator.Calculate(salePrice, item.InspectionExpense); }
        catch (ArgumentOutOfRangeException) { return (false, "Enter a valid cleared sale amount."); }
        if (quote.SellerNetPayout < 0) return (false, "Sale amount is below the recorded company deduction; settlement was not recorded.");
        item.SalePrice = quote.SalePrice;
        item.BuyerPaymentClearedAtUtc = DateTime.UtcNow;
        item.CommissionRate = quote.Rate;
        item.PercentageCommission = quote.PercentageCommission;
        item.GrossCompanyDeduction = quote.GrossCompanyDeduction;
        item.SellerNetPayout = quote.SellerNetPayout;
        item.PayoutDueAtUtc = DateTime.UtcNow.AddDays(1);
        item.SettlementStatus = "PayoutDue";
        item.Status = "Sold";
        item.CarListing.Status = "Sold";
        Stamp(item, adminId, $"Admin recorded cleared buyer funds at PKR {salePrice:N0} and the commission/payout breakdown.");
        if (!await SaveIfCurrentAsync(cancellationToken)) return (false, "This case changed concurrently. Refresh and review its current status.");
        CarRepository.InvalidatePublicListings();
        await notifications.SendAsync(item.SellerId, "ManagedSaleSettlementRecorded", $"Cleared sale PKR {salePrice:N0}; rate {quote.Rate:P2}; percentage commission PKR {quote.PercentageCommission:N0}; gross deduction PKR {quote.GrossCompanyDeduction:N0}; inspection expense PKR {quote.InspectionExpense:N0}; net payout PKR {quote.SellerNetPayout:N0}, due within one day.", "ManagedSaleCase", item.Id, cancellationToken);
        return (true, "Cleared sale and commission breakdown recorded; payout due within one day.");
    }

    public async Task<(bool Succeeded, string Message)> RecordPayoutAsync(int caseId, string adminId, CancellationToken cancellationToken = default)
    {
        var item = await db.ManagedSaleCases.FirstOrDefaultAsync(row => row.Id == caseId && row.Status == "Sold" && row.SettlementStatus == "PayoutDue", cancellationToken);
        if (item is null) return (false, "This case has no payout waiting to be recorded.");
        item.PaidOutAtUtc = DateTime.UtcNow;
        item.SettlementStatus = "PaidOut";
        Stamp(item, adminId, "Admin recorded the seller payout.");
        if (!await SaveIfCurrentAsync(cancellationToken)) return (false, "This payout was processed by another administrator. Refresh the case.");
        await notifications.SendAsync(item.SellerId, "ManagedSalePayoutRecorded", $"Seller payout of PKR {item.SellerNetPayout:N0} has been recorded.", "ManagedSaleCase", item.Id, cancellationToken);
        return (true, "Payout recorded.");
    }

    public async Task<(bool Succeeded, string Message)> CloseWithSellerChargeAsync(int caseId, string eventType, string reason, string adminId, CancellationToken cancellationToken = default)
    {
        if (eventType is not ("IndependentSale" or "VoluntaryCancellation") || string.IsNullOrWhiteSpace(reason))
            return (false, "Choose one defined closure event and record its reason.");
        var item = await db.ManagedSaleCases.Include(row => row.CarListing).FirstOrDefaultAsync(row => row.Id == caseId && (row.Status == "ActiveMarketing" || row.Status == "ExtendedFreePeriod"), cancellationToken);
        if (item is null) return (false, "Only an active managed-sale mandate can be closed with a seller charge.");
        if (item.CarListing.EngineCapacityCc is not int cc) return (false, "Enter vehicle engine CC before calculating the inspection fee.");
        item.ClosureEvent = eventType;
        item.PenaltyAmount = ManagedSalePricingRules.CalculateClosureCharge(
            eventType, InspectionFeeCalculator.Calculate(item.CarListing).Fee);
        item.AdminDecisionReason = reason.Trim();
        item.Status = "ClosedWithSellerCharge";
        item.SettlementStatus = "SellerChargeRecorded";
        if (eventType == "IndependentSale") item.CarListing.Status = "Sold";
        Stamp(item, adminId, reason.Trim(), eventType);
        if (!await SaveIfCurrentAsync(cancellationToken)) return (false, "This case changed concurrently. Refresh and review its current status.");
        CarRepository.InvalidatePublicListings();
        await notifications.SendAsync(item.SellerId, "ManagedSaleMandateClosed", $"Admin recorded {eventType} outcome; full inspection fee plus the applicable penalty totals PKR {item.PenaltyAmount:N0}. Reason: {item.AdminDecisionReason}", "ManagedSaleCase", item.Id, cancellationToken);
        return (true, "One closure outcome recorded; penalties were not stacked.");
    }

    private void Stamp(ManagedSaleCase item, string actorId, string? reason = null, string? eventType = null)
    {
        var previousStatus = db.Entry(item).Property(row => row.Status).OriginalValue ?? item.Status;
        item.LastChangedById = actorId;
        item.LastChangedAtUtc = DateTime.UtcNow;
        db.ManagedSaleActivities.Add(new ManagedSaleActivity
        {
            ManagedSaleCase = item,
            ActorId = actorId,
            EventType = eventType ?? item.Status,
            PreviousStatus = previousStatus,
            NewStatus = item.Status,
            Reason = reason,
            CreatedAtUtc = item.LastChangedAtUtc.Value
        });
    }

    private async Task<bool> SaveIfCurrentAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
