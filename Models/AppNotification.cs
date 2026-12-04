using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public class AppNotification
{
    public int Id { get; set; }

    [Required]
    public string RecipientId { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string EventType { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Message { get; set; } = string.Empty;

    [MaxLength(80)]
    public string? RelatedEntity { get; set; }

    public int? RelatedEntityId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? ReadAtUtc { get; set; }
}
