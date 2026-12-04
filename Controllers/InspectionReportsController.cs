using AutoVerifyMVC.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AutoVerifyMVC.Controllers;

[Authorize]
public sealed class InspectionReportsController(ApplicationDbContext db, IWebHostEnvironment environment, IAuthorizationService authorization) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Image(int id, CancellationToken cancellationToken)
    {
        var image = await db.InspectionReportImages.AsNoTracking()
            .Include(item => item.InspectionReport).ThenInclude(item => item.CarInquiry)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (image is null) return NotFound();

        var report = image.InspectionReport;
        var isOwnerInspector = report.InspectorId == User.FindFirstValue(ClaimTypes.NameIdentifier)
            && User.IsInRole("Inspector");
        var adminAuthorized = User.IsInRole("Administrator")
            && (await authorization.AuthorizeAsync(User, "AdminMfa")).Succeeded;
        if (report.Status != "Published" && !adminAuthorized && !isOwnerInspector)
            return Forbid();

        var storageRoot = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "App_Data", "InspectionReports"));
        var filePath = Path.GetFullPath(Path.Combine(storageRoot, image.Path));
        if (!filePath.StartsWith(storageRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return NotFound();
        if (!System.IO.File.Exists(filePath)) return NotFound();
        var contentType = Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
        return PhysicalFile(filePath, contentType, enableRangeProcessing: true);
    }
}
