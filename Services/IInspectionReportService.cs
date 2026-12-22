using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Services;

public interface IInspectionReportService
{
    Task<(bool Succeeded, string Message)> SubmitAsync(InspectionReportInputModel input, string inspectorId, string uploadRoot, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InspectionReport>> GetSubmittedAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InspectionReport>> GetPublishedAsync(CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> ReviewAsync(int reportId, string adminId, bool publish, string? notes, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> RestrictPublishedAsync(int reportId, string adminId, string reason, CancellationToken cancellationToken = default);
}
