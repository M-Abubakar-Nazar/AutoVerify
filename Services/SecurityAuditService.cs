using System.Security.Cryptography;
using System.Text;
using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Services;

public sealed class SecurityAuditService(ApplicationDbContext db) : ISecurityAuditService
{
    public async Task RecordAsync(string eventType, string outcome, string? actorId = null, string? relatedType = null,
        string? relatedId = null, string? details = null, string? clientAddress = null,
        CancellationToken cancellationToken = default)
    {
        var addressHash = string.IsNullOrWhiteSpace(clientAddress)
            ? null
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clientAddress)));
        db.SecurityAuditEvents.Add(new SecurityAuditEvent
        {
            ActorId = Cut(actorId, 450),
            EventType = Cut(eventType, 80) ?? "Unknown",
            RelatedType = Cut(relatedType, 120),
            RelatedId = Cut(relatedId, 100),
            Outcome = Cut(outcome, 30) ?? "Succeeded",
            Details = Cut(details, 1000),
            ClientAddressHash = addressHash,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string? Cut(string? value, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, maxLength)];
}
