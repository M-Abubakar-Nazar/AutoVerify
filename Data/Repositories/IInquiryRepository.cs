using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Data.Repositories;

public interface IInquiryRepository
{
    Task<IReadOnlyList<InquiryViewModel>> GetBuyerInquiriesAsync(
        string buyerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InquiryViewModel>> GetSellerInquiriesAsync(
        string sellerId, CancellationToken cancellationToken = default);

    Task<InspectorDashboardViewModel> GetInspectorDashboardAsync(
        string inspectorId, CancellationToken cancellationToken = default);

    Task<bool> ClaimInspectionAsync(
        int inquiryId, string inspectorId, CancellationToken cancellationToken = default);


    Task<InspectionNotificationRecipients?> GetNotificationRecipientsAsync(
        int inquiryId, CancellationToken cancellationToken = default);

    Task<int> CreateAsync(CarInquiry inquiry, CancellationToken cancellationToken = default);
    Task<int> CreateBuyerInspectionRequestAsync(CarInquiry request, CancellationToken cancellationToken = default);

    Task<bool> HasActiveBuyerRequestAsync(int carListingId, string buyerId, CancellationToken cancellationToken = default);
    Task<int> CreateSellerInspectionRequestAsync(CarInquiry request, decimal sellerPayment, CancellationToken cancellationToken = default);
    Task<bool> DecideSellerRequestAsync(int inquiryId, string sellerId, bool approve, CancellationToken cancellationToken = default);
    Task<bool> AssignInspectorAsync(int inquiryId, string inspectorId, DateTime appointmentAtUtc, CancellationToken cancellationToken = default);
    Task<bool> PayBuyerInspectionAsync(int inquiryId, string buyerId, CancellationToken cancellationToken = default);
    Task<bool> CancelBuyerInspectionAsync(int inquiryId, string buyerId, string reason, CancellationToken cancellationToken = default);
    Task<bool> CancelSellerInspectionAsync(int inquiryId, string sellerId, string reason, CancellationToken cancellationToken = default);
    Task<bool> StartInspectionAsync(int inquiryId, string inspectorId, CancellationToken cancellationToken = default);
}
