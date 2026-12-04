using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public class ManagedSaleCase
{
    public int Id { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public int CarListingId { get; set; }
    public CarListing CarListing { get; set; } = null!;
    public ICollection<ManagedSaleActivity> Activities { get; set; } = new List<ManagedSaleActivity>();
    [Required] public string SellerId { get; set; } = string.Empty;
    [Required, MaxLength(40)] public string Status { get; set; } = "EvaluationRequested";
    [Required, MaxLength(30)] public string AgreementVersion { get; set; } = ManagedSaleAgreement.CurrentVersion;
    [Required, MaxLength(30)] public string AgreementLanguageVersion { get; set; } = "en-ur-v1";
    public DateTime AgreementAcceptedAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? EvaluationAtUtc { get; set; }
    public decimal? EstimatedMarketValue { get; set; }
    public decimal? SuggestedAskMinimum { get; set; }
    public decimal? SuggestedAskMaximum { get; set; }
    public decimal? AcceptedAskingPrice { get; set; }
    public bool? SellerAcceptedEstimate { get; set; }
    public DateTime? SellerAcceptedEstimateAtUtc { get; set; }
    public DateTime? MarketingStartedAtUtc { get; set; }
    public DateTime? FreeExtensionStartedAtUtc { get; set; }
    public DateTime? MandateEndsAtUtc { get; set; }
    public DateTime? CancellationRequestedAtUtc { get; set; }
    [MaxLength(500)] public string? CancellationRequestReason { get; set; }
    public DateTime? IndependentSaleReportedAtUtc { get; set; }
    [MaxLength(500)] public string? IndependentSaleReportReason { get; set; }
    public decimal InspectionExpense { get; set; }
    public decimal? SalePrice { get; set; }
    public DateTime? BuyerPaymentClearedAtUtc { get; set; }
    public decimal CommissionRate { get; set; }
    public decimal PercentageCommission { get; set; }
    public decimal GrossCompanyDeduction { get; set; }
    public decimal SellerNetPayout { get; set; }
    [MaxLength(40)] public string? SettlementStatus { get; set; }
    public DateTime? PayoutDueAtUtc { get; set; }
    public DateTime? PaidOutAtUtc { get; set; }
    [MaxLength(40)] public string? ClosureEvent { get; set; }
    public decimal PenaltyAmount { get; set; }
    [MaxLength(500)] public string? AdminDecisionReason { get; set; }
    public string? LastChangedById { get; set; }
    public DateTime? LastChangedAtUtc { get; set; }
}

public static class ManagedSaleAgreement
{
    public const string CurrentVersion = "draft-en-ur-v1";

    public const string English = "DRAFT FOR REVIEW — AutoVerify will make reasonable efforts to evaluate, market, coordinate viewings, handle buyer inquiries and support negotiations for the vehicle. The seller must provide accurate details, documents and safe access to the vehicle, respond promptly and disclose material changes. The initial mandate lasts 30 days; if unsold, it includes 15 additional days of free listing and Sell It For Me access. Sale is not guaranteed. A physical inspection may change the preliminary valuation. If the seller independently sells during the active mandate, the stated charge is the full inspection fee plus PKR 30,000. If the seller voluntarily cancels without independently selling, the stated charge is the full inspection fee plus PKR 10,000. Only one applicable outcome is recorded for an event. On a completed managed sale, the stated commission and inspection expense are deducted from cleared buyer funds and the simulated seller payout is due within one day. Disputes are reviewed by an AutoVerify administrator. This project agreement is a draft and requires review by a Pakistan-qualified lawyer before commercial use.";

    public const string Urdu = "جائزے کے لیے مسودہ — AutoVerify گاڑی کی ابتدائی جانچ، تشہیر، خریداروں سے رابطے، ملاقاتوں کے انتظام اور گفت و شنید میں مناسب کوشش کرے گا۔ فروخت کنندہ درست معلومات اور دستاویزات دے گا، گاڑی تک محفوظ رسائی فراہم کرے گا، بروقت جواب دے گا اور اہم تبدیلیوں سے آگاہ کرے گا۔ ابتدائی مدت 30 دن ہے؛ گاڑی فروخت نہ ہونے پر 15 دن کی اضافی مفت لسٹنگ اور Sell It For Me سہولت ہوگی۔ فروخت کی ضمانت نہیں ہے۔ جسمانی معائنے کے بعد ابتدائی قیمت کی سفارش تبدیل ہوسکتی ہے۔ فعال مدت میں فروخت کنندہ خود گاڑی فروخت کرے تو مکمل معائنے کی فیس اور 30,000 پاکستانی روپے کا جرمانہ درج ہوگا۔ اگر فروخت کنندہ خود فروخت کیے بغیر رضاکارانہ طور پر معاہدہ ختم کرے تو مکمل معائنے کی فیس اور 10,000 پاکستانی روپے کا جرمانہ درج ہوگا۔ ایک واقعے پر صرف ایک متعلقہ نتیجہ لاگو ہوگا۔ کامیاب managed sale پر خریدار کی کلیئر شدہ رقم سے طے شدہ کمیشن اور معائنے کا خرچ منہا ہوگا اور simulated ادائیگی ایک دن کے اندر واجب ہوگی۔ تنازعات کا جائزہ AutoVerify کا منتظم لے گا۔ یہ تعلیمی منصوبے کا مسودہ ہے؛ تجارتی استعمال سے پہلے پاکستان میں وکالت کے اہل وکیل سے جائزہ ضروری ہے۔";
}

public class ManagedSaleActivity
{
    public int Id { get; set; }
    public int ManagedSaleCaseId { get; set; }
    public ManagedSaleCase ManagedSaleCase { get; set; } = null!;
    public string? ActorId { get; set; }
    [Required, MaxLength(50)] public string EventType { get; set; } = string.Empty;
    [Required, MaxLength(40)] public string PreviousStatus { get; set; } = string.Empty;
    [Required, MaxLength(40)] public string NewStatus { get; set; } = string.Empty;
    [MaxLength(500)] public string? Reason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
