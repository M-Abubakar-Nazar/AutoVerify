using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Services;

public interface IManagedSaleService
{
    Task<(bool Succeeded, string Message)> RequestAsync(int listingId, string sellerId, bool accepted, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManagedSaleCase>> GetSellerCasesAsync(string sellerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManagedSaleCase>> GetAdminCasesAsync(CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> EvaluateAsync(int caseId, decimal marketValue, string adminId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> RespondToEstimateAsync(int caseId, string sellerId, bool accept, decimal? askingPrice, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> RespondToExtensionAsync(int caseId, string sellerId, bool accept, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> RequestCancellationAsync(int caseId, string sellerId, string reason, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> ReportIndependentSaleAsync(int caseId, string sellerId, string reason, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> CompletePhysicalInspectionAsync(int caseId, string adminId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> RecordSaleAsync(int caseId, decimal salePrice, string adminId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> RecordPayoutAsync(int caseId, string adminId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> CloseWithSellerChargeAsync(int caseId, string eventType, string reason, string adminId, CancellationToken cancellationToken = default);
}
