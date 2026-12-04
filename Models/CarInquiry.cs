using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public class CarInquiry
{
    public int Id { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];

    public int CarListingId { get; set; }
    public CarListing CarListing { get; set; } = null!;

    [Required]
    public string BuyerId { get; set; } = string.Empty;
    public ApplicationUser Buyer { get; set; } = null!;

    [MaxLength(1000)]
    public string Message { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string Status { get; set; } = "Pending";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public string? InspectorId { get; set; }
    public ApplicationUser? Inspector { get; set; }

    [MaxLength(30)]
    public string? EngineCondition { get; set; }

    [MaxLength(30)]
    public string? TransmissionCondition { get; set; }

    [MaxLength(30)]
    public string? BodyCondition { get; set; }

    [MaxLength(30)]
    public string? BrakesCondition { get; set; }

    [MaxLength(2000)]
    public string? InspectionNotes { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    [Required, MaxLength(20)]
    public string RequestType { get; set; } = "Buyer";

    public decimal InspectionFee { get; set; }

    public decimal CompanyConcession { get; set; }

    [MaxLength(100)]
    public string? FeeCategory { get; set; }

    public DateTime? SellerDecisionDueAtUtc { get; set; }

    public DateTime? SellerDecisionAtUtc { get; set; }

    public DateTime? PreferredDate1AtUtc { get; set; }

    public DateTime? PreferredDate2AtUtc { get; set; }

    [MaxLength(30)]
    public string? SellerDecision { get; set; }

    public DateTime? AppointmentAtUtc { get; set; }

    public DateTime? PaidAtUtc { get; set; }

    public string? CancellationActorId { get; set; }

    [MaxLength(500)]
    public string? CancellationReason { get; set; }

    public decimal RefundAmount { get; set; }

    [MaxLength(30)]
    public string? RefundStatus { get; set; }

    [MaxLength(500)]
    public string? RefundReason { get; set; }

    public DateTime? RefundedAtUtc { get; set; }

    public ICollection<InspectionReport> Reports { get; set; } = new List<InspectionReport>();
}
