using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public sealed class SecurityAuditEvent
{
    public long Id { get; set; }
    [MaxLength(450)] public string? ActorId { get; set; }
    [Required, MaxLength(80)] public string EventType { get; set; } = string.Empty;
    [MaxLength(120)] public string? RelatedType { get; set; }
    [MaxLength(100)] public string? RelatedId { get; set; }
    [Required, MaxLength(30)] public string Outcome { get; set; } = "Succeeded";
    [MaxLength(1000)] public string? Details { get; set; }
    [MaxLength(64)] public string? ClientAddressHash { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
