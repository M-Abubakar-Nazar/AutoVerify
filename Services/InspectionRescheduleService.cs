using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;

namespace AutoVerifyMVC.Services;

public sealed class InspectionRescheduleService(ApplicationDbContext db, INotificationService notifications, UserManager<ApplicationUser> userManager) : IInspectionRescheduleService
{
    public async Task<(bool Succeeded, string Message)> ProposeAsync(int inquiryId, string buyerId, DateTime proposedAtUtc, string reason, CancellationToken cancellationToken = default)
    {
        if (proposedAtUtc <= DateTime.UtcNow || string.IsNullOrWhiteSpace(reason)) return (false, "Choose a future appointment and enter why access to the vehicle needs to be rescheduled.");
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var inquiry = await db.CarInquiries.Include(item => item.CarListing)
            .FirstOrDefaultAsync(item => item.Id == inquiryId && item.BuyerId == buyerId && item.RequestType == "Buyer"
                && item.Status == "Scheduled" && item.PaidAtUtc != null && item.InspectorId != null && item.AppointmentAtUtc != null, cancellationToken);
        if (inquiry is null) return (false, "Only a paid, scheduled buyer inspection can be rescheduled.");
        var hasPending = await db.InspectionReschedules.AnyAsync(item => item.CarInquiryId == inquiryId
            && (item.Status == "PendingSellerConfirmation" || item.Status == "AwaitingAdminConfirmation"), cancellationToken);
        if (hasPending) return (false, "A reschedule request is already awaiting a decision.");
        var request = new InspectionReschedule
        {
            CarInquiryId = inquiry.Id,
            PreviousAppointmentAtUtc = inquiry.AppointmentAtUtc.GetValueOrDefault(),
            ProposedAppointmentAtUtc = proposedAtUtc,
            BuyerReason = reason.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };
        inquiry.Status = "ReschedulePendingSeller";
        db.InspectionReschedules.Add(request);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException) { return (false, "The inspection changed concurrently. Refresh and try again."); }
        if (!string.IsNullOrEmpty(inquiry.CarListing.SellerId))
            await notifications.SendAsync(inquiry.CarListing.SellerId, "InspectionRescheduleProposed", "The buyer proposed a new inspection time because vehicle access needs to change. Review and confirm or decline.", "InspectionReschedule", request.Id, cancellationToken);
        return (true, "Reschedule proposal sent to the seller. The current inspector appointment is paused until a decision is made.");
    }

    public async Task<(bool Succeeded, string Message)> SellerRespondAsync(int rescheduleId, string sellerId, bool accept, string? note, CancellationToken cancellationToken = default)
    {
        var request = await db.InspectionReschedules.Include(item => item.CarInquiry).ThenInclude(item => item.CarListing)
            .FirstOrDefaultAsync(item => item.Id == rescheduleId && item.Status == "PendingSellerConfirmation"
                && item.CarInquiry.CarListing.SellerId == sellerId && item.CarInquiry.Status == "ReschedulePendingSeller", cancellationToken);
        if (request is null) return (false, "This reschedule request is no longer awaiting your decision.");
        if (!accept && string.IsNullOrWhiteSpace(note)) return (false, "Enter a reason when declining the proposed time.");
        request.SellerRespondedAtUtc = DateTime.UtcNow;
        request.SellerRespondedById = sellerId;
        request.SellerResponseNote = note?.Trim();
        request.Status = accept ? "AwaitingAdminConfirmation" : "SellerDeclined";
        request.CarInquiry.Status = accept ? "RescheduleAwaitingAdmin" : "Scheduled";
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { return (false, "The inspection changed concurrently. Refresh and review the current appointment."); }
        var msg = accept
            ? "Seller accepted your proposed time. Admin must reconfirm inspector availability before the appointment changes."
            : $"Seller declined the proposed time. The original appointment remains scheduled. {request.SellerResponseNote}";
        await notifications.SendAsync(request.CarInquiry.BuyerId, accept ? "InspectionRescheduleSellerAccepted" : "InspectionRescheduleDeclined", msg, "InspectionReschedule", request.Id, cancellationToken);
        if (accept)
        {
            foreach (var admin in await userManager.GetUsersInRoleAsync("Administrator"))
                await notifications.SendAsync(admin.Id, "InspectionRescheduleAdminReview", $"Seller accepted reschedule request #{request.Id}; reconfirm inspector availability and appointment.", "InspectionReschedule", request.Id, cancellationToken);
        }
        return (true, accept ? "Seller confirmed. Admin will reconfirm inspector availability." : "The proposal was declined; the original appointment remains scheduled.");
    }

    public async Task<IReadOnlyList<InspectionReschedule>> GetAdminQueueAsync(CancellationToken cancellationToken = default) =>
        await db.InspectionReschedules.AsNoTracking().Where(item => item.Status == "AwaitingAdminConfirmation")
            .Include(item => item.CarInquiry).ThenInclude(item => item.CarListing)
            .Include(item => item.CarInquiry).ThenInclude(item => item.Buyer)
            .Include(item => item.CarInquiry).ThenInclude(item => item.Inspector)
            .OrderBy(item => item.SellerRespondedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<InspectionReschedule>> GetSellerQueueAsync(string sellerId, CancellationToken cancellationToken = default) =>
        await db.InspectionReschedules.AsNoTracking()
            .Where(item => item.Status == "PendingSellerConfirmation" && item.CarInquiry.CarListing.SellerId == sellerId)
            .Include(item => item.CarInquiry).ThenInclude(item => item.CarListing)
            .Include(item => item.CarInquiry).ThenInclude(item => item.Buyer)
            .OrderBy(item => item.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<(bool Succeeded, string Message, string? PreviousInspectorId)> AdminConfirmAsync(int rescheduleId, string inspectorId, DateTime appointmentAtUtc, string adminId, CancellationToken cancellationToken = default)
    {
        var request = await db.InspectionReschedules.Include(item => item.CarInquiry)
            .FirstOrDefaultAsync(item => item.Id == rescheduleId && item.Status == "AwaitingAdminConfirmation"
                && item.CarInquiry.Status == "RescheduleAwaitingAdmin", cancellationToken);
        if (request is null || appointmentAtUtc <= DateTime.UtcNow) return (false, "Choose a future appointment for an awaiting reschedule.", null);
        var oldInspectorId = request.CarInquiry.InspectorId;
        request.CarInquiry.InspectorId = inspectorId;
        request.CarInquiry.AppointmentAtUtc = appointmentAtUtc;
        request.CarInquiry.Status = "Scheduled";
        request.Status = "Confirmed";
        request.AdminConfirmedAtUtc = DateTime.UtcNow;
        request.AdminConfirmedById = adminId;
        request.ConfirmedInspectorId = inspectorId;
        request.FinalAppointmentAtUtc = appointmentAtUtc;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { return (false, "The reschedule was handled concurrently. Refresh the queue.", null); }
        await notifications.SendAsync(request.CarInquiry.BuyerId, "InspectionRescheduled", "Admin confirmed inspector availability and finalized your new appointment. Review your dashboard for its details.", "CarInquiry", request.CarInquiryId, cancellationToken);
        return (true, "Inspector availability reconfirmed and the appointment updated.", oldInspectorId);
    }
}
