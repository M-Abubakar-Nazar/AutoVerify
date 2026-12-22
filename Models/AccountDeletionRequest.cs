using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public sealed class AccountDeletionRequest
{
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    [Required, MaxLength(1000)]
    public string Reason { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string Status { get; set; } = "Pending";

    public DateTime CreatedAtUtc { get; set; }
    public string? ProcessedById { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }

    [MaxLength(1000)]
    public string? AdminNote { get; set; }
}
