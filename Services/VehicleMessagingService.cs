using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using Microsoft.EntityFrameworkCore;

namespace AutoVerifyMVC.Services;

public sealed class VehicleMessagingService(ApplicationDbContext db, INotificationService notifications) : IVehicleMessagingService
{
    public async Task<(bool Succeeded, string Message)> SendToSellerAsync(
        int listingId, string buyerId, string body, CancellationToken cancellationToken = default)
    {
        var text = Normalize(body);
        if (text is null) return (false, "Enter a message of 1–2,000 characters.");
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var listing = await db.CarListings.FirstOrDefaultAsync(item => item.Id == listingId && item.Status == "Available", cancellationToken);
        if (listing is null || string.IsNullOrEmpty(listing.SellerId)) return (false, "This listing is unavailable for seller messages.");
        if (listing.SellerId == buyerId) return (false, "You cannot message yourself about your listing.");
        var conversation = await db.VehicleConversations.FirstOrDefaultAsync(item => item.CarListingId == listingId && item.BuyerId == buyerId, cancellationToken);
        if (conversation is null)
        {
            conversation = new VehicleConversation { CarListingId = listingId, BuyerId = buyerId };
            db.VehicleConversations.Add(conversation);
        }
        AddMessage(conversation, buyerId, text);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifications.SendAsync(listing.SellerId, "SellerMessageReceived", "A buyer sent you a message about a vehicle listing.", "VehicleConversation", conversation.Id, cancellationToken);
        return (true, "Message sent to the seller.");
    }

    public async Task<(bool Succeeded, string Message)> ReplyAsync(
        int conversationId, string senderId, string body, CancellationToken cancellationToken = default)
    {
        var text = Normalize(body);
        if (text is null) return (false, "Enter a message of 1–2,000 characters.");
        var conversation = await db.VehicleConversations.Include(item => item.CarListing)
            .FirstOrDefaultAsync(item => item.Id == conversationId, cancellationToken);
        if (conversation is null) return (false, "Conversation not found.");
        var sellerId = conversation.CarListing.SellerId;
        if (senderId != conversation.BuyerId && senderId != sellerId)
            return (false, "You are not a participant in this conversation.");
        if (senderId == conversation.BuyerId && conversation.CarListing.Status != "Available")
            return (false, "The listing is no longer available for buyer replies.");
        AddMessage(conversation, senderId, text);
        await db.SaveChangesAsync(cancellationToken);
        var recipient = senderId == conversation.BuyerId ? sellerId : conversation.BuyerId;
        if (!string.IsNullOrEmpty(recipient))
            await notifications.SendAsync(recipient, "SellerMessageReceived", "You received a new message about a vehicle listing.", "VehicleConversation", conversation.Id, cancellationToken);
        return (true, "Message sent.");
    }

    public async Task<IReadOnlyList<VehicleConversationViewModel>> GetConversationsAsync(
        string userId, CancellationToken cancellationToken = default)
    {
        var conversations = await db.VehicleConversations
            .Where(item => item.BuyerId == userId || item.CarListing.SellerId == userId)
            .Include(item => item.CarListing).ThenInclude(item => item.Seller)
            .Include(item => item.Buyer)
            .Include(item => item.Messages).ThenInclude(item => item.Sender)
            .OrderByDescending(item => item.UpdatedAtUtc).ToListAsync(cancellationToken);
        var unread = conversations.SelectMany(item => item.Messages)
            .Where(item => item.SenderId != userId && item.ReadAtUtc == null).ToList();
        foreach (var message in unread) message.ReadAtUtc = DateTime.UtcNow;
        if (unread.Count > 0) await db.SaveChangesAsync(cancellationToken);

        return conversations.Select(item => new VehicleConversationViewModel
        {
            Id = item.Id,
            CarListingId = item.CarListingId,
            VehicleName = $"{item.CarListing.ModelYear} {item.CarListing.Make} {item.CarListing.Model} {item.CarListing.Trim}".Trim(),
            OtherPartyName = item.BuyerId == userId
                ? item.CarListing.Seller?.FullName ?? "Seller"
                : item.Buyer.FullName,
            UpdatedAtUtc = item.UpdatedAtUtc,
            Messages = item.Messages.OrderBy(message => message.CreatedAtUtc).Select(message => new VehicleMessageViewModel
            {
                SenderId = message.SenderId,
                SenderName = message.SenderId == userId ? "You" : message.Sender.FullName,
                Body = message.Body,
                CreatedAtUtc = message.CreatedAtUtc,
                IsMine = message.SenderId == userId
            }).ToList()
        }).ToList();
    }

    private static void AddMessage(VehicleConversation conversation, string senderId, string body)
    {
        var now = DateTime.UtcNow;
        conversation.Messages.Add(new VehicleMessage { SenderId = senderId, Body = body, CreatedAtUtc = now });
        conversation.UpdatedAtUtc = now;
    }

    private static string? Normalize(string? body)
    {
        var text = body?.Trim();
        return string.IsNullOrEmpty(text) || text.Length > 2000 ? null : text;
    }
}
