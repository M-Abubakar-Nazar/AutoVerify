using System.Data;
using AutoVerifyMVC.Data;
using AutoVerifyMVC.Data.Repositories;
using AutoVerifyMVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using System.Text.RegularExpressions;

namespace AutoVerifyMVC.Services;

public sealed record PaymentReceiptValidation(bool IsValid, string? Error, string ContentType, string Extension);

public static class PaymentReceiptValidator
{
    public const long MaximumBytes = 10 * 1024 * 1024;

    public static async Task<PaymentReceiptValidation> ValidateAsync(
        IFormFile? file, CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
            return new(false, "Upload a payment receipt.", string.Empty, string.Empty);
        if (file.Length > MaximumBytes)
            return new(false, "The receipt must be 10 MB or smaller.", string.Empty, string.Empty);

        var extension = Path.GetExtension(Path.GetFileName(file.FileName)).ToLowerInvariant();
        var bytes = new byte[8];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(bytes, cancellationToken);
        var valid = extension switch
        {
            ".jpg" or ".jpeg" => read >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            ".png" => read >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".pdf" => read >= 5 && bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
            _ => false
        };
        if (!valid)
            return new(false, "Choose a valid JPG, JPEG, PNG, or PDF receipt.", string.Empty, string.Empty);

        var contentType = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => "application/pdf"
        };
        return new(true, null, contentType, extension);
    }
}

public sealed class PaymentVerificationService(
    ApplicationDbContext db,
    IWebHostEnvironment environment,
    INotificationService notifications,
    ISecurityAuditService audit,
    UserManager<ApplicationUser> userManager,
    ILogger<PaymentVerificationService> logger)
{
    public async Task SeedPaymentMethodsAsync(CancellationToken cancellationToken = default)
    {
        foreach (var (code, name) in PaymentMethodCodes.All)
        {
            if (!await db.PaymentMethodConfigurations.AnyAsync(item => item.Code == code, cancellationToken))
                db.PaymentMethodConfigurations.Add(new PaymentMethodConfiguration { Code = code, DisplayName = name, IsEnabled = false });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentMethodConfiguration>> GetConfiguredMethodsAsync(CancellationToken cancellationToken = default) =>
        await db.PaymentMethodConfigurations.AsNoTracking()
            .Where(item => item.IsEnabled && item.AccountTitle != "" && item.AccountIdentifier != "" && item.Instructions != "")
            .OrderBy(item => item.DisplayName).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentMethodConfiguration>> GetAllMethodsAsync(CancellationToken cancellationToken = default) =>
        await db.PaymentMethodConfigurations.AsNoTracking().OrderBy(item => item.DisplayName).ToListAsync(cancellationToken);

    public async Task<bool> SaveMethodConfigurationAsync(
        string code, string accountTitle, string accountIdentifier, string instructions,
        bool enabled, string administratorId, CancellationToken cancellationToken = default)
    {
        var item = await db.PaymentMethodConfigurations.FirstOrDefaultAsync(row => row.Code == code, cancellationToken);
        if (item is null) return false;
        accountTitle = accountTitle.Trim();
        accountIdentifier = accountIdentifier.Trim();
        instructions = instructions.Trim();
        if (accountTitle.Length > 150 || accountIdentifier.Length > 200 || instructions.Length > 1000
            || enabled && (accountTitle.Length == 0 || accountIdentifier.Length == 0 || instructions.Length == 0))
            return false;
        item.AccountTitle = accountTitle;
        item.AccountIdentifier = accountIdentifier;
        item.Instructions = instructions;
        item.IsEnabled = enabled;
        item.UpdatedById = administratorId;
        item.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await audit.RecordAsync("PaymentMethodConfigured", "Succeeded", administratorId,
            "PaymentMethodConfiguration", code, cancellationToken: cancellationToken);
        return true;
    }

    public async Task<bool> AddPaymentMethodAsync(
        string displayName, string administratorId, CancellationToken cancellationToken = default)
    {
        displayName = displayName.Trim();
        if (displayName.Length is < 3 or > 30
            || !Regex.IsMatch(displayName, @"^[\p{L}][\p{L}0-9 &_-]{2,29}$")
            || await db.PaymentMethodConfigurations.AnyAsync(item => item.Code == displayName, cancellationToken))
            return false;

        db.PaymentMethodConfigurations.Add(new PaymentMethodConfiguration
        {
            Code = displayName,
            DisplayName = displayName,
            IsEnabled = false,
            UpdatedById = administratorId,
            UpdatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
        await audit.RecordAsync("PaymentMethodAdded", "Succeeded", administratorId,
            "PaymentMethodConfiguration", displayName, cancellationToken: cancellationToken);
        return true;
    }

    public async Task<PaymentSubmissionViewModel?> GetSubmissionPageAsync(
        string applicantId, int? inquiryId, int? promotionId, CancellationToken cancellationToken = default)
    {
        if ((inquiryId is null) == (promotionId is null)) return null;
        var model = new PaymentSubmissionViewModel
        {
            CarInquiryId = inquiryId,
            ListingPromotionId = promotionId,
            Methods = await GetConfiguredMethodsAsync(cancellationToken)
        };
        if (inquiryId is int id)
        {
            var inquiry = await db.CarInquiries.AsNoTracking().Include(item => item.CarListing)
                .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (inquiry is null || !CanAccessInquiry(inquiry, applicantId)) return null;
            var expectedStatus = inquiry.RequestType == "Seller" ? "AwaitingSellerPayment" : "AwaitingPayment";
            model.ServiceName = "Vehicle inspection";
            model.Amount = await GetInspectionAmountAsync(inquiry, cancellationToken);
            model.CanSubmit = inquiry.Status == expectedStatus && !await db.InspectionPayments.AnyAsync(item => item.CarInquiryId == id, cancellationToken);
        }
        else if (promotionId is int promoId)
        {
            var promotion = await db.ListingPromotions.AsNoTracking().Include(item => item.CarListing)
                .FirstOrDefaultAsync(item => item.Id == promoId && item.SellerId == applicantId, cancellationToken);
            if (promotion is null) return null;
            model.ServiceName = "Listing promotion";
            model.Amount = promotion.Fee;
            model.CanSubmit = promotion.Status == "PendingPayment" &&
                !await db.PromotionPayments.AnyAsync(item => item.ListingPromotionId == promoId, cancellationToken);
        }
        else return null;

        model.CanSubmit &= model.Methods.Count > 0;
        model.RecentSubmissions = await db.PaymentVerifications.AsNoTracking()
            .Where(item => item.ApplicantId == applicantId &&
                (inquiryId != null ? item.CarInquiryId == inquiryId : item.ListingPromotionId == promotionId))
            .OrderByDescending(item => item.SubmittedAtUtc).Take(5).ToListAsync(cancellationToken);
        return model;
    }

    public async Task<(bool Succeeded, string Message, int? PaymentId)> SubmitAsync(
        string applicantId, PaymentSubmissionInputModel input, CancellationToken cancellationToken = default)
    {
        var receiptCheck = await PaymentReceiptValidator.ValidateAsync(input.Receipt, cancellationToken);
        if (!receiptCheck.IsValid) return (false, receiptCheck.Error!, null);
        if ((input.CarInquiryId is null) == (input.ListingPromotionId is null))
            return (false, "Select one service payment to submit.", null);

        var directory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "App_Data", "PaymentReceipts"));
        Directory.CreateDirectory(directory);
        var storageName = $"{Guid.NewGuid():N}{receiptCheck.Extension}";
        var destination = Path.Combine(directory, storageName);
        var fileCreated = false;
        PaymentVerification? verification = null;

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            var method = await db.PaymentMethodConfigurations.AsNoTracking().FirstOrDefaultAsync(item =>
                item.Code == input.PaymentMethodCode && item.IsEnabled && item.AccountTitle != ""
                && item.AccountIdentifier != "" && item.Instructions != "", cancellationToken);
            if (method is null) return (false, "This payment method is not currently available.", null);

            CarInquiry? inquiry = null;
            ListingPromotion? promotion = null;
            decimal amount;
            if (input.CarInquiryId is int inquiryId)
            {
                inquiry = await db.CarInquiries.Include(item => item.CarListing)
                    .FirstOrDefaultAsync(item => item.Id == inquiryId, cancellationToken);
                if (inquiry is null || !CanAccessInquiry(inquiry, applicantId)) return (false, "The inspection request was not found.", null);
                var expected = inquiry.RequestType == "Seller" ? "AwaitingSellerPayment" : "AwaitingPayment";
                if (inquiry.Status != expected || await db.InspectionPayments.AnyAsync(item => item.CarInquiryId == inquiry.Id, cancellationToken))
                    return (false, "This inspection request is not awaiting payment verification.", null);
                amount = await GetInspectionAmountAsync(inquiry, cancellationToken);
            }
            else
            {
                promotion = await db.ListingPromotions.FirstOrDefaultAsync(item =>
                    item.Id == input.ListingPromotionId && item.SellerId == applicantId, cancellationToken);
                if (promotion is null || promotion.Status != "PendingPayment"
                    || await db.PromotionPayments.AnyAsync(item => item.ListingPromotionId == promotion.Id, cancellationToken))
                    return (false, "This promotion is not awaiting payment verification.", null);
                amount = promotion.Fee;
            }

            if (await db.PaymentVerifications.AnyAsync(item => item.Status == "AwaitingVerification"
                && (inquiry != null ? item.CarInquiryId == inquiry.Id : item.ListingPromotionId == promotion!.Id), cancellationToken))
                return (false, "A payment submission for this service is already awaiting verification.", null);

            await using (var file = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await input.Receipt!.CopyToAsync(file, cancellationToken);
            fileCreated = true;

            var originalName = Path.GetFileName(input.Receipt!.FileName);
            if (originalName.Length > 150) originalName = originalName[^150..];
            verification = new PaymentVerification
            {
                ApplicantId = applicantId,
                ServiceType = inquiry is not null ? (inquiry.RequestType == "Seller" ? "SellerInspection" : "BuyerInspection") : "Promotion",
                CarInquiryId = inquiry?.Id,
                ListingPromotionId = promotion?.Id,
                Amount = amount,
                PaymentMethodCode = method.Code,
                TransactionReference = input.TransactionReference.Trim(),
                ReceiptStorageName = storageName,
                ReceiptFileName = originalName,
                ReceiptContentType = receiptCheck.ContentType,
                Status = "AwaitingVerification",
                SubmittedAtUtc = DateTime.UtcNow
            };
            db.PaymentVerifications.Add(verification);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            if (fileCreated && File.Exists(destination)) File.Delete(destination);
            if (!IsUniqueConstraintViolation(exception)
                || !await IsDuplicatePendingSubmissionAsync(input, applicantId, cancellationToken))
                throw;
            logger.LogInformation(exception, "A duplicate pending payment submission was prevented for applicant {ApplicantId}.", applicantId);
            return (false, "A payment submission for this service is already awaiting verification.", null);
        }
        catch
        {
            if (fileCreated && File.Exists(destination)) File.Delete(destination);
            throw;
        }

        // The verification row and receipt are committed together. Post-commit delivery failures
        // must never remove the receipt or make a successful submission appear to have failed.
        try
        {
            await audit.RecordAsync("PaymentSubmittedForVerification", "Succeeded", applicantId,
                "PaymentVerification", verification!.Id.ToString(), cancellationToken: cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Payment {PaymentVerificationId} was stored but its audit event could not be recorded.", verification!.Id);
        }

        try
        {
            foreach (var admin in await userManager.GetUsersInRoleAsync("Administrator"))
            {
                try
                {
                    await notifications.SendAsync(admin.Id, "PaymentVerificationRequired",
                        $"A PKR {verification!.Amount:N0} {verification.ServiceType} payment is awaiting verification.",
                        "PaymentVerification", verification.Id, cancellationToken);
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Payment review notification failed for administrator {AdministratorId}.", admin.Id);
                }
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Payment {PaymentVerificationId} was stored but administrator notifications could not be enumerated.", verification!.Id);
        }

        return (true, "Payment submitted. Your payment is awaiting administrator verification.", verification!.Id);
    }

    private async Task<bool> IsDuplicatePendingSubmissionAsync(
        PaymentSubmissionInputModel input, string applicantId, CancellationToken cancellationToken)
    {
        if (input.CarInquiryId is int inquiryId)
            return await db.PaymentVerifications.AsNoTracking().AnyAsync(item =>
                item.Status == "AwaitingVerification" && item.CarInquiryId == inquiryId, cancellationToken);
        if (input.ListingPromotionId is int promotionId)
            return await db.PaymentVerifications.AsNoTracking().AnyAsync(item =>
                item.Status == "AwaitingVerification" && item.ListingPromotionId == promotionId, cancellationToken);
        return false;
    }

    public async Task<IReadOnlyList<PaymentVerification>> GetApplicantHistoryAsync(
        string applicantId, CancellationToken cancellationToken = default) =>
        await db.PaymentVerifications.AsNoTracking().Where(item => item.ApplicantId == applicantId)
            .Include(item => item.Decisions).ThenInclude(item => item.Administrator)
            .OrderByDescending(item => item.SubmittedAtUtc)
            .Include(item => item.CarInquiry).ThenInclude(item => item!.CarListing)
            .Include(item => item.ListingPromotion).ThenInclude(item => item!.CarListing)
            .Take(100).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentVerification>> GetPendingReviewsAsync(CancellationToken cancellationToken = default) =>
        await db.PaymentVerifications.AsNoTracking().Where(item => item.Status == "AwaitingVerification")
            .Include(item => item.Applicant).Include(item => item.Decisions).ThenInclude(item => item.Administrator)
            .Include(item => item.CarInquiry).ThenInclude(item => item!.CarListing)
            .Include(item => item.ListingPromotion).ThenInclude(item => item!.CarListing)
            .OrderBy(item => item.SubmittedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PaymentVerification>> GetRecentDecisionsAsync(CancellationToken cancellationToken = default) =>
        await db.PaymentVerifications.AsNoTracking()
            .Where(item => item.Status == "Approved" || item.Status == "Rejected")
            .Include(item => item.Applicant).Include(item => item.Decisions).ThenInclude(item => item.Administrator)
            .Include(item => item.CarInquiry).ThenInclude(item => item!.CarListing)
            .Include(item => item.ListingPromotion).ThenInclude(item => item!.CarListing)
            .OrderByDescending(item => item.ReviewedAtUtc ?? item.SubmittedAtUtc)
            .Take(30)
            .ToListAsync(cancellationToken);

    public async Task<PaymentVerification?> GetReceiptAsync(
        int paymentId, string? applicantId, bool isAdministrator, CancellationToken cancellationToken = default)
    {
        var query = db.PaymentVerifications.AsNoTracking().AsQueryable();
        if (!isAdministrator) query = query.Where(item => item.ApplicantId == applicantId);
        return await query.FirstOrDefaultAsync(item => item.Id == paymentId, cancellationToken);
    }

    public async Task<(bool Succeeded, string Message)> ReviewAsync(
        int paymentId, bool approve, string? reason, string administratorId,
        CancellationToken cancellationToken = default)
    {
        reason = reason?.Trim();
        if (!approve && string.IsNullOrWhiteSpace(reason)) return (false, "Enter a reason for rejecting this payment.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var verification = await db.PaymentVerifications.Include(item => item.CarInquiry).ThenInclude(item => item!.CarListing)
            .Include(item => item.ListingPromotion).ThenInclude(item => item!.CarListing)
            .FirstOrDefaultAsync(item => item.Id == paymentId && item.Status == "AwaitingVerification", cancellationToken);
        if (verification is null) return (false, "This payment is no longer awaiting verification.");

        var now = DateTime.UtcNow;
        if (approve)
        {
            if (verification.CarInquiry is { } inquiry)
            {
                var expectedStatus = inquiry.RequestType == "Seller" ? "AwaitingSellerPayment" : "AwaitingPayment";
                var expectedAmount = await GetInspectionAmountAsync(inquiry, cancellationToken);
                if (inquiry.Status != expectedStatus || verification.Amount != expectedAmount
                    || await db.InspectionPayments.AnyAsync(item => item.CarInquiryId == inquiry.Id, cancellationToken))
                    return (false, "The inspection request or payable amount has changed; payment was not approved.");
                db.InspectionPayments.Add(new InspectionPayment
                {
                    CarInquiryId = inquiry.Id, Amount = verification.Amount, Status = "Successful",
                    PaymentMethod = verification.PaymentMethodCode, CreatedAtUtc = now, SettledAtUtc = now
                });
                inquiry.PaidAtUtc = now;
                inquiry.Status = inquiry.RequestType == "Seller" ? "AwaitingInspectorAssignment" : "Scheduled";
            }
            else if (verification.ListingPromotion is { } promotion)
            {
                if (promotion.Status != "PendingPayment" || verification.Amount != promotion.Fee
                    || await db.PromotionPayments.AnyAsync(item => item.ListingPromotionId == promotion.Id, cancellationToken))
                    return (false, "The promotion or payable amount has changed; payment was not approved.");
                promotion.Status = "Active";
                promotion.StartsAtUtc = now;
                promotion.EndsAtUtc = now.AddDays(45);
                db.PromotionPayments.Add(new PromotionPayment
                {
                    ListingPromotionId = promotion.Id, Amount = verification.Amount,
                    PaymentMethod = verification.PaymentMethodCode, Status = "Successful", CreatedAtUtc = now
                });
            }
            else return (false, "The payment is not linked to an available service.");

            verification.Status = "Approved";
            verification.RejectionReason = null;
        }
        else
        {
            verification.Status = "Rejected";
            verification.RejectionReason = reason;
        }
        verification.ReviewedById = administratorId;
        verification.ReviewedAtUtc = now;
        verification.Decisions.Add(new PaymentVerificationDecision
        {
            AdministratorId = administratorId, Decision = approve ? "Approved" : "Rejected",
            ReviewedAtUtc = now, Reason = approve ? null : reason
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return (false, "This payment was reviewed by another administrator. Refresh the payment history.");
        }
        catch (Microsoft.Data.SqlClient.SqlException exception) when (exception.Number == 1205)
        {
            return (false, "This payment was reviewed concurrently. Refresh the payment history.");
        }

        if (verification.ListingPromotion is not null) CarRepository.InvalidatePublicListings();
        try
        {
            await audit.RecordAsync(approve ? "PaymentVerificationApproved" : "PaymentVerificationRejected",
                "Succeeded", administratorId, "PaymentVerification", verification.Id.ToString(),
                details: reason, cancellationToken: cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Payment {PaymentVerificationId} was reviewed but its audit event could not be recorded.", verification.Id);
        }

        try
        {
            await notifications.SendAsync(verification.ApplicantId,
                approve ? "PaymentApproved" : "PaymentRejected",
                approve ? $"Your payment of PKR {verification.Amount:N0} was approved." :
                    $"Your payment of PKR {verification.Amount:N0} was rejected. Reason: {reason}",
                "PaymentVerification", verification.Id, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Payment {PaymentVerificationId} was reviewed but the applicant notification failed.", verification.Id);
        }
        return (true, approve ? "Payment approved and service activated." : "Payment rejected. The applicant can submit a corrected receipt.");
    }

    private async Task<decimal> GetInspectionAmountAsync(CarInquiry inquiry, CancellationToken cancellationToken)
    {
        if (inquiry.RequestType == "Seller")
        {
            return InspectionFeeCalculator.CalculateSellerPayment(inquiry.InspectionFee);
        }
        return inquiry.InspectionFee;
    }

    private static bool CanAccessInquiry(CarInquiry inquiry, string applicantId) =>
        inquiry.RequestType == "Buyer" ? inquiry.BuyerId == applicantId : inquiry.CarListing.SellerId == applicantId;

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 };
}
