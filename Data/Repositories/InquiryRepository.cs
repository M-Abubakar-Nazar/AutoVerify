using AutoVerifyMVC.Models;
using Dapper;
using Microsoft.EntityFrameworkCore;

namespace AutoVerifyMVC.Data.Repositories;

public class InquiryRepository(ApplicationDbContext dbContext) : IInquiryRepository
{
    private const string InquiryQuery = """
        SELECT i.Id, i.CarListingId,
               CONCAT(c.ModelYear, N' ', c.Make, N' ', c.Model, N' ', c.Trim) AS VehicleName,
               COALESCE(b.FullName, b.Email, N'Buyer') AS BuyerName,
               i.Message, i.Status, i.CreatedAtUtc,
               CASE WHEN i.PaidAtUtc IS NULL THEN N'Unassigned' ELSE COALESCE(inspector.FullName, N'Unassigned') END AS InspectorName,
               CASE WHEN i.PaidAtUtc IS NULL THEN CAST(NULL AS nvarchar(450)) ELSE i.InspectorId END AS InspectorId,
               CASE WHEN i.Status = N'Completed' THEN i.EngineCondition END AS EngineCondition,
               CASE WHEN i.Status = N'Completed' THEN i.TransmissionCondition END AS TransmissionCondition,
               CASE WHEN i.Status = N'Completed' THEN i.BodyCondition END AS BodyCondition,
               CASE WHEN i.Status = N'Completed' THEN i.BrakesCondition END AS BrakesCondition,
               CASE WHEN i.Status = N'Completed' THEN i.InspectionNotes END AS InspectionNotes,
               i.CompletedAtUtc,
               i.RequestType, i.InspectionFee, i.CompanyConcession, i.FeeCategory,
               CASE WHEN i.PaidAtUtc IS NULL THEN NULL ELSE i.AppointmentAtUtc END AS AppointmentAtUtc,
               i.SellerDecisionDueAtUtc, i.RefundAmount, i.RefundStatus,
               i.PreferredDate1AtUtc, i.PreferredDate2AtUtc,
               i.PaidAtUtc, payment.Status AS PaymentStatus,
               c.ImagePath, c.IsElectricVehicle
        FROM dbo.CarInquiries AS i
        INNER JOIN dbo.CarListings AS c ON c.Id = i.CarListingId
        INNER JOIN dbo.AspNetUsers AS b ON b.Id = i.BuyerId
        LEFT JOIN dbo.AspNetUsers AS inspector ON inspector.Id = i.InspectorId
        LEFT JOIN dbo.InspectionPayments AS payment ON payment.CarInquiryId = i.Id
        """;

    public async Task<IReadOnlyList<InquiryViewModel>> GetBuyerInquiriesAsync(
        string buyerId, CancellationToken cancellationToken = default)
    {
        var connection = dbContext.Database.GetDbConnection();
        var command = new CommandDefinition(
            InquiryQuery + Environment.NewLine + "WHERE i.BuyerId = @BuyerId ORDER BY i.CreatedAtUtc DESC",
            new { BuyerId = buyerId }, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<InquiryViewModel>(command);
        return rows.AsList();
    }

    public async Task<IReadOnlyList<InquiryViewModel>> GetSellerInquiriesAsync(
        string sellerId, CancellationToken cancellationToken = default)
    {
        var connection = dbContext.Database.GetDbConnection();
        var command = new CommandDefinition(
            InquiryQuery + Environment.NewLine + """
            WHERE c.SellerId = @SellerId
            ORDER BY i.CreatedAtUtc DESC
            """,
            new { SellerId = sellerId }, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<InquiryViewModel>(command);
        return rows.AsList();
    }

    public async Task<InspectorDashboardViewModel> GetInspectorDashboardAsync(
        string inspectorId, CancellationToken cancellationToken = default)
    {
        var connection = dbContext.Database.GetDbConnection();
        var command = new CommandDefinition("""
            SELECT
                (SELECT COUNT(*) FROM dbo.CarInquiries WHERE Status = N'Pending' AND InspectorId IS NULL) AS AvailableInspections,
                (SELECT COUNT(*) FROM dbo.CarInquiries WHERE InspectorId = @InspectorId AND Status = N'In Progress') AS ActiveInspections,
                (SELECT COUNT(*) FROM dbo.CarInquiries WHERE InspectorId = @InspectorId AND Status = N'Completed') AS CompletedInspections;

            SELECT i.Id, i.CarListingId,
                   CONCAT(c.ModelYear, N' ', c.Make, N' ', c.Model, N' ', c.Trim) AS VehicleName,
                   COALESCE(b.FullName, b.Email, N'Buyer') AS BuyerName,
                   COALESCE(s.FullName, s.Email, N'Seller') AS SellerName,
                   i.Message, i.Status, i.CreatedAtUtc, i.InspectorId,
                   COALESCE(inspector.FullName, N'Unassigned') AS InspectorName,
                   i.EngineCondition, i.TransmissionCondition, i.BodyCondition,
                   i.BrakesCondition, i.InspectionNotes, i.CompletedAtUtc, c.ImagePath,
                   i.RequestType, i.InspectionFee, i.CompanyConcession, i.FeeCategory,
                   i.AppointmentAtUtc, i.SellerDecisionDueAtUtc, i.RefundAmount, i.RefundStatus
                   , i.PreferredDate1AtUtc, i.PreferredDate2AtUtc
                   , i.PaidAtUtc, c.IsElectricVehicle
            FROM dbo.CarInquiries AS i
            INNER JOIN dbo.CarListings AS c ON c.Id = i.CarListingId
            INNER JOIN dbo.AspNetUsers AS b ON b.Id = i.BuyerId
            LEFT JOIN dbo.AspNetUsers AS s ON s.Id = c.SellerId
            LEFT JOIN dbo.AspNetUsers AS inspector ON inspector.Id = i.InspectorId
            WHERE i.Status = N'Pending' AND i.InspectorId IS NULL
            ORDER BY i.CreatedAtUtc;

            SELECT i.Id, i.CarListingId,
                   CONCAT(c.ModelYear, N' ', c.Make, N' ', c.Model, N' ', c.Trim) AS VehicleName,
                   COALESCE(b.FullName, b.Email, N'Buyer') AS BuyerName,
                   COALESCE(s.FullName, s.Email, N'Seller') AS SellerName,
                   i.Message, i.Status, i.CreatedAtUtc, i.InspectorId,
                   COALESCE(inspector.FullName, N'Unassigned') AS InspectorName,
                   i.EngineCondition, i.TransmissionCondition, i.BodyCondition,
                   i.BrakesCondition, i.InspectionNotes, i.CompletedAtUtc, c.ImagePath,
                   i.RequestType, i.InspectionFee, i.CompanyConcession, i.FeeCategory,
                   i.AppointmentAtUtc, i.SellerDecisionDueAtUtc, i.RefundAmount, i.RefundStatus
                   , i.PreferredDate1AtUtc, i.PreferredDate2AtUtc
                   , i.PaidAtUtc, c.IsElectricVehicle
            FROM dbo.CarInquiries AS i
            INNER JOIN dbo.CarListings AS c ON c.Id = i.CarListingId
            INNER JOIN dbo.AspNetUsers AS b ON b.Id = i.BuyerId
            LEFT JOIN dbo.AspNetUsers AS s ON s.Id = c.SellerId
            LEFT JOIN dbo.AspNetUsers AS inspector ON inspector.Id = i.InspectorId
            WHERE i.InspectorId = @InspectorId
            ORDER BY CASE WHEN i.Status = N'In Progress' THEN 0 ELSE 1 END, i.CreatedAtUtc DESC;
            """, new { InspectorId = inspectorId }, cancellationToken: cancellationToken);

        using var results = await connection.QueryMultipleAsync(command);
        var stats = await results.ReadSingleAsync<InspectorDashboardStats>();
        var queue = (await results.ReadAsync<InquiryViewModel>()).AsList();
        var assigned = (await results.ReadAsync<InquiryViewModel>()).AsList();
        return new InspectorDashboardViewModel
        {
            AvailableInspections = stats.AvailableInspections,
            ActiveInspections = stats.ActiveInspections,
            CompletedInspections = stats.CompletedInspections,
            Queue = queue,
            AssignedInspections = assigned
        };
    }

    public async Task<bool> ClaimInspectionAsync(
        int inquiryId, string inspectorId, CancellationToken cancellationToken = default)
    {
        var affected = await dbContext.CarInquiries
            .Where(inquiry => inquiry.Id == inquiryId
                && inquiry.Status == "Pending"
                && inquiry.InspectorId == null)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(inquiry => inquiry.InspectorId, inspectorId)
                .SetProperty(inquiry => inquiry.Status, "In Progress"), cancellationToken);
        return affected == 1;
    }

    public async Task<int> CreateAsync(CarInquiry inquiry, CancellationToken cancellationToken = default)
    {
        dbContext.CarInquiries.Add(inquiry);
        await dbContext.SaveChangesAsync(cancellationToken);
        return inquiry.Id;
    }

    public Task<InspectionNotificationRecipients?> GetNotificationRecipientsAsync(
        int inquiryId, CancellationToken cancellationToken = default) =>
        dbContext.CarInquiries.AsNoTracking()
            .Where(item => item.Id == inquiryId)
            .Select(item => new InspectionNotificationRecipients(
                item.BuyerId, item.CarListing.SellerId, item.InspectorId, item.PaidAtUtc))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<bool> HasActiveBuyerRequestAsync(
        int carListingId, string buyerId, CancellationToken cancellationToken = default) =>
        dbContext.CarInquiries.AnyAsync(item => item.CarListingId == carListingId
            && item.BuyerId == buyerId && item.RequestType == "Buyer"
            && item.Status != "Cancelled" && item.Status != "Completed"
            && item.Status != "SellerRejected" && item.Status != "Expired", cancellationToken);

    public async Task<int> CreateSellerInspectionRequestAsync(
        CarInquiry request, decimal sellerPayment, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        var activeRequest = await dbContext.CarInquiries.AnyAsync(item =>
            item.CarListingId == request.CarListingId && item.BuyerId == request.BuyerId
            && item.RequestType == "Seller" && item.Status != "Cancelled"
            && item.Status != "Completed" && item.Status != "Expired", cancellationToken);
        if (activeRequest)
            return 0;

        var now = DateTime.UtcNow;
        request.PaidAtUtc = now;
        dbContext.CarInquiries.Add(request);
        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.InspectionPayments.Add(new InspectionPayment
        {
            CarInquiryId = request.Id,
            Amount = sellerPayment,
            Status = "Successful",
            PaymentMethod = "Simulated",
            CreatedAtUtc = now,
            SettledAtUtc = now
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return request.Id;
    }

    public async Task<int> CreateBuyerInspectionRequestAsync(
        CarInquiry request, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        var duplicate = await dbContext.CarInquiries.AnyAsync(item =>
            item.CarListingId == request.CarListingId && item.BuyerId == request.BuyerId
            && item.RequestType == "Buyer" && item.Status != "Cancelled"
            && item.Status != "Completed" && item.Status != "SellerRejected" && item.Status != "Expired",
            cancellationToken);
        if (duplicate) return 0;

        dbContext.CarInquiries.Add(request);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return request.Id;
    }

    public async Task<bool> DecideSellerRequestAsync(
        int inquiryId, string sellerId, bool approve, CancellationToken cancellationToken = default)
    {
        var request = await dbContext.CarInquiries
            .Include(item => item.CarListing)
            .FirstOrDefaultAsync(item => item.Id == inquiryId
                && item.CarListing.SellerId == sellerId
                && item.RequestType == "Buyer"
                && item.Status == "AwaitingSellerDecision", cancellationToken);
        if (request is null || request.SellerDecisionDueAtUtc <= DateTime.UtcNow)
            return false;

        request.SellerDecision = approve ? "Approved" : "Rejected";
        request.SellerDecisionAtUtc = DateTime.UtcNow;
        request.Status = approve ? "AwaitingInspectorAssignment" : "SellerRejected";
        try { await dbContext.SaveChangesAsync(cancellationToken); return true; }
        catch (DbUpdateConcurrencyException) { return false; }
    }

    public async Task<bool> AssignInspectorAsync(
        int inquiryId, string inspectorId, DateTime appointmentAtUtc, CancellationToken cancellationToken = default)
    {
        var request = await dbContext.CarInquiries.FirstOrDefaultAsync(item => item.Id == inquiryId
            && (item.Status == "AwaitingInspectorAssignment" || item.Status == "AwaitingPayment"
                || item.Status == "Scheduled"), cancellationToken);
        if (request is null || appointmentAtUtc <= DateTime.UtcNow)
            return false;

        request.InspectorId = inspectorId;
        request.AppointmentAtUtc = appointmentAtUtc;
        request.Status = request.RequestType == "Buyer" && request.PaidAtUtc is null
            ? "AwaitingPayment"
            : "Scheduled";
        try { await dbContext.SaveChangesAsync(cancellationToken); return true; }
        catch (DbUpdateConcurrencyException) { return false; }
    }

    public async Task<bool> PayBuyerInspectionAsync(
        int inquiryId, string buyerId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var request = await dbContext.CarInquiries.FirstOrDefaultAsync(item => item.Id == inquiryId
            && item.BuyerId == buyerId && item.RequestType == "Buyer"
            && item.Status == "AwaitingPayment" && item.InspectorId != null
            && item.AppointmentAtUtc != null, cancellationToken);
        if (request is null)
            return false;

        var now = DateTime.UtcNow;
        dbContext.InspectionPayments.Add(new InspectionPayment
        {
            CarInquiryId = request.Id,
            Amount = request.InspectionFee,
            Status = "Successful",
            PaymentMethod = "Simulated",
            CreatedAtUtc = now,
            SettledAtUtc = now
        });
        request.PaidAtUtc = now;
        request.Status = "Scheduled";
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException) { return false; }
    }

    public async Task<bool> CancelBuyerInspectionAsync(
        int inquiryId, string buyerId, string reason, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var request = await dbContext.CarInquiries.FirstOrDefaultAsync(item => item.Id == inquiryId
            && item.BuyerId == buyerId && item.RequestType == "Buyer"
            && item.Status != "In Progress" && item.Status != "Completed"
            && item.Status != "ReportSubmitted" && item.Status != "Cancelled" && item.Status != "SellerRejected" && item.Status != "Expired", cancellationToken);
        if (request is null || string.IsNullOrWhiteSpace(reason))
            return false;

        var payment = await dbContext.InspectionPayments.FirstOrDefaultAsync(item => item.CarInquiryId == request.Id && item.Status == "Successful", cancellationToken);
        var now = DateTime.UtcNow;
        request.Status = "Cancelled";
        var openReschedules = await dbContext.InspectionReschedules.Where(item => item.CarInquiryId == request.Id
            && (item.Status == "PendingSellerConfirmation" || item.Status == "AwaitingAdminConfirmation")).ToListAsync(cancellationToken);
        foreach (var reschedule in openReschedules) reschedule.Status = "CancelledByBuyer";
        request.CancellationActorId = buyerId;
        request.CancellationReason = reason.Trim();
        if (payment is not null)
        {
            request.RefundAmount = payment.Amount;
            request.RefundStatus = "RefundPending";
            request.RefundReason = "Full simulated refund for cancellation before inspection began.";
            dbContext.InspectionRefunds.Add(new InspectionRefund
            {
                CarInquiryId = request.Id,
                Status = "RefundPending",
                Reason = request.RefundReason,
                Amount = payment.Amount,
                RequestedById = buyerId,
                CreatedAtUtc = now
            });
            payment.Status = "RefundPending";
        }
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException) { return false; }
    }

    public async Task<bool> CancelSellerInspectionAsync(
        int inquiryId, string sellerId, string reason, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var request = await dbContext.CarInquiries
            .Include(item => item.CarListing)
            .FirstOrDefaultAsync(item => item.Id == inquiryId
                && item.CarListing.SellerId == sellerId && item.RequestType == "Seller"
                && item.Status != "In Progress" && item.Status != "Completed"
                && item.Status != "ReportSubmitted"
                && item.Status != "Cancelled" && item.Status != "Expired", cancellationToken);
        if (request is null || string.IsNullOrWhiteSpace(reason))
            return false;

        var payment = await dbContext.InspectionPayments.FirstOrDefaultAsync(item => item.CarInquiryId == request.Id
            && item.Status == "Successful", cancellationToken);
        var now = DateTime.UtcNow;
        request.Status = "Cancelled";
        var openReschedules = await dbContext.InspectionReschedules.Where(item => item.CarInquiryId == request.Id
            && (item.Status == "PendingSellerConfirmation" || item.Status == "AwaitingAdminConfirmation")).ToListAsync(cancellationToken);
        foreach (var reschedule in openReschedules) reschedule.Status = "CancelledBySeller";
        request.CancellationActorId = sellerId;
        request.CancellationReason = reason.Trim();
        if (payment is not null)
        {
            request.RefundAmount = payment.Amount;
            request.RefundStatus = "RefundPending";
            request.RefundReason = "Full simulated refund for seller cancellation before inspection began.";
            dbContext.InspectionRefunds.Add(new InspectionRefund
            {
                CarInquiryId = request.Id,
                Status = "RefundPending",
                Reason = request.RefundReason,
                Amount = payment.Amount,
                RequestedById = sellerId,
                CreatedAtUtc = now
            });
            payment.Status = "RefundPending";
        }
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException) { return false; }
    }

    public async Task<bool> StartInspectionAsync(
        int inquiryId, string inspectorId, CancellationToken cancellationToken = default)
    {
        var affected = await dbContext.CarInquiries
            .Where(item => item.Id == inquiryId && item.InspectorId == inspectorId
                && item.Status == "Scheduled" && item.PaidAtUtc != null)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.Status, "In Progress"), cancellationToken);
        return affected == 1;
    }
}
