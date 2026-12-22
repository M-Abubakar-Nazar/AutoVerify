using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public class InspectionPayment
{
    public int Id { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public int CarInquiryId { get; set; }
    public CarInquiry CarInquiry { get; set; } = null!;
    [Required, MaxLength(20)]
    public string Status { get; set; } = "Successful";
    [Required, MaxLength(30)]
    public string PaymentMethod { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SettledAtUtc { get; set; }
}

public class InspectionRefund
{
    public int Id { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public int CarInquiryId { get; set; }
    public CarInquiry CarInquiry { get; set; } = null!;
    [Required, MaxLength(20)]
    public string Status { get; set; } = "Refunded";
    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    [Required]
    public string RequestedById { get; set; } = string.Empty;
    public string? ProcessedById { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }
}

public class InspectionReport
{
    public int Id { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public int CarInquiryId { get; set; }
    public CarInquiry CarInquiry { get; set; } = null!;
    public int Version { get; set; }
    [Required, MaxLength(30)] public string Status { get; set; } = "Submitted";
    [Required, MaxLength(30)] public string OverallRating { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string EngineCondition { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string TransmissionCondition { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string BrakesCondition { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string SuspensionCondition { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string TyresCondition { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string ExteriorCondition { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string InteriorCondition { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string ElectricalCondition { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string LightsCondition { get; set; } = string.Empty;
    [MaxLength(30)] public string? EvBatteryHealth { get; set; }
    [MaxLength(30)] public string? EvChargingSystem { get; set; }
    [MaxLength(30)] public string? EvMotorDrivetrain { get; set; }
    [MaxLength(2000)] public string? Observations { get; set; }
    public DateTime InspectionDateUtc { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string InspectorId { get; set; } = string.Empty;
    public ApplicationUser Inspector { get; set; } = null!;
    public string? ReviewedById { get; set; }
    public int? SupersedesReportId { get; set; }
    [MaxLength(500)] public string? ReviewNotes { get; set; }
    public ICollection<InspectionReportImage> Images { get; set; } = new List<InspectionReportImage>();
}

public class InspectionReportImage
{
    public int Id { get; set; }
    public int InspectionReportId { get; set; }
    public InspectionReport InspectionReport { get; set; } = null!;
    [Required, MaxLength(30)] public string Component { get; set; } = string.Empty;
    [Required, MaxLength(300)] public string Path { get; set; } = string.Empty;
}

public class InspectionReschedule
{
    public int Id { get; set; }
    public int CarInquiryId { get; set; }
    public CarInquiry CarInquiry { get; set; } = null!;
    public DateTime PreviousAppointmentAtUtc { get; set; }
    public DateTime ProposedAppointmentAtUtc { get; set; }
    [Required, MaxLength(500)] public string BuyerReason { get; set; } = string.Empty;
    [Required, MaxLength(40)] public string Status { get; set; } = "PendingSellerConfirmation";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SellerRespondedAtUtc { get; set; }
    [MaxLength(500)] public string? SellerResponseNote { get; set; }
    public string? SellerRespondedById { get; set; }
    public DateTime? AdminConfirmedAtUtc { get; set; }
    public string? AdminConfirmedById { get; set; }
    public string? ConfirmedInspectorId { get; set; }
    public DateTime? FinalAppointmentAtUtc { get; set; }
}
