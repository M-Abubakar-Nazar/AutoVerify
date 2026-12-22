using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public class PromotionPayment
{
    public int Id { get; set; }
    public int ListingPromotionId { get; set; }
    public ListingPromotion ListingPromotion { get; set; } = null!;
    [Required, MaxLength(20)]
    public string Status { get; set; } = "Successful";
    [Required, MaxLength(30)]
    public string PaymentMethod { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
