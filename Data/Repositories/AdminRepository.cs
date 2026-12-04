using AutoVerifyMVC.Models;
using Dapper;
using Microsoft.EntityFrameworkCore;

namespace AutoVerifyMVC.Data.Repositories;

public class AdminRepository(ApplicationDbContext dbContext) : IAdminRepository
{
    public async Task<IReadOnlyList<AdminUserRowViewModel>> GetUsersAsync(
        string? userSearch = null, CancellationToken cancellationToken = default)
    {
        var connection = dbContext.Database.GetDbConnection();
        var command = new CommandDefinition("""
            SELECT TOP (100) u.Id, u.FullName, u.Email,
                   CAST(CASE WHEN u.LockoutEnd > SYSUTCDATETIME() THEN 1 ELSE 0 END AS bit) AS IsSuspended,
                   COALESCE(roleSet.Roles, N'No role') AS Roles
            FROM dbo.AspNetUsers AS u
            OUTER APPLY (
                SELECT STRING_AGG(r.Name, N', ') AS Roles
                FROM dbo.AspNetUserRoles AS ur
                INNER JOIN dbo.AspNetRoles AS r ON r.Id = ur.RoleId
                WHERE ur.UserId = u.Id
            ) AS roleSet
            WHERE (@UserSearch IS NULL OR u.FullName LIKE N'%' + @UserSearch + N'%' OR u.Email LIKE N'%' + @UserSearch + N'%')
            ORDER BY u.FullName, u.Email;
            """, new { UserSearch = string.IsNullOrWhiteSpace(userSearch) ? null : userSearch.Trim() },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<AdminUserRowViewModel>(command);
        return rows.AsList();
    }

    public async Task<AdminDashboardViewModel> GetDashboardAsync(
        string? userSearch = null, CancellationToken cancellationToken = default)
    {
        var connection = dbContext.Database.GetDbConnection();
        var command = new CommandDefinition("""
            SELECT
                (SELECT COUNT(*) FROM dbo.AspNetUsers) AS TotalUsers,
                (SELECT COUNT(DISTINCT ur.UserId) FROM dbo.AspNetUserRoles ur INNER JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId WHERE r.NormalizedName=N'BUYER') AS BuyerCount,
                (SELECT COUNT(DISTINCT ur.UserId) FROM dbo.AspNetUserRoles ur INNER JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId WHERE r.NormalizedName=N'SELLER') AS SellerCount,
                (SELECT COUNT(DISTINCT ur.UserId) FROM dbo.AspNetUserRoles ur INNER JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId WHERE r.NormalizedName=N'INSPECTOR') AS InspectorCount,
                (SELECT COUNT(DISTINCT ur.UserId) FROM dbo.AspNetUserRoles ur INNER JOIN dbo.AspNetRoles r ON r.Id=ur.RoleId WHERE r.NormalizedName=N'ADMINISTRATOR') AS AdministratorCount,
                (SELECT COUNT(*) FROM dbo.CarListings) AS TotalListings,
                (SELECT COUNT(*) FROM dbo.CarListings WHERE Status=N'Available') AS AvailableListings,
                (SELECT COUNT(*) FROM dbo.CarInquiries) AS TotalInquiries,
                (SELECT COUNT(*) FROM dbo.CarInquiries WHERE Status=N'Pending') AS PendingInquiries,
                (SELECT COUNT(*) FROM dbo.CarInquiries WHERE Status=N'In Progress') AS ActiveInspections,
                (SELECT COUNT(*) FROM dbo.CarInquiries WHERE Status=N'Completed') AS CompletedInspections;

            SELECT TOP (100) u.Id, u.FullName, u.Email,
                   CAST(CASE WHEN u.LockoutEnd > SYSUTCDATETIME() THEN 1 ELSE 0 END AS bit) AS IsSuspended,
                   COALESCE(roleSet.Roles, N'No role') AS Roles
            FROM dbo.AspNetUsers AS u
            OUTER APPLY (
                SELECT STRING_AGG(r.Name, N', ') AS Roles
                FROM dbo.AspNetUserRoles AS ur
                INNER JOIN dbo.AspNetRoles AS r ON r.Id = ur.RoleId
                WHERE ur.UserId = u.Id
            ) AS roleSet
            WHERE (@UserSearch IS NULL OR u.FullName LIKE N'%' + @UserSearch + N'%' OR u.Email LIKE N'%' + @UserSearch + N'%')
            ORDER BY u.FullName, u.Email;

            SELECT TOP (30) i.Id,
                CONCAT(c.ModelYear, N' ', c.Make, N' ', c.Model, N' ', c.Trim) AS VehicleName,
                COALESCE(b.FullName, b.Email, N'Buyer') AS BuyerName,
                COALESCE(s.FullName, s.Email, N'Platform inventory') AS SellerName,
                COALESCE(inspector.FullName, N'Unassigned') AS InspectorName,
                i.Status, i.CreatedAtUtc, i.RequestType, i.InspectionFee, i.CompanyConcession,
                payment.Status AS PaymentStatus, i.PreferredDate1AtUtc, i.PreferredDate2AtUtc
            FROM dbo.CarInquiries AS i
            INNER JOIN dbo.CarListings AS c ON c.Id = i.CarListingId
            INNER JOIN dbo.AspNetUsers AS b ON b.Id = i.BuyerId
            LEFT JOIN dbo.AspNetUsers AS s ON s.Id = c.SellerId
            LEFT JOIN dbo.AspNetUsers AS inspector ON inspector.Id = i.InspectorId
            LEFT JOIN dbo.InspectionPayments AS payment ON payment.CarInquiryId = i.Id
            ORDER BY i.CreatedAtUtc DESC;

            SELECT TOP (15) c.Id,
                   CONCAT(c.ModelYear, N' ', c.Make, N' ', c.Model, N' ', c.Trim) AS VehicleName,
                   COALESCE(s.FullName, s.Email, N'Platform inventory') AS SellerName,
                   c.Price, c.Status, c.ImagePath, c.CreatedAtUtc, c.IsHighEndCategory
            FROM dbo.CarListings AS c
            LEFT JOIN dbo.AspNetUsers AS s ON s.Id = c.SellerId
            ORDER BY c.CreatedAtUtc DESC;

            SELECT TOP (100) p.Id,
                   CONCAT(c.ModelYear, N' ', c.Make, N' ', c.Model, N' ', c.Trim) AS VehicleName,
                   COALESCE(s.FullName, s.Email, N'Seller') AS SellerName,
                   p.Fee, p.EndsAtUtc, COALESCE(payment.Status, N'Unknown') AS PaymentStatus
            FROM dbo.ListingPromotions AS p
            INNER JOIN dbo.CarListings AS c ON c.Id = p.CarListingId
            LEFT JOIN dbo.AspNetUsers AS s ON s.Id = p.SellerId
            OUTER APPLY (
                SELECT TOP (1) pp.Status
                FROM dbo.PromotionPayments AS pp
                WHERE pp.ListingPromotionId = p.Id
                ORDER BY pp.CreatedAtUtc DESC, pp.Id DESC
            ) AS payment
            WHERE p.Status = N'Active' AND p.EndsAtUtc > SYSUTCDATETIME()
            ORDER BY p.EndsAtUtc, p.Id;
            """, new { UserSearch = string.IsNullOrWhiteSpace(userSearch) ? null : userSearch.Trim() },
            cancellationToken: cancellationToken);

        using var results = await connection.QueryMultipleAsync(command);
        var model = await results.ReadSingleAsync<AdminDashboardViewModel>();
        model.Users = (await results.ReadAsync<AdminUserRowViewModel>()).AsList();
        model.Inquiries = (await results.ReadAsync<AdminInquiryRowViewModel>()).AsList();
        model.Listings = (await results.ReadAsync<AdminListingRowViewModel>()).AsList();
        model.Promotions = (await results.ReadAsync<AdminPromotionRowViewModel>()).AsList();
        model.UserSearch = userSearch?.Trim() ?? string.Empty;
        return model;
    }

    public async Task<bool> SetListingRemovedAsync(int listingId, bool removed, CancellationToken cancellationToken = default)
    {
        var listing = await dbContext.CarListings.FirstOrDefaultAsync(car => car.Id == listingId, cancellationToken);
        if (listing is null)
            return false;

        if (removed)
        {
            if (listing.Status == "Removed") return false;
            listing.Status = "Removed";
        }
        else
        {
            if (listing.Status != "Removed") return false;
            // Restore conservatively; a seller can set it back to Available after review.
            listing.Status = "Unavailable";
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        CarRepository.InvalidatePublicListings();
        return true;
    }

    public async Task<bool> SetInquiryCancelledAsync(int inquiryId, bool cancelled, string actorId, string? reason, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var inquiry = await dbContext.CarInquiries.FirstOrDefaultAsync(item => item.Id == inquiryId, cancellationToken);
        if (inquiry is null)
            return false;

        if (cancelled)
        {
            if (inquiry.Status is "Completed" or "Cancelled" or "In Progress" or "ReportSubmitted" || string.IsNullOrWhiteSpace(reason)) return false;
            var payment = await dbContext.InspectionPayments.FirstOrDefaultAsync(item => item.CarInquiryId == inquiryId && item.Status == "Successful", cancellationToken);
            if (payment is not null)
            {
                payment.Status = "Refunded";
                inquiry.RefundAmount = payment.Amount;
                inquiry.RefundStatus = "Refunded";
                inquiry.RefundReason = reason.Trim();
                inquiry.RefundedAtUtc = DateTime.UtcNow;
                dbContext.InspectionRefunds.Add(new InspectionRefund { CarInquiryId = inquiry.Id, Amount = payment.Amount, Status = "Refunded", Reason = reason.Trim(), RequestedById = actorId, ProcessedById = actorId, CreatedAtUtc = DateTime.UtcNow, ProcessedAtUtc = DateTime.UtcNow });
            }
            inquiry.Status = "Cancelled";
            var openReschedules = await dbContext.InspectionReschedules.Where(item => item.CarInquiryId == inquiryId
                && (item.Status == "PendingSellerConfirmation" || item.Status == "AwaitingAdminConfirmation")).ToListAsync(cancellationToken);
            foreach (var reschedule in openReschedules) reschedule.Status = "CancelledByAdmin";
            inquiry.CancellationActorId = actorId;
            inquiry.CancellationReason = reason.Trim();
            inquiry.InspectorId = null;
        }
        else
        {
            if (inquiry.Status != "Cancelled" || inquiry.RefundStatus == "Refunded") return false;
            inquiry.Status = "Pending";
            inquiry.CancellationActorId = null;
            inquiry.CancellationReason = null;
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException) { return false; }
    }

    public async Task<bool> SetListingHighEndCategoryAsync(
        int listingId, bool isHighEnd, CancellationToken cancellationToken = default)
    {
        var listing = await dbContext.CarListings.FirstOrDefaultAsync(car => car.Id == listingId, cancellationToken);
        if (listing is null || listing.IsHighEndCategory == isHighEnd)
            return false;

        listing.IsHighEndCategory = isHighEnd;
        await dbContext.SaveChangesAsync(cancellationToken);
        CarRepository.InvalidatePublicListings();
        return true;
    }

    public async Task<IReadOnlyList<InspectionRefund>> GetPendingInspectionRefundsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.InspectionRefunds.AsNoTracking()
            .Where(item => item.Status == "RefundPending")
            .Include(item => item.CarInquiry).ThenInclude(item => item.CarListing)
            .Include(item => item.CarInquiry).ThenInclude(item => item.Buyer)
            .OrderBy(item => item.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<bool> ApproveInspectionRefundAsync(int refundId, string adminId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var refund = await dbContext.InspectionRefunds
            .Include(item => item.CarInquiry)
            .FirstOrDefaultAsync(item => item.Id == refundId && item.Status == "RefundPending", cancellationToken);
        if (refund is null || refund.CarInquiry.Status != "Cancelled") return false;
        var payment = await dbContext.InspectionPayments.FirstOrDefaultAsync(item => item.CarInquiryId == refund.CarInquiryId && item.Status == "RefundPending", cancellationToken);
        if (payment is null || payment.Amount != refund.Amount) return false;
        var now = DateTime.UtcNow;
        refund.Status = "Refunded";
        refund.ProcessedById = adminId;
        refund.ProcessedAtUtc = now;
        refund.CarInquiry.RefundAmount = refund.Amount;
        refund.CarInquiry.RefundStatus = "Refunded";
        refund.CarInquiry.RefundReason = refund.Reason;
        refund.CarInquiry.RefundedAtUtc = now;
        payment.Status = "Refunded";
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException) { return false; }
    }
}
