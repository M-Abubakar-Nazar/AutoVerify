namespace AutoVerifyMVC.Services;

public interface ISecurityAuditService
{
    Task RecordAsync(string eventType, string outcome, string? actorId = null, string? relatedType = null,
        string? relatedId = null, string? details = null, string? clientAddress = null,
        CancellationToken cancellationToken = default);
}
