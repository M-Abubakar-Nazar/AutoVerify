using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public class ListingPromotion
{
    public int Id { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public int CarListingId { get; set; }
    public CarListing CarListing { get; set; } = null!;
    [Required]
    public string SellerId { get; set; } = string.Empty;
    public decimal Fee { get; set; }
    [Required, MaxLength(20)]
    public string Status { get; set; } = "Active";
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public DateTime? ReminderSentAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
