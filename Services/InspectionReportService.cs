using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AutoVerifyMVC.Services;

public sealed class InspectionReportService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    INotificationService notifications,
    ISecurityAuditService audit) : IInspectionReportService
{
    private const int MaxPhotoBytes = 5 * 1024 * 1024;

    public async Task<(bool Succeeded, string Message)> SubmitAsync(
        InspectionReportInputModel input, string inspectorId, string uploadRoot, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var inquiry = await db.CarInquiries.Include(item => item.CarListing)
            .FirstOrDefaultAsync(item => item.Id == input.InquiryId && item.InspectorId == inspectorId && item.Status == "In Progress", cancellationToken);
        if (inquiry is null) return (false, "This inspection is not assigned to you or is no longer awaiting a report.");
        if (inquiry.CarListing.IsElectricVehicle &&
            (string.IsNullOrWhiteSpace(input.EvBatteryHealth) || string.IsNullOrWhiteSpace(input.EvChargingSystem) || string.IsNullOrWhiteSpace(input.EvMotorDrivetrain)))
            return (false, "EV reports require battery health, charging-system, and motor/drivetrain checks.");

        var photoInputs = new[] { (input.EnginePhoto, "Engine"), (input.InteriorPhoto, "Interior"), (input.BodyPhoto, "Body") };
        var photos = new List<(byte[] Content, string Extension, string Component)>();
        foreach (var (file, component) in photoInputs)
        {
            if (file is null || file.Length is <= 0 or > MaxPhotoBytes)
                return (false, $"Upload a fresh {component.ToLowerInvariant()} inspection photo no larger than 5 MB.");
            await using var stream = file.OpenReadStream();
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            if (buffer.Length > MaxPhotoBytes || !TryGetImageExtension(buffer.ToArray(), out var extension)
                || !string.Equals(file.ContentType, extension switch
                {
                    ".jpg" => "image/jpeg",
                    ".png" => "image/png",
                    ".webp" => "image/webp",
                    _ => string.Empty
                }, StringComparison.OrdinalIgnoreCase))
                return (false, $"The {component.ToLowerInvariant()} photo must be a valid JPEG, PNG, or WebP image under 5 MB.");
            photos.Add((buffer.ToArray(), extension, component));
        }

        var previous = await db.InspectionReports.Where(item => item.CarInquiryId == inquiry.Id)
            .OrderByDescending(item => item.Version).FirstOrDefaultAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var report = new InspectionReport
        {
            CarInquiryId = inquiry.Id,
            Version = (previous?.Version ?? 0) + 1,
            SupersedesReportId = previous?.Id,
            Status = "Submitted",
            InspectorId = inspectorId,
            InspectionDateUtc = now,
            SubmittedAtUtc = now,
            OverallRating = input.OverallRating,
            EngineCondition = input.EngineCondition,
            TransmissionCondition = input.TransmissionCondition,
            BrakesCondition = input.BrakesCondition,
            SuspensionCondition = input.SuspensionCondition,
            TyresCondition = input.TyresCondition,
            ExteriorCondition = input.ExteriorCondition,
            InteriorCondition = input.InteriorCondition,
            ElectricalCondition = input.ElectricalCondition,
            LightsCondition = input.LightsCondition,
            EvBatteryHealth = input.EvBatteryHealth,
            EvChargingSystem = input.EvChargingSystem,
            EvMotorDrivetrain = input.EvMotorDrivetrain,
            Observations = input.InspectionNotes?.Trim()
        };

        var directory = Path.Combine(uploadRoot, "App_Data", "InspectionReports", inquiry.Id.ToString());
        Directory.CreateDirectory(directory);
        var createdFiles = new List<string>();
        try
        {
            foreach (var photo in photos)
            {
                var fileName = $"{Guid.NewGuid():N}{photo.Extension}";
                var fullPath = Path.Combine(directory, fileName);
                await using (var output = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
                    await output.WriteAsync(photo.Content, cancellationToken);
                createdFiles.Add(fullPath);
                report.Images.Add(new InspectionReportImage
                {
                    Component = photo.Component,
                    Path = Path.Combine(inquiry.Id.ToString(), fileName)
                });
            }
            db.InspectionReports.Add(report);
            inquiry.EngineCondition = input.EngineCondition;
            inquiry.TransmissionCondition = input.TransmissionCondition;
            inquiry.BodyCondition = input.ExteriorCondition;
            inquiry.BrakesCondition = input.BrakesCondition;
            inquiry.InspectionNotes = input.InspectionNotes?.Trim();
            inquiry.Status = "ReportSubmitted";
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            foreach (var path in createdFiles)
                if (File.Exists(path)) File.Delete(path);
            return (false, "This inspection changed concurrently. Refresh before submitting the report.");
        }
        catch
        {
            foreach (var path in createdFiles)
                if (File.Exists(path)) File.Delete(path);
            throw;
        }

        await audit.RecordAsync("InspectionReportSubmitted", "Succeeded", inspectorId, "InspectionReport",
            report.Id.ToString(), cancellationToken: cancellationToken);
        await notifications.SendAsync(inquiry.BuyerId, "InspectionReportSubmitted", "Your inspection report is submitted for Admin review and is not published yet.", "InspectionReport", report.Id, cancellationToken);
        if (!string.IsNullOrEmpty(inquiry.CarListing.SellerId))
            await notifications.SendAsync(inquiry.CarListing.SellerId, "InspectionReportSubmitted", "An inspection report is submitted for Admin review.", "InspectionReport", report.Id, cancellationToken);
        var admins = await userManager.GetUsersInRoleAsync("Administrator");
        foreach (var admin in admins)
            await notifications.SendAsync(admin.Id, "InspectionReportReviewRequired", $"Inspection report #{report.Id} version {report.Version} is awaiting review.", "InspectionReport", report.Id, cancellationToken);
        return (true, "Report and fresh component photos submitted for Admin review.");
    }

    public async Task<IReadOnlyList<InspectionReport>> GetSubmittedAsync(CancellationToken cancellationToken = default) =>
        await db.InspectionReports.AsNoTracking().Where(item => item.Status == "Submitted")
            .Include(item => item.CarInquiry).ThenInclude(item => item.CarListing)
            .Include(item => item.CarInquiry).ThenInclude(item => item.Buyer)
            .Include(item => item.Images).OrderBy(item => item.SubmittedAtUtc).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<InspectionReport>> GetPublishedAsync(CancellationToken cancellationToken = default) =>
        await db.InspectionReports.AsNoTracking().Where(item => item.Status == "Published")
            .Include(item => item.CarInquiry).ThenInclude(item => item.CarListing)
            .Include(item => item.Inspector)
            .OrderByDescending(item => item.InspectionDateUtc).ThenByDescending(item => item.Version)
            .Take(50).ToListAsync(cancellationToken);

    public async Task<(bool Succeeded, string Message)> RestrictPublishedAsync(
        int reportId, string adminId, string reason, CancellationToken cancellationToken = default)
    {
        var trimmedReason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
            return (false, "Enter a reason for restricting this published report.");
        if (trimmedReason.Length > 500)
            return (false, "The restriction reason must be 500 characters or fewer.");

        var report = await db.InspectionReports.Include(item => item.CarInquiry).ThenInclude(item => item.CarListing)
            .FirstOrDefaultAsync(item => item.Id == reportId && item.Status == "Published", cancellationToken);
        if (report is null)
            return (false, "Only a currently published inspection report can be restricted.");

        var now = DateTime.UtcNow;
        report.Status = "Restricted";
        report.ReviewedAtUtc = now;
        report.ReviewedById = adminId;
        report.ReviewNotes = trimmedReason;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return (false, "This report was updated concurrently. Refresh and try again.");
        }

        await audit.RecordAsync("InspectionReportRestricted", "Succeeded", adminId, "InspectionReport",
            report.Id.ToString(), details: trimmedReason, cancellationToken: cancellationToken);

        var message = $"Published inspection report #{report.Id} (version {report.Version}) was restricted by an administrator.";
        await notifications.SendAsync(report.CarInquiry.BuyerId, "InspectionReportRestricted", message, "InspectionReport", report.Id, cancellationToken);
        if (!string.IsNullOrEmpty(report.CarInquiry.CarListing.SellerId))
            await notifications.SendAsync(report.CarInquiry.CarListing.SellerId, "InspectionReportRestricted", message, "InspectionReport", report.Id, cancellationToken);
        await notifications.SendAsync(report.InspectorId, "InspectionReportRestricted", message, "InspectionReport", report.Id, cancellationToken);
        return (true, "Published report restricted and hidden from vehicle viewers. Historical version and audit record were retained.");
    }

    public async Task<(bool Succeeded, string Message)> ReviewAsync(
        int reportId, string adminId, bool publish, string? notes, CancellationToken cancellationToken = default)
    {
        var report = await db.InspectionReports.Include(item => item.CarInquiry).ThenInclude(item => item.CarListing)
            .FirstOrDefaultAsync(item => item.Id == reportId && item.Status == "Submitted", cancellationToken);
        if (report is null) return (false, "This report is not awaiting review.");
        if (!publish && string.IsNullOrWhiteSpace(notes)) return (false, "Enter a reason when requesting report revisions.");
        var now = DateTime.UtcNow;
        report.Status = publish ? "Published" : "RevisionRequested";
        report.ReviewedAtUtc = now;
        report.ReviewedById = adminId;
        report.ReviewNotes = notes?.Trim();
        report.CarInquiry.Status = publish ? "Completed" : "In Progress";
        if (publish) report.CarInquiry.CompletedAtUtc = now;
        else report.CarInquiry.CompletedAtUtc = null;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { return (false, "This report was reviewed concurrently. Refresh the review queue."); }
        var message = publish
            ? "Your inspection report is approved and published for authenticated vehicle viewers."
            : $"Admin requested a report revision: {report.ReviewNotes}";
        await notifications.SendAsync(report.CarInquiry.BuyerId, publish ? "InspectionReportPublished" : "InspectionReportRevisionRequested", message, "InspectionReport", report.Id, cancellationToken);
        if (!string.IsNullOrEmpty(report.CarInquiry.CarListing.SellerId))
            await notifications.SendAsync(report.CarInquiry.CarListing.SellerId, publish ? "InspectionReportPublished" : "InspectionReportRevisionRequested", message, "InspectionReport", report.Id, cancellationToken);
        await notifications.SendAsync(report.InspectorId, publish ? "InspectionReportPublished" : "InspectionReportRevisionRequested", message, "InspectionReport", report.Id, cancellationToken);
        return (true, publish ? "Report published." : "Revision requested. The submitted report version remains in history.");
    }

    private static bool TryGetImageExtension(byte[] bytes, out string extension)
    {
        extension = string.Empty;
        if (bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) extension = ".png";
        else if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff) extension = ".jpg";
        else if (bytes.Length >= 12 && System.Text.Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP") extension = ".webp";
        return extension.Length > 0;
    }
}
