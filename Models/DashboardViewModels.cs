using AutoVerifyMVC.Services;

namespace AutoVerifyMVC.Models;

public class CarListingViewModel
{
    public int Id { get; set; }
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string Trim { get; set; } = string.Empty;
    public int ModelYear { get; set; }
    public decimal Price { get; set; }
    public int MileageKm { get; set; }
    public int? EngineCapacityCc { get; set; }
    public bool IsImported { get; set; }
    public bool IsFourWheelDrive { get; set; }
    public bool IsHighEndCategory { get; set; }
    public bool IsElectricVehicle { get; set; }
    public string Engine { get; set; } = string.Empty;
    public string Transmission { get; set; } = string.Empty;
    public string FuelType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string BodyType { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string SellerName { get; set; } = string.Empty;
    public string? SellerId { get; set; }
    public bool IsSeedData { get; set; }
    public bool IsPromotionActive { get; set; }
    public bool IsManagedSale { get; set; }
    public DateTime? PromotionEndsAtUtc { get; set; }
    public bool IsFavorite { get; set; }
    public IReadOnlyList<string> GalleryImagePaths { get; set; } = [];
    public IReadOnlyList<CarListingImageViewModel> GalleryImages { get; set; } = [];
}

public class CarListingImageViewModel
{
    public int Id { get; set; }
    public string Path { get; set; } = string.Empty;
}

public class CarListingPageViewModel
{
    public IReadOnlyList<CarListingViewModel> Cars { get; set; } = [];
    public bool HasMore { get; set; }
}

public sealed class CarSearchFilters
{
    public int? MinimumYear { get; set; }
    public int? MaximumYear { get; set; }
    public int? MinimumEngineCc { get; set; }
    public int? MaximumEngineCc { get; set; }
    public decimal? MinimumPrice { get; set; }
    public decimal? MaximumPrice { get; set; }
    public string? Location { get; set; }
    public string? FuelType { get; set; }
    public string? Transmission { get; set; }
    public bool? IsImported { get; set; }
    public string? BodyType { get; set; }
    public bool? IsFourWheelDrive { get; set; }
    public string? SortBy { get; set; }
}

public class VehicleDetailsViewModel
{
    public CarListing Vehicle { get; set; } = null!;
    public IReadOnlyList<InspectionReport> PublishedReports { get; set; } = [];
    public IReadOnlyList<CarInquiry> LegacyPublishedReports { get; set; } = [];
    public bool CanViewReports { get; set; }
    public IReadOnlyList<CarListingImage> ListingImages { get; set; } = [];
    public decimal? EstimatedInspectionFee { get; set; }
    public string? EstimatedInspectionCategory { get; set; }
    public bool HasActiveBuyerRequest { get; set; }
}

public class CarStatusViewModel
{
    public int Id { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? SellerId { get; set; }
}

public class InquiryViewModel
{
    public int Id { get; set; }
    public int CarListingId { get; set; }
    public string VehicleName { get; set; } = string.Empty;
    public string BuyerName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string SellerName { get; set; } = string.Empty;
    public string InspectorName { get; set; } = string.Empty;
    public string? InspectorId { get; set; }
    public string ImagePath { get; set; } = string.Empty;
    public bool IsElectricVehicle { get; set; }
    public string? EngineCondition { get; set; }
    public string? TransmissionCondition { get; set; }
    public string? BodyCondition { get; set; }
    public string? BrakesCondition { get; set; }
    public string? InspectionNotes { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string RequestType { get; set; } = "Buyer";
    public decimal InspectionFee { get; set; }
    public decimal SellerPayment => InspectionFeeCalculator.CalculateSellerPayment(InspectionFee);
    public decimal CompanyConcession { get; set; }
    public string? FeeCategory { get; set; }
    public string? PaymentStatus { get; set; }
    public string? PaymentVerificationStatus { get; set; }
    public string? PaymentRejectionReason { get; set; }
    public DateTime? AppointmentAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public DateTime? SellerDecisionDueAtUtc { get; set; }
    public DateTime? PreferredDate1AtUtc { get; set; }
    public DateTime? PreferredDate2AtUtc { get; set; }
    public decimal RefundAmount { get; set; }
    public string? RefundStatus { get; set; }
}

public sealed record InspectionNotificationRecipients(
    string BuyerId, string? SellerId, string? InspectorId, DateTime? PaidAtUtc);

public class InspectorDashboardViewModel
{
    public int AvailableInspections { get; set; }
    public int ActiveInspections { get; set; }
    public int CompletedInspections { get; set; }
    public IReadOnlyList<InquiryViewModel> Queue { get; set; } = [];
    public IReadOnlyList<InquiryViewModel> AssignedInspections { get; set; } = [];
}

public class InspectorDashboardStats
{
    public int AvailableInspections { get; set; }
    public int ActiveInspections { get; set; }
    public int CompletedInspections { get; set; }
}

public class InspectionReportInputModel
{
    public int InquiryId { get; set; }

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string EngineCondition { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string TransmissionCondition { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string BrakesCondition { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string? BodyCondition { get; set; }

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string OverallRating { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string SuspensionCondition { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string TyresCondition { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string ExteriorCondition { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string InteriorCondition { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string ElectricalCondition { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string LightsCondition { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string? EvBatteryHealth { get; set; }
    [System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string? EvChargingSystem { get; set; }
    [System.ComponentModel.DataAnnotations.RegularExpression("^(Excellent|Good|Poor)$")]
    public string? EvMotorDrivetrain { get; set; }

    public Microsoft.AspNetCore.Http.IFormFile? EnginePhoto { get; set; }
    public Microsoft.AspNetCore.Http.IFormFile? InteriorPhoto { get; set; }
    public Microsoft.AspNetCore.Http.IFormFile? BodyPhoto { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(2000)]
    public string? InspectionNotes { get; set; }
}

public class AdminDashboardViewModel
{
    public string UserSearch { get; set; } = string.Empty;
    public int TotalUsers { get; set; }
    public int ActiveUsers { get; set; }
    public int BuyerCount { get; set; }
    public int SellerCount { get; set; }
    public int InspectorCount { get; set; }
    public int AdministratorCount { get; set; }
    public int TotalListings { get; set; }
    public int AvailableListings { get; set; }
    public int PendingInquiries { get; set; }
    public int ActiveInspections { get; set; }
    public int CompletedInspections { get; set; }
    public int TotalInquiries { get; set; }
    public IReadOnlyList<AdminUserRowViewModel> Users { get; set; } = [];
    public IReadOnlyList<AdminInquiryRowViewModel> Inquiries { get; set; } = [];
    public IReadOnlyList<AdminListingRowViewModel> Listings { get; set; } = [];
    public IReadOnlyList<AdminPromotionRowViewModel> Promotions { get; set; } = [];
    public IReadOnlyList<ManagedSaleCase> ManagedSaleCases { get; set; } = [];
    public IReadOnlyList<InspectionReport> SubmittedReports { get; set; } = [];
    public IReadOnlyList<InspectionReport> PublishedReports { get; set; } = [];
    public IReadOnlyList<InspectionRefund> PendingRefunds { get; set; } = [];
    public IReadOnlyList<InspectionReschedule> PendingReschedules { get; set; } = [];
    public IReadOnlyList<AccountDeletionRequest> PendingAccountDeletions { get; set; } = [];
    public IReadOnlyList<AdminInspectorOptionViewModel> InspectorOptions { get; set; } = [];
}

public class AdminInspectorOptionViewModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class AdminPromotionRowViewModel
{
    public int Id { get; set; }
    public string VehicleName { get; set; } = string.Empty;
    public string SellerName { get; set; } = string.Empty;
    public decimal Fee { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public DateTime? ReminderSentAtUtc { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;
}

public class AdminUserRowViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Roles { get; set; } = string.Empty;
    public bool IsSuspended { get; set; }
}

public sealed class AdminAccountCountsViewModel
{
    public int TotalUsers { get; set; }
    public int ActiveUsers { get; set; }
    public int BuyerCount { get; set; }
    public int SellerCount { get; set; }
    public int InspectorCount { get; set; }
    public int AdministratorCount { get; set; }
}

public sealed class AccountDeletionRequestViewModel
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(1000, MinimumLength = 10)]
    public string Reason { get; set; } = string.Empty;
}

public class AdminInquiryRowViewModel
{
    public int Id { get; set; }
    public string VehicleName { get; set; } = string.Empty;
    public string BuyerName { get; set; } = string.Empty;
    public string SellerName { get; set; } = string.Empty;
    public string InspectorName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string RequestType { get; set; } = "Buyer";
    public decimal InspectionFee { get; set; }
    public decimal CompanyConcession { get; set; }
    public string? PaymentStatus { get; set; }
    public string? PaymentVerificationStatus { get; set; }
    public string? PaymentRejectionReason { get; set; }
    public DateTime? PreferredDate1AtUtc { get; set; }
    public DateTime? PreferredDate2AtUtc { get; set; }
}

public class AdminListingRowViewModel
{
    public int Id { get; set; }
    public string VehicleName { get; set; } = string.Empty;
    public string SellerName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string Status { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public bool IsRemoved => Status == "Removed";
    public bool IsHighEndCategory { get; set; }
}

public class CreateInspectorAccountViewModel
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(200)]
    public string FullName { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.EmailAddress]
    public string Email { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MinLength(12)]
    public string TemporaryPassword { get; set; } = string.Empty;
}

public class BuyerDashboardViewModel
{
    public IReadOnlyList<CarListingViewModel> Cars { get; set; } = [];
    public IReadOnlyList<InquiryViewModel> Inquiries { get; set; } = [];
    public IReadOnlyList<CarListingViewModel> FavoriteCars { get; set; } = [];
    public AccountDeletionRequest? LatestDeletionRequest { get; set; }
    public int PendingInquiries => Inquiries.Count(inquiry => inquiry.Status == "Pending");
    public int TotalInquiries => Inquiries.Count;
}

public class VehicleConversationsViewModel
{
    public IReadOnlyList<VehicleConversationViewModel> Conversations { get; set; } = [];
}

public class VehicleConversationViewModel
{
    public int Id { get; set; }
    public int CarListingId { get; set; }
    public string VehicleName { get; set; } = string.Empty;
    public string OtherPartyName { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
    public IReadOnlyList<VehicleMessageViewModel> Messages { get; set; } = [];
}

public class VehicleMessageViewModel
{
    public string SenderId { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public bool IsMine { get; set; }
}

public class SendVehicleMessageInputModel
{
    public int ListingId { get; set; }
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.StringLength(2000, MinimumLength = 1)]
    public string Body { get; set; } = string.Empty;
}

public class SellerDashboardViewModel
{
    public IReadOnlyList<CarListingViewModel> Cars { get; set; } = [];
    public IReadOnlyList<InquiryViewModel> Inquiries { get; set; } = [];
    public CreateCarListingViewModel CreateListing { get; set; } = new();
    public int ActiveListings { get; set; }
    public int ReservedListings { get; set; }
    public int UnavailableListings { get; set; }
    public int SoldListings { get; set; }
    public int TotalInquiries { get; set; }
    public int PendingInquiries { get; set; }
    public IReadOnlyList<ManagedSaleCase> ManagedSaleCases { get; set; } = [];
    public IReadOnlyList<InspectionReschedule> PendingReschedules { get; set; } = [];
    public AccountDeletionRequest? LatestDeletionRequest { get; set; }
}

public class CreateCarListingViewModel
{
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(80)]
    public string Make { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(100)]
    public string Model { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.MaxLength(100)]
    public string Trim { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Range(1980, 2035)]
    public int ModelYear { get; set; }

    [System.ComponentModel.DataAnnotations.Range(typeof(decimal), "1", "1000000000")]
    public decimal Price { get; set; }

    [System.ComponentModel.DataAnnotations.Range(0, 2000000)]
    public int MileageKm { get; set; }

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.Range(1, 10000)]
    [System.ComponentModel.DataAnnotations.Display(Name = "Engine capacity (CC)")]
    public int EngineCapacityCc { get; set; }

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(100)]
    public string Location { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(40)]
    public string BodyType { get; set; } = string.Empty;

    public bool IsImported { get; set; }
    public bool IsFourWheelDrive { get; set; }
    public bool IsElectricVehicle { get; set; }

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(100)]
    public string Engine { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(80)]
    public string Transmission { get; set; } = string.Empty;

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(40)]
    public string FuelType { get; set; } = "Petrol";

    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.MaxLength(1500)]
    public string Description { get; set; } = string.Empty;

    public string ImagePath { get; set; } = "/assets/images/Default.png";
    public List<Microsoft.AspNetCore.Http.IFormFile> Images { get; set; } = [];
}

public class EditCarListingViewModel
{
    public int ListingId { get; set; }
    public CreateCarListingViewModel Listing { get; set; } = new();
    public IReadOnlyList<string> Images { get; set; } = [];
}

public class InquiryRequestViewModel
{
    public int CarListingId { get; set; }

    public DateTime? PreferredDate1At { get; set; }

    public DateTime? PreferredDate2At { get; set; }

    [System.ComponentModel.DataAnnotations.MaxLength(1000)]
    public string? Message { get; set; }
}

public class UpdateListingStatusViewModel
{
    public int ListingId { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class SellerDashboardStats
{
    public int ActiveListings { get; set; }
    public int ReservedListings { get; set; }
    public int UnavailableListings { get; set; }
    public int SoldListings { get; set; }
    public int TotalInquiries { get; set; }
    public int PendingInquiries { get; set; }
}

public sealed record CarPriceRangeBounds(
    decimal? MinimumPrice,
    decimal? MaximumPrice,
    bool MinimumInclusive,
    bool MaximumInclusive);

public static class CarPriceRanges
{
    private const decimal TwentyLakh = 2_000_000m;
    private const decimal ThirtyLakh = 3_000_000m;
    private const decimal FortyLakh = 4_000_000m;
    private const decimal FiftyLakh = 5_000_000m;
    private const decimal SeventyLakh = 7_000_000m;
    private const decimal NinetyLakh = 9_000_000m;
    private const decimal OneTwentyLakh = 12_000_000m;

    public static CarPriceRangeBounds GetBounds(string? key) => key switch
    {
        "under-20" => new(null, TwentyLakh, false, false),
        "20-30" => new(TwentyLakh, ThirtyLakh, true, false),
        "30-40" => new(ThirtyLakh, FortyLakh, true, false),
        "40-50" => new(FortyLakh, FiftyLakh, true, false),
        "50-70" => new(FiftyLakh, SeventyLakh, true, false),
        "70-90" => new(SeventyLakh, NinetyLakh, true, false),
        "90-120" => new(NinetyLakh, OneTwentyLakh, true, true),
        "120-plus" => new(OneTwentyLakh, null, false, false),
        _ => new(null, null, false, false)
    };
}
