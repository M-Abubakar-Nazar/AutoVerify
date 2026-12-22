using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public static class PaymentMethodCodes
{
    public const string JazzCash = "JazzCash";
    public const string Easypaisa = "Easypaisa";
    public const string SadaPay = "SadaPay";
    public const string BankTransfer = "BankTransfer";

    public static readonly IReadOnlyList<(string Code, string Name)> All =
    [
        (JazzCash, "JazzCash"),
        (Easypaisa, "Easypaisa"),
        (SadaPay, "SadaPay"),
        (BankTransfer, "Bank Transfer")
    ];
}

public sealed class PaymentMethodConfiguration
{
    [Key, MaxLength(30)] public string Code { get; set; } = string.Empty;
    [Required, MaxLength(50)] public string DisplayName { get; set; } = string.Empty;
    [MaxLength(150)] public string AccountTitle { get; set; } = string.Empty;
    [MaxLength(200)] public string AccountIdentifier { get; set; } = string.Empty;
    [MaxLength(1000)] public string Instructions { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string? UpdatedById { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}

public sealed class PaymentVerification
{
    public int Id { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    [Required] public string ApplicantId { get; set; } = string.Empty;
    public ApplicationUser Applicant { get; set; } = null!;
    [MaxLength(20)] public string? ServiceType { get; set; }
    public int? CarInquiryId { get; set; }
    public CarInquiry? CarInquiry { get; set; }
    public int? ListingPromotionId { get; set; }
    public ListingPromotion? ListingPromotion { get; set; }
    public decimal Amount { get; set; }
    [Required, MaxLength(30)] public string PaymentMethodCode { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string TransactionReference { get; set; } = string.Empty;
    [Required, MaxLength(300)] public string ReceiptStorageName { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string ReceiptFileName { get; set; } = string.Empty;
    [Required, MaxLength(40)] public string ReceiptContentType { get; set; } = string.Empty;
    [Required, MaxLength(30)] public string Status { get; set; } = "AwaitingVerification";
    public DateTime SubmittedAtUtc { get; set; }
    public string? ReviewedById { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    [MaxLength(500)] public string? RejectionReason { get; set; }
    public ICollection<PaymentVerificationDecision> Decisions { get; set; } = new List<PaymentVerificationDecision>();
    public string StatusLabel => Status switch
    {
        "AwaitingVerification" => "Awaiting Verification",
        "Approved" => "Payment Approved",
        "Rejected" => "Payment Rejected",
        "Cancelled" => "Cancelled",
        _ => Status
    };
    public string PaymentMethodDisplayName => PaymentMethodCode == PaymentMethodCodes.BankTransfer
        ? "Bank Transfer" : PaymentMethodCode;
}

public sealed class PaymentVerificationDecision
{
    public int Id { get; set; }
    public int PaymentVerificationId { get; set; }
    public PaymentVerification PaymentVerification { get; set; } = null!;
    [Required] public string AdministratorId { get; set; } = string.Empty;
    public ApplicationUser Administrator { get; set; } = null!;
    [Required, MaxLength(20)] public string Decision { get; set; } = string.Empty;
    public DateTime ReviewedAtUtc { get; set; }
    [MaxLength(500)] public string? Reason { get; set; }
}

public sealed class PaymentSubmissionInputModel
{
    public int? CarInquiryId { get; set; }
    public int? ListingPromotionId { get; set; }
    [Required, MaxLength(30)] public string PaymentMethodCode { get; set; } = string.Empty;
    [Required, StringLength(100, MinimumLength = 3)] public string TransactionReference { get; set; } = string.Empty;
    [Required] public Microsoft.AspNetCore.Http.IFormFile? Receipt { get; set; }
}

public sealed class PaymentSubmissionViewModel
{
    public int? CarInquiryId { get; set; }
    public int? ListingPromotionId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "PKR";
    public IReadOnlyList<PaymentMethodConfiguration> Methods { get; set; } = [];
    public IReadOnlyList<PaymentVerification> RecentSubmissions { get; set; } = [];
    public bool CanSubmit { get; set; }
    public string? ErrorMessage { get; set; }
    public string? SelectedPaymentMethodCode { get; set; }
}

public sealed class PaymentMethodConfigurationInputModel : IValidatableObject
{
    [Required, MaxLength(30)] public string Code { get; set; } = string.Empty;
    [MaxLength(150)] public string? AccountTitle { get; set; }
    [MaxLength(200)] public string? AccountIdentifier { get; set; }
    [MaxLength(1000)] public string? Instructions { get; set; }
    public bool IsEnabled { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsEnabled) yield break;

        if (string.IsNullOrWhiteSpace(AccountTitle))
            yield return new ValidationResult("Official account title is required to enable a payment method.", [nameof(AccountTitle)]);
        if (string.IsNullOrWhiteSpace(AccountIdentifier))
            yield return new ValidationResult("Account number or IBAN is required to enable a payment method.", [nameof(AccountIdentifier)]);
        if (string.IsNullOrWhiteSpace(Instructions))
            yield return new ValidationResult("Payment instructions are required to enable a payment method.", [nameof(Instructions)]);
    }
}

public sealed class AddPaymentMethodInputModel
{
    [Required, StringLength(30, MinimumLength = 3)] public string DisplayName { get; set; } = string.Empty;
}

public sealed class PaymentDecisionInputModel
{
    public int PaymentVerificationId { get; set; }
    public bool Approve { get; set; }
    [MaxLength(500)] public string? Reason { get; set; }
}
