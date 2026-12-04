using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Services;

public interface IInspectionRescheduleService
{
    Task<(bool Succeeded, string Message)> ProposeAsync(int inquiryId, string buyerId, DateTime proposedAtUtc, string reason, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> SellerRespondAsync(int rescheduleId, string sellerId, bool accept, string? note, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InspectionReschedule>> GetAdminQueueAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InspectionReschedule>> GetSellerQueueAsync(string sellerId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message, string? PreviousInspectorId)> AdminConfirmAsync(int rescheduleId, string inspectorId, DateTime appointmentAtUtc, string adminId, CancellationToken cancellationToken = default);
}
