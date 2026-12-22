using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Data.Repositories;

public interface IAdminRepository
{
    Task<AdminDashboardViewModel> GetDashboardAsync(string? userSearch = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminUserRowViewModel>> GetUsersAsync(string? userSearch = null, CancellationToken cancellationToken = default);
    Task<AdminAccountCountsViewModel> GetAccountCountsAsync(CancellationToken cancellationToken = default);
    Task<bool> SetListingRemovedAsync(int listingId, bool removed, CancellationToken cancellationToken = default);
    Task<bool> SetInquiryCancelledAsync(int inquiryId, bool cancelled, string actorId, string? reason, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InspectionRefund>> GetPendingInspectionRefundsAsync(CancellationToken cancellationToken = default);
    Task<bool> ApproveInspectionRefundAsync(int refundId, string adminId, CancellationToken cancellationToken = default);
    Task<bool> SetListingHighEndCategoryAsync(int listingId, bool isHighEnd, CancellationToken cancellationToken = default);
}
