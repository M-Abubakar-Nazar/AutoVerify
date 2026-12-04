using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Services;

public interface IVehicleMessagingService
{
    Task<(bool Succeeded, string Message)> SendToSellerAsync(int listingId, string buyerId, string body, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> ReplyAsync(int conversationId, string senderId, string body, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<VehicleConversationViewModel>> GetConversationsAsync(string userId, CancellationToken cancellationToken = default);
}
