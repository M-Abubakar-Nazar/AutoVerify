using AutoVerifyMVC.Data.Repositories;
using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using AutoVerifyMVC.Services;

namespace AutoVerifyMVC.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private static readonly HashSet<string> AllowedImagePaths = new(StringComparer.Ordinal)
    {
        "/assets/images/Default.png",
        "/assets/images/alto.png",
        "/assets/images/civic.png",
        "/assets/images/corolla.png",
        "/assets/images/kia.png",
        "/assets/images/LandCruiser.png",
        "/assets/images/Sonata%20Linen.png"
    };

    private readonly ICarRepository _carRepository;
    private readonly IInquiryRepository _inquiryRepository;
    private readonly IDashboardRepository _dashboardRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ApplicationDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationService _notifications;
    private readonly IListingPromotionService _promotionService;
    private readonly IManagedSaleService _managedSaleService;
    private readonly IInspectionReportService _inspectionReportService;
    private readonly IWebHostEnvironment _environment;
    private readonly IVehicleMessagingService _vehicleMessaging;
    private readonly IInspectionRescheduleService _rescheduleService;
    private readonly IListingImageService _listingImageService;
    private readonly ISecurityAuditService _audit;

    public DashboardController(
        ICarRepository carRepository,
        IInquiryRepository inquiryRepository,
        IDashboardRepository dashboardRepository,
        IAdminRepository adminRepository,
        ApplicationDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        INotificationService notifications,
        IListingPromotionService promotionService,
        IManagedSaleService managedSaleService,
        IInspectionReportService inspectionReportService,
        IWebHostEnvironment environment,
        IVehicleMessagingService vehicleMessaging,
        IInspectionRescheduleService rescheduleService,
        IListingImageService listingImageService,
        ISecurityAuditService audit,
        IConfiguration configuration)
    {
        _carRepository = carRepository;
        _inquiryRepository = inquiryRepository;
        _dashboardRepository = dashboardRepository;
        _adminRepository = adminRepository;
        _dbContext = dbContext;
        _userManager = userManager;
        _notifications = notifications;
        _promotionService = promotionService;
        _managedSaleService = managedSaleService;
        _inspectionReportService = inspectionReportService;
        _environment = environment;
        _vehicleMessaging = vehicleMessaging;
        _rescheduleService = rescheduleService;
        _listingImageService = listingImageService;
        _audit = audit;
    }

    public IActionResult Index()
    {
        var preferredWorkspace = HttpContext.Session.GetString("PreferredWorkspace");
        if (preferredWorkspace == "Buyer" && User.IsInRole("Buyer")) return RedirectToAction(nameof(Buyer));
        if (preferredWorkspace == "Seller" && User.IsInRole("Seller")) return RedirectToAction(nameof(Seller));
        if (User.IsInRole("Buyer")) return RedirectToAction(nameof(Buyer));
        if (User.IsInRole("Seller")) return RedirectToAction(nameof(Seller));
        if (User.IsInRole("Inspector")) return RedirectToAction(nameof(Inspector));
        if (User.IsInRole("Administrator")) return RedirectToAction(nameof(Admin));

        return Forbid();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SetWorkspace(string workspace)
    {
        if (workspace is not ("Buyer" or "Seller") || !User.IsInRole(workspace))
            return Forbid();

        HttpContext.Session.SetString("PreferredWorkspace", workspace);
        return RedirectToAction(workspace);
    }

    [Authorize(Roles = "Buyer")]
    public async Task<IActionResult> Buyer(CancellationToken cancellationToken)
    {
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cars = (await _carRepository.GetPublicListingsAsync(null, null, 0, 100, cancellationToken)).Cars;
        var favorites = await _carRepository.GetFavoriteListingIdsAsync(buyerId, cancellationToken);
        ViewData["FavoriteListingIds"] = favorites;
        AccountDeletionRequest? latestDeletionRequest = null;
        try
        {
            latestDeletionRequest = await _dbContext.AccountDeletionRequests.AsNoTracking()
                .Where(request => request.UserId == buyerId).OrderByDescending(request => request.CreatedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch (SqlException exception) when (IsDeletionTableMissing(exception))
        {
            ViewData["DeletionMigrationRequired"] = true;
        }
        var model = new BuyerDashboardViewModel
        {
            Cars = cars,
            Inquiries = await _inquiryRepository.GetBuyerInquiriesAsync(buyerId, cancellationToken),
            FavoriteCars = await _carRepository.GetFavoriteListingsAsync(buyerId, cancellationToken),
            LatestDeletionRequest = latestDeletionRequest
        };
        return View(model);
    }

    [Authorize(Roles = "Seller")]
    public async Task<IActionResult> Seller(CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var model = await BuildSellerDashboardAsync(sellerId, cancellationToken);
        try
        {
            model.LatestDeletionRequest = await _dbContext.AccountDeletionRequests.AsNoTracking()
                .Where(request => request.UserId == sellerId).OrderByDescending(request => request.CreatedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);
        }
        catch (SqlException exception) when (IsDeletionTableMissing(exception))
        {
            ViewData["DeletionMigrationRequired"] = true;
        }
        model.ManagedSaleCases = await _managedSaleService.GetSellerCasesAsync(sellerId, cancellationToken);
        model.PendingReschedules = await _rescheduleService.GetSellerQueueAsync(sellerId, cancellationToken);
        return View(model);
    }

    [Authorize(Roles = "Inspector")]
    public async Task<IActionResult> Inspector(CancellationToken cancellationToken)
    {
        var inspectorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var model = await _inquiryRepository.GetInspectorDashboardAsync(inspectorId, cancellationToken);
        return View(model);
    }

    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> Admin(string? userSearch, CancellationToken cancellationToken)
    {
        var model = await _adminRepository.GetDashboardAsync(userSearch, cancellationToken);
        var inspectors = await _userManager.GetUsersInRoleAsync("Inspector");
        model.InspectorOptions = inspectors.Select(user => new AdminInspectorOptionViewModel
        {
            Id = user.Id,
            Name = string.IsNullOrWhiteSpace(user.FullName) ? user.Email ?? "Inspector" : user.FullName
        }).ToList();
        model.ManagedSaleCases = await _managedSaleService.GetAdminCasesAsync(cancellationToken);
        model.SubmittedReports = await _inspectionReportService.GetSubmittedAsync(cancellationToken);
        model.PublishedReports = await _inspectionReportService.GetPublishedAsync(cancellationToken);
        model.PendingRefunds = await _adminRepository.GetPendingInspectionRefundsAsync(cancellationToken);
        model.PendingReschedules = await _rescheduleService.GetAdminQueueAsync(cancellationToken);
        try
        {
            model.PendingAccountDeletions = await _dbContext.AccountDeletionRequests.AsNoTracking()
                .Include(request => request.User).Where(request => request.Status == "Pending")
                .OrderBy(request => request.CreatedAtUtc).ToListAsync(cancellationToken);
        }
        catch (SqlException exception) when (IsDeletionTableMissing(exception))
        {
            ViewData["DeletionMigrationRequired"] = true;
        }
        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> AdminAccountCounts(CancellationToken cancellationToken) =>
        Json(await _adminRepository.GetAccountCountsAsync(cancellationToken));

    [HttpGet]
    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> AuditLog(string? eventType, string? outcome, CancellationToken cancellationToken)
    {
        var query = _dbContext.SecurityAuditEvents.AsNoTracking().AsQueryable();
        var normalizedEvent = eventType?.Trim();
        var normalizedOutcome = outcome?.Trim();
        if (!string.IsNullOrEmpty(normalizedEvent))
            query = query.Where(item => item.EventType.Contains(normalizedEvent));
        if (!string.IsNullOrEmpty(normalizedOutcome))
            query = query.Where(item => item.Outcome == normalizedOutcome);

        var events = await query
            .OrderByDescending(item => item.CreatedAtUtc)
            .ThenByDescending(item => item.Id)
            .Take(200)
            .ToListAsync(cancellationToken);

        ViewData["EventType"] = normalizedEvent ?? string.Empty;
        ViewData["Outcome"] = normalizedOutcome ?? string.Empty;
        return View(events);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer, Seller")]
    public async Task<IActionResult> RequestAccountDeletion(AccountDeletionRequestViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(model.Reason) || model.Reason.Trim().Length < 10)
        {
            TempData["AccountDeletionError"] = "Please enter a reason of at least 10 characters.";
            return RedirectToAction(User.IsInRole("Seller") ? nameof(Seller) : nameof(Buyer));
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        bool existing;
        try
        {
            existing = await _dbContext.AccountDeletionRequests.AnyAsync(request => request.UserId == userId
                && request.Status == "Pending", cancellationToken);
        }
        catch (SqlException exception) when (IsDeletionTableMissing(exception))
        {
            TempData["AccountDeletionError"] = "Account deletion requests are unavailable until the database migration is applied.";
            return RedirectToAction(User.IsInRole("Seller") ? nameof(Seller) : nameof(Buyer));
        }
        if (existing)
        {
            TempData["AccountDeletionError"] = "You already have a deletion request waiting for administrator review.";
            return RedirectToAction(User.IsInRole("Seller") ? nameof(Seller) : nameof(Buyer));
        }

        var deletionRequest = new AccountDeletionRequest
        {
            UserId = userId,
            Reason = model.Reason.Trim(),
            Status = "Pending",
            CreatedAtUtc = DateTime.UtcNow
        };
        _dbContext.AccountDeletionRequests.Add(deletionRequest);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (SqlException exception) when (IsDeletionTableMissing(exception))
        {
            TempData["AccountDeletionError"] = "Account deletion requests are unavailable until the database migration is applied.";
            return RedirectToAction(User.IsInRole("Seller") ? nameof(Seller) : nameof(Buyer));
        }
        await NotifyAdministratorsAsync("AccountDeletionRequested", "A user requested account closure.",
            "AccountDeletionRequest", deletionRequest.Id, cancellationToken);
        TempData["AccountDeletionMessage"] = "Your request was sent to an administrator for review. Your account remains active until approved.";
        return RedirectToAction(User.IsInRole("Seller") ? nameof(Seller) : nameof(Buyer));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> DecideAccountDeletion(int requestId, bool approve, string? adminNote, CancellationToken cancellationToken)
    {
        adminNote = adminNote?.Trim();
        if (adminNote?.Length > 1000)
        {
            TempData["AdminError"] = "The administrator note must be 1000 characters or fewer.";
            return RedirectToAction(nameof(Admin));
        }
        AccountDeletionRequest? request;
        try
        {
            request = await _dbContext.AccountDeletionRequests.Include(item => item.User)
                .FirstOrDefaultAsync(item => item.Id == requestId && item.Status == "Pending", cancellationToken);
        }
        catch (SqlException exception) when (IsDeletionTableMissing(exception))
        {
            TempData["AdminError"] = "Apply the database migration before reviewing account deletion requests.";
            return RedirectToAction(nameof(Admin));
        }
        if (request is null)
        {
            TempData["AdminError"] = "That account deletion request is no longer pending.";
            return RedirectToAction(nameof(Admin));
        }

        if (!approve)
        {
            request.Status = "Rejected";
            request.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? null : adminNote.Trim();
            request.ProcessedById = User.FindFirstValue(ClaimTypes.NameIdentifier);
            request.ProcessedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
            TempData["AdminMessage"] = "Account deletion request rejected.";
            return RedirectToAction(nameof(Admin));
        }

        var target = request.User;
        if (target.Id == User.FindFirstValue(ClaimTypes.NameIdentifier)
            || await _userManager.IsInRoleAsync(target, "Administrator"))
        {
            TempData["AdminError"] = "Administrator accounts cannot be closed through a user deletion request.";
            return RedirectToAction(nameof(Admin));
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var claims = await _userManager.GetClaimsAsync(target);
        if (claims.Count > 0)
        {
            var claimRemoval = await _userManager.RemoveClaimsAsync(target, claims);
            if (!claimRemoval.Succeeded) return IdentityFailure(claimRemoval);
        }
        var roles = await _userManager.GetRolesAsync(target);
        if (roles.Count > 0)
        {
            var roleRemoval = await _userManager.RemoveFromRolesAsync(target, roles);
            if (!roleRemoval.Succeeded) return IdentityFailure(roleRemoval);
        }
        foreach (var login in await _userManager.GetLoginsAsync(target))
        {
            var loginRemoval = await _userManager.RemoveLoginAsync(target, login.LoginProvider, login.ProviderKey);
            if (!loginRemoval.Succeeded) return IdentityFailure(loginRemoval);
        }
        if (target.PasswordHash is not null)
        {
            var passwordRemoval = await _userManager.RemovePasswordAsync(target);
            if (!passwordRemoval.Succeeded) return IdentityFailure(passwordRemoval);
        }
        target.FullName = "Closed account";
        target.Email = $"closed-{target.Id}@deleted.invalid";
        target.UserName = target.Email;
        target.PhoneNumber = null;
        target.EmailConfirmed = false;
        target.LockoutEnabled = true;
        target.LockoutEnd = DateTimeOffset.MaxValue;
        var disableTwoFactor = await _userManager.SetTwoFactorEnabledAsync(target, false);
        if (!disableTwoFactor.Succeeded) return IdentityFailure(disableTwoFactor);
        var resetAuthenticatorKey = await _userManager.ResetAuthenticatorKeyAsync(target);
        if (!resetAuthenticatorKey.Succeeded) return IdentityFailure(resetAuthenticatorKey);
        target.AccessFailedCount = 0;
        var update = await _userManager.UpdateAsync(target);
        if (!update.Succeeded) return IdentityFailure(update);
        var stamp = await _userManager.UpdateSecurityStampAsync(target);
        if (!stamp.Succeeded) return IdentityFailure(stamp);

        request.Status = "Approved";
        request.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? null : adminNote.Trim();
        request.ProcessedById = User.FindFirstValue(ClaimTypes.NameIdentifier);
        request.ProcessedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _audit.RecordAsync("AccountClosureApproved", "Succeeded", request.ProcessedById,
            "AccountDeletionRequest", request.Id.ToString(), cancellationToken: cancellationToken);
        TempData["AdminMessage"] = "Account access was closed and personal profile data was anonymized. Transaction and audit history was retained.";
        return RedirectToAction(nameof(Admin));
    }

    private IActionResult IdentityFailure(IdentityResult result)
    {
        TempData["AdminError"] = string.Join(" ", result.Errors.Select(error => error.Description));
        return RedirectToAction(nameof(Admin));
    }

    private static bool IsDeletionTableMissing(SqlException exception) =>
        exception.Number == 208 && exception.Message.Contains("AccountDeletionRequests", StringComparison.OrdinalIgnoreCase);

    [HttpGet]
    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> AdminUsers(string? userSearch, CancellationToken cancellationToken)
    {
        ViewData["UserSearch"] = userSearch?.Trim() ?? string.Empty;
        return PartialView("_AdminUsersTable",
            await _adminRepository.GetUsersAsync(userSearch, cancellationToken));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> SetUserSuspension(
        string userId, bool suspend, string? userSearch, CancellationToken cancellationToken)
    {
        var target = await _userManager.FindByIdAsync(userId);
        if (target is null)
        {
            if (IsAjaxRequest()) return NotFound(new { success = false, message = "Account not found." });
            TempData["AdminError"] = "Account not found.";
            return RedirectToAction(nameof(Admin), new { userSearch });
        }

        if (target.Id == User.FindFirstValue(ClaimTypes.NameIdentifier))
        {
            if (IsAjaxRequest()) return BadRequest(new { success = false, message = "You cannot suspend your own administrator account." });
            TempData["AdminError"] = "You cannot suspend your own administrator account.";
            return RedirectToAction(nameof(Admin), new { userSearch });
        }

        if (suspend && await _userManager.IsInRoleAsync(target, "Administrator"))
        {
            var administrators = await _userManager.GetUsersInRoleAsync("Administrator");
            var otherActiveAdmins = 0;
            foreach (var administrator in administrators.Where(admin => admin.Id != target.Id))
            {
                if (!await _userManager.IsLockedOutAsync(administrator))
                    otherActiveAdmins++;
            }

            if (otherActiveAdmins == 0)
            {
                if (IsAjaxRequest()) return BadRequest(new { success = false, message = "The last active administrator cannot be suspended." });
                TempData["AdminError"] = "The last active administrator cannot be suspended.";
                return RedirectToAction(nameof(Admin), new { userSearch });
            }
        }

        IdentityResult result;
        if (suspend)
        {
            result = await _userManager.SetLockoutEnabledAsync(target, true);
            if (result.Succeeded)
                result = await _userManager.SetLockoutEndDateAsync(target, DateTimeOffset.MaxValue);
        }
        else
        {
            result = await _userManager.SetLockoutEndDateAsync(target, null);
        }

        if (result.Succeeded)
            result = await _userManager.UpdateSecurityStampAsync(target);

        if (result.Succeeded)
            await _audit.RecordAsync(suspend ? "UserSuspended" : "UserRestored", "Succeeded",
                User.FindFirstValue(ClaimTypes.NameIdentifier), "ApplicationUser", target.Id, cancellationToken: cancellationToken);

        var message = result.Succeeded
            ? suspend ? $"Account {target.Email} suspended." : $"Account {target.Email} restored."
            : string.Join(" ", result.Errors.Select(error => error.Description));
        if (IsAjaxRequest())
            return result.Succeeded ? Ok(new { success = true, suspended = suspend, message }) : BadRequest(new { success = false, message });
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = message;
        return RedirectToAction(nameof(Admin), new { userSearch });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> SetListingRemoval(
        int listingId, bool removed, CancellationToken cancellationToken)
    {
        var updated = await _adminRepository.SetListingRemovedAsync(listingId, removed, cancellationToken);
        if (updated)
            await _audit.RecordAsync(removed ? "ListingRemoved" : "ListingRestored", "Succeeded",
                User.FindFirstValue(ClaimTypes.NameIdentifier), "CarListing", listingId.ToString(), cancellationToken: cancellationToken);
        if (IsAjaxRequest())
            return updated
                ? Ok(new { success = true, removed, status = removed ? "Removed" : "Unavailable", message = removed ? "Listing removed from public browsing." : "Listing restored as unavailable." })
                : NotFound(new { success = false, message = "The listing could not be updated." });
        TempData[updated ? "AdminMessage" : "AdminError"] = updated
            ? removed ? "Vehicle listing removed from public browsing." : "Listing restored as unavailable."
            : "The listing could not be updated.";
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> SetListingHighEndCategory(
        int listingId, bool isHighEnd, CancellationToken cancellationToken)
    {
        var updated = await _adminRepository.SetListingHighEndCategoryAsync(listingId, isHighEnd, cancellationToken);
        if (updated)
            await _audit.RecordAsync("ListingCategoryChanged", "Succeeded", User.FindFirstValue(ClaimTypes.NameIdentifier),
                "CarListing", listingId.ToString(), cancellationToken: cancellationToken);
        TempData[updated ? "AdminMessage" : "AdminError"] = updated
            ? "Vehicle inspection category updated."
            : "Vehicle was not found or its category did not change.";
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> SetInquiryCancellation(
        int inquiryId, bool cancelled, string? reason, CancellationToken cancellationToken)
    {
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var updated = await _adminRepository.SetInquiryCancelledAsync(inquiryId, cancelled, actorId, reason, cancellationToken);
        if (updated)
            await _audit.RecordAsync(cancelled ? "InspectionCancelledByAdmin" : "InspectionReopenedByAdmin", "Succeeded",
                actorId, "CarInquiry", inquiryId.ToString(), cancellationToken: cancellationToken);
        if (updated && cancelled)
        {
            var recipients = await _inquiryRepository.GetNotificationRecipientsAsync(inquiryId, cancellationToken);
            if (recipients is not null)
            {
                var text = "Admin cancelled the inspection request. Any successful payment was refunded in the ledger.";
                await _notifications.SendAsync(recipients.BuyerId, "InspectionCancelledAndRefunded", text, "CarInquiry", inquiryId, cancellationToken);
                if (!string.IsNullOrEmpty(recipients.SellerId))
                    await _notifications.SendAsync(recipients.SellerId, "InspectionCancelled", "Admin cancelled the inspection request.", "CarInquiry", inquiryId, cancellationToken);
            }
        }
        if (IsAjaxRequest())
        {
            var currentStatus = cancelled
                ? "Cancelled"
                : await _dbContext.CarInquiries.AsNoTracking()
                    .Where(item => item.Id == inquiryId)
                    .Select(item => item.Status)
                    .FirstOrDefaultAsync(cancellationToken) ?? "Cancelled";
            return updated
                ? Ok(new { success = true, cancelled, status = currentStatus, inspectorName = "Unassigned", message = cancelled ? "Inspection request cancelled." : $"Inspection request reopened ({currentStatus})." })
                : Conflict(new { success = false, message = "This request could not be updated. Provide a reason; in-progress/completed requests, expired requests, and refunded requests cannot be cancelled or reopened." });
        }
        TempData[updated ? "AdminMessage" : "AdminError"] = updated
            ? cancelled ? "Inspection request cancelled." : "Inspection request reopened to its valid workflow stage."
            : "This request could not be updated. Provide a reason; in-progress/completed requests, expired requests, and refunded requests cannot be cancelled or reopened.";
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> ApproveInspectionRefund(int refundId, CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var refund = (await _adminRepository.GetPendingInspectionRefundsAsync(cancellationToken))
            .FirstOrDefault(item => item.Id == refundId);
        var updated = await _adminRepository.ApproveInspectionRefundAsync(refundId, adminId, cancellationToken);
        if (updated)
            await _audit.RecordAsync("InspectionRefundApproved", "Succeeded", adminId, "InspectionRefund",
                refundId.ToString(), cancellationToken: cancellationToken);
        if (updated && refund is not null)
        {
            var recipients = await _inquiryRepository.GetNotificationRecipientsAsync(refund.CarInquiryId, cancellationToken);
            await _notifications.SendAsync(recipients!.BuyerId, "InspectionRefundApproved", $"Your refund of PKR {refund.Amount:N0} has been recorded.", "InspectionRefund", refund.Id, cancellationToken);
            if (!string.IsNullOrEmpty(recipients.SellerId))
                await _notifications.SendAsync(recipients.SellerId, "InspectionRefundApproved", "Admin approved the inspection refund.", "InspectionRefund", refund.Id, cancellationToken);
        }
        TempData[updated ? "AdminMessage" : "AdminError"] = updated
            ? "Refund approval recorded in the payment ledger."
            : "This refund is no longer pending or does not match a pending payment.";
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> CreateInspector(
        CreateInspectorAccountViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            if (IsAjaxRequest()) return BadRequest(new { success = false, message = "Enter a valid name, email, and temporary password (at least 12 characters with upper, lower, number and symbol)." });
            TempData["AdminError"] = "Enter a valid name, email, and temporary password (at least 12 characters with upper, lower, number and symbol).";
            return RedirectToAction(nameof(Admin));
        }

        if (await _userManager.FindByEmailAsync(model.Email) is not null)
        {
            if (IsAjaxRequest()) return Conflict(new { success = false, message = "An account already uses that email address." });
            TempData["AdminError"] = "An account already uses that email address.";
            return RedirectToAction(nameof(Admin));
        }

        var inspector = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            EmailConfirmed = true
        };
        var created = await _userManager.CreateAsync(inspector, model.TemporaryPassword);
        if (!created.Succeeded)
        {
            var message = string.Join(" ", created.Errors.Select(error => error.Description));
            if (IsAjaxRequest()) return BadRequest(new { success = false, message });
            TempData["AdminError"] = message;
            return RedirectToAction(nameof(Admin));
        }

        var claimResult = await _userManager.AddClaimAsync(inspector, new Claim("FullName", inspector.FullName));
        var roleResult = claimResult.Succeeded
            ? await _userManager.AddToRoleAsync(inspector, "Inspector")
            : IdentityResult.Failed(claimResult.Errors.ToArray());
        if (!claimResult.Succeeded || !roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(inspector);
            var message = string.Join(" ", claimResult.Errors.Concat(roleResult.Errors).Select(error => error.Description));
            if (IsAjaxRequest()) return BadRequest(new { success = false, message });
            TempData["AdminError"] = message;
            return RedirectToAction(nameof(Admin));
        }

        var successMessage = $"Inspector account created for {inspector.Email}. Share the temporary password with the inspector through a secure channel.";
        await _audit.RecordAsync("InspectorAccountCreated", "Succeeded", User.FindFirstValue(ClaimTypes.NameIdentifier),
            "ApplicationUser", inspector.Id, cancellationToken: cancellationToken);
        if (IsAjaxRequest()) return Ok(new { success = true, message = successMessage });
        TempData["AdminMessage"] = successMessage;
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Inspector")]
    public async Task<IActionResult> ClaimInspection(int inquiryId, CancellationToken cancellationToken)
    {
        var inspectorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var claimed = await _inquiryRepository.ClaimInspectionAsync(inquiryId, inspectorId, cancellationToken);
        if (claimed) await _audit.RecordAsync("InspectionClaimed", "Succeeded", inspectorId, "CarInquiry", inquiryId.ToString(), cancellationToken: cancellationToken);
        if (IsAjaxRequest())
            return claimed ? Ok(new { success = true, message = "Inspection assigned to you." })
                : Conflict(new { success = false, message = "This request has already been claimed or is no longer pending." });
        TempData[claimed ? "InspectorMessage" : "InspectorError"] = claimed
            ? "Inspection assigned to you. Submit the report when it is complete."
            : "This request has already been claimed or is no longer pending.";
        return RedirectToAction(nameof(Inspector));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Inspector")]
    public async Task<IActionResult> StartInspection(int inquiryId, CancellationToken cancellationToken)
    {
        var inspectorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var started = await _inquiryRepository.StartInspectionAsync(inquiryId, inspectorId, cancellationToken);
        if (started) await _audit.RecordAsync("InspectionStarted", "Succeeded", inspectorId, "CarInquiry", inquiryId.ToString(), cancellationToken: cancellationToken);
        TempData[started ? "InspectorMessage" : "InspectorError"] = started
            ? "Inspection started. Submit the checklist when complete."
            : "This scheduled, paid inspection is not assigned to your account.";
        return RedirectToAction(nameof(Inspector));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller")]
    public async Task<IActionResult> ReviewBuyerInspection(
        int inquiryId, bool approve, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var updated = await _inquiryRepository.DecideSellerRequestAsync(
            inquiryId, sellerId, approve, cancellationToken);
        if (!updated)
        {
            TempData["SellerError"] = "This request has expired or is not for one of your vehicles.";
            return RedirectToAction(nameof(Seller));
        }
        await _audit.RecordAsync(approve ? "SellerApprovedInspectionAccess" : "SellerRejectedInspectionAccess", "Succeeded",
            sellerId, "CarInquiry", inquiryId.ToString(), cancellationToken: cancellationToken);

        var recipients = await _inquiryRepository.GetNotificationRecipientsAsync(inquiryId, cancellationToken);
        if (recipients is not null)
            await _notifications.SendAsync(recipients.BuyerId,
                approve ? "InspectionRequestApproved" : "InspectionRequestRejected",
                approve ? "The seller approved your inspection request. Admin will assign an inspector." : "The seller declined your inspection request.",
                "CarInquiry", inquiryId, cancellationToken);
        TempData["SellerMessage"] = approve ? "Request approved. Admin can now assign an inspector." : "Request rejected.";
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> AssignInspection(
        int inquiryId, string inspectorId, DateTime appointmentAt, CancellationToken cancellationToken)
    {
        var inspector = await _userManager.FindByIdAsync(inspectorId);
        if (inspector is null || !await _userManager.IsInRoleAsync(inspector, "Inspector"))
        {
            TempData["AdminError"] = "Choose an approved inspector account.";
            return RedirectToAction(nameof(Admin));
        }

        var appointmentUtc = PakistanTime.ToUtc(appointmentAt);
        var assigned = await _inquiryRepository.AssignInspectorAsync(
            inquiryId, inspectorId, appointmentUtc, cancellationToken);
        if (!assigned)
        {
            TempData["AdminError"] = "The inspection could not be assigned or scheduled.";
            return RedirectToAction(nameof(Admin));
        }
        await _audit.RecordAsync("InspectorAssigned", "Succeeded", User.FindFirstValue(ClaimTypes.NameIdentifier),
            "CarInquiry", inquiryId.ToString(), cancellationToken: cancellationToken);

        var recipients = await _inquiryRepository.GetNotificationRecipientsAsync(inquiryId, cancellationToken);
        if (recipients is not null)
        {
            await _notifications.SendAsync(recipients.BuyerId, "InspectorAssigned",
                "An approved inspector has been assigned. " + (recipients.PaidAtUtc is null
                    ? "Complete payment verification to unlock the appointment details."
                    : "Review your dashboard for the updated appointment details."),
                "CarInquiry", inquiryId, cancellationToken);
            if (!string.IsNullOrEmpty(recipients.SellerId))
                await _notifications.SendAsync(recipients.SellerId, "InspectorAssigned",
                    "An inspector has been assigned to the vehicle inspection.", "CarInquiry", inquiryId, cancellationToken);
        }
        await _notifications.SendAsync(inspectorId, "InspectionAssigned",
            $"You have been assigned an inspection request #{inquiryId}.", "CarInquiry", inquiryId, cancellationToken);
        TempData["AdminMessage"] = "Inspector assigned. Buyer payment is required before appointment details unlock.";
        return RedirectToAction(nameof(Admin));
    }

    [HttpGet]
    [Authorize(Roles = "Buyer")]
    public IActionResult PayInspection(int inquiryId) =>
        RedirectToAction("SubmitInspection", "Payments", new { inquiryId });

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Buyer")]
    public async Task<IActionResult> CancelInspection(
        int inquiryId, string reason, CancellationToken cancellationToken)
    {
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cancelled = await _inquiryRepository.CancelBuyerInspectionAsync(
            inquiryId, buyerId, reason, cancellationToken);
        TempData[cancelled ? "BuyerMessage" : "BuyerError"] = cancelled
            ? "Request cancelled. Any successful payment is awaiting Admin refund approval."
            : "The request cannot be cancelled now. Inspection may already be in progress.";
        if (cancelled)
        {
            await _audit.RecordAsync("InspectionCancellation", "Succeeded", buyerId, "CarInquiry", inquiryId.ToString(), cancellationToken: cancellationToken);
            var recipients = await _inquiryRepository.GetNotificationRecipientsAsync(inquiryId, cancellationToken);
            await _notifications.SendAsync(buyerId, "InspectionRefundPending", "Your cancellation was recorded. Any successful payment is awaiting Admin approval of its full refund.", "CarInquiry", inquiryId, cancellationToken);
            if (!string.IsNullOrEmpty(recipients?.SellerId))
                await _notifications.SendAsync(recipients.SellerId, "InspectionCancelled",
                    "The buyer cancelled an inspection request. Any successful payment is awaiting Admin approval of its full refund.",
                    "CarInquiry", inquiryId, cancellationToken);
            await NotifyAdministratorsAsync("InspectionRefundPending", $"Inspection request #{inquiryId} was cancelled; review any pending full refund.", "CarInquiry", inquiryId, cancellationToken);
        }
        return RedirectToAction(nameof(Buyer));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Inspector")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> SubmitInspectionReport(
        InspectionReportInputModel report, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            if (IsAjaxRequest()) return BadRequest(new { success = false, message = "Select a condition for each checklist item before submitting the report." });
            TempData["InspectorError"] = "Select a condition for each checklist item before submitting the report.";
            return RedirectToAction(nameof(Inspector));
        }

        var inspectorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _inspectionReportService.SubmitAsync(report, inspectorId, _environment.ContentRootPath, cancellationToken);
        if (IsAjaxRequest())
            return result.Succeeded ? Ok(new { success = true, message = result.Message })
                : Conflict(new { success = false, message = result.Message });
        TempData[result.Succeeded ? "InspectorMessage" : "InspectorError"] = result.Message;
        return RedirectToAction(nameof(Inspector));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> ReviewInspectionReport(int reportId, bool publish, string? notes, CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _inspectionReportService.ReviewAsync(reportId, adminId, publish, notes, cancellationToken);
        if (result.Succeeded)
            await _audit.RecordAsync(publish ? "InspectionReportPublished" : "InspectionReportRevisionRequested", "Succeeded",
                adminId, "InspectionReport", reportId.ToString(), cancellationToken: cancellationToken);
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> SendPromotionReminder(int promotionId, CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _promotionService.SendExpiryReminderAsync(promotionId, adminId, cancellationToken);
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> RestrictInspectionReport(int reportId, string reason, CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _inspectionReportService.RestrictPublishedAsync(reportId, adminId, reason, cancellationToken);
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Admin));
    }

    [HttpGet]
    [Authorize(Roles = "Buyer"), EnableRateLimiting("browse")]
    public async Task<IActionResult> SearchCars(
        string? searchTerm, string? priceRange, CarSearchFilters filters, CancellationToken cancellationToken)
    {
        var cars = await _carRepository.GetPublicListingsAsync(searchTerm, priceRange, 0, 100, cancellationToken, filters);
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var favorites = await _carRepository.GetFavoriteListingIdsAsync(buyerId, cancellationToken);
        ViewData["FavoriteListingIds"] = favorites;
        return PartialView("_BuyerCarCards", cars.Cars);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer")]
    public async Task<IActionResult> ToggleFavorite(int listingId, CancellationToken cancellationToken)
    {
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var listing = await _carRepository.FindByIdAsync(listingId, cancellationToken);
        if (listing is null || listing.Status != "Available")
            return NotFound(new { success = false, message = "Vehicle is unavailable or could not be saved." });
        var nowFavorite = await _carRepository.ToggleFavoriteAsync(listingId, buyerId, cancellationToken);
        return Ok(new { success = true, isFavorite = nowFavorite, message = nowFavorite ? "Vehicle saved to favorites." : "Vehicle removed from favorites." });
    }

    [Authorize(Roles = "Buyer, Seller")]
    public async Task<IActionResult> Messages(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return View(new VehicleConversationsViewModel
        {
            Conversations = await _vehicleMessaging.GetConversationsAsync(userId, cancellationToken)
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer")]
    public async Task<IActionResult> MessageSeller(SendVehicleMessageInputModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["MessageError"] = "Enter a message of up to 2,000 characters.";
            return RedirectToAction("VehicleDetails", "Home", new { id = model.ListingId });
        }
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _vehicleMessaging.SendToSellerAsync(model.ListingId, buyerId, model.Body, cancellationToken);
        TempData[result.Succeeded ? "MessageSuccess" : "MessageError"] = result.Message;
        return result.Succeeded ? RedirectToAction(nameof(Messages)) : RedirectToAction("VehicleDetails", "Home", new { id = model.ListingId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer, Seller")]
    public async Task<IActionResult> ReplyToVehicleConversation(int conversationId, string body, CancellationToken cancellationToken)
    {
        var senderId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _vehicleMessaging.ReplyAsync(conversationId, senderId, body, cancellationToken);
        TempData[result.Succeeded ? "MessageSuccess" : "MessageError"] = result.Message;
        return RedirectToAction(nameof(Messages));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer")]
    public async Task<IActionResult> ProposeInspectionReschedule(int inquiryId, DateTime proposedAt, string reason, CancellationToken cancellationToken)
    {
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _rescheduleService.ProposeAsync(inquiryId, buyerId, PakistanTime.ToUtc(proposedAt), reason, cancellationToken);
        TempData[result.Succeeded ? "BuyerMessage" : "BuyerError"] = result.Message;
        return RedirectToAction(nameof(Buyer));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller")]
    public async Task<IActionResult> RespondToInspectionReschedule(int rescheduleId, bool accept, string? note, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _rescheduleService.SellerRespondAsync(rescheduleId, sellerId, accept, note, cancellationToken);
        TempData[result.Succeeded ? "SellerMessage" : "SellerError"] = result.Message;
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> ConfirmInspectionReschedule(int rescheduleId, string inspectorId, DateTime appointmentAt, CancellationToken cancellationToken)
    {
        var inspector = await _userManager.FindByIdAsync(inspectorId);
        if (inspector is null || !await _userManager.IsInRoleAsync(inspector, "Inspector"))
        {
            TempData["AdminError"] = "Choose an approved inspector to reconfirm availability.";
            return RedirectToAction(nameof(Admin));
        }
        var waitingRequest = (await _rescheduleService.GetAdminQueueAsync(cancellationToken)).FirstOrDefault(item => item.Id == rescheduleId);
        if (waitingRequest is null)
        {
            TempData["AdminError"] = "This reschedule request is no longer awaiting Admin confirmation.";
            return RedirectToAction(nameof(Admin));
        }
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _rescheduleService.AdminConfirmAsync(rescheduleId, inspectorId, PakistanTime.ToUtc(appointmentAt), adminId, cancellationToken);
        if (result.Succeeded)
            await _audit.RecordAsync("InspectionRescheduleConfirmed", "Succeeded", adminId, "InspectionReschedule",
                rescheduleId.ToString(), cancellationToken: cancellationToken);
        if (result.Succeeded)
        {
            var recipients = await _inquiryRepository.GetNotificationRecipientsAsync(waitingRequest.CarInquiryId, cancellationToken);
            if (result.PreviousInspectorId is not null && result.PreviousInspectorId != inspectorId)
                await _notifications.SendAsync(result.PreviousInspectorId, "InspectionReassigned", $"Inspection request #{waitingRequest.CarInquiryId} was reassigned after a reschedule.", "InspectionReschedule", rescheduleId, cancellationToken);
            await _notifications.SendAsync(inspectorId, "InspectionRescheduledAssignment", $"Inspection request #{waitingRequest.CarInquiryId} was rescheduled and assigned to you.", "InspectionReschedule", rescheduleId, cancellationToken);
            if (!string.IsNullOrEmpty(recipients?.SellerId))
                await _notifications.SendAsync(recipients.SellerId, "InspectionRescheduled", "Admin finalized the rescheduled appointment after reconfirming inspector availability.", "InspectionReschedule", rescheduleId, cancellationToken);
        }
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Admin));
    }

    [HttpGet]
    [Authorize(Roles = "Buyer"), EnableRateLimiting("browse")]
    public async Task<IActionResult> BuyerInquiries(CancellationToken cancellationToken)
    {
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var inquiries = await _inquiryRepository.GetBuyerInquiriesAsync(buyerId, cancellationToken);
        return PartialView("_BuyerInquiries", inquiries);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Buyer")]
    public async Task<IActionResult> RequestInspection(
        InquiryRequestViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { success = false, message = "Please check the request details." });
        if (model.PreferredDate1At is null && model.PreferredDate2At is null)
            return BadRequest(new { success = false, message = "Choose at least one preferred inspection date." });
        if ((model.PreferredDate1At is DateTime firstDate && firstDate <= PakistanTime.NowLocal)
            || (model.PreferredDate2At is DateTime secondDate && secondDate <= PakistanTime.NowLocal))
            return BadRequest(new { success = false, message = "Preferred inspection dates must be in the future." });

        var car = await _carRepository.FindByIdAsync(model.CarListingId, cancellationToken);
        if (car is null || car.Status != "Available" || string.IsNullOrWhiteSpace(car.SellerId))
            return Conflict(new { success = false, message = "This vehicle is no longer available for inspection requests." });

        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (await _inquiryRepository.HasActiveBuyerRequestAsync(car.Id, buyerId, cancellationToken))
            return Conflict(new { success = false, message = "You already have an active inspection request for this vehicle." });
        InspectionFeeQuote quote;
        try { quote = InspectionFeeCalculator.Calculate(car); }
        catch (ArgumentException) { return Conflict(new { success = false, message = "The seller must enter the vehicle's engine capacity before an inspection can be requested." }); }

        var inquiryId = await _inquiryRepository.CreateBuyerInspectionRequestAsync(new CarInquiry
        {
            CarListingId = car.Id,
            BuyerId = buyerId,
            Message = model.Message?.Trim() ?? string.Empty,
            Status = "AwaitingSellerDecision",
            RequestType = "Buyer",
            InspectionFee = quote.Fee,
            FeeCategory = quote.Category,
            SellerDecisionDueAtUtc = DateTime.UtcNow.AddDays(3),
            PreferredDate1AtUtc = ToUtc(model.PreferredDate1At),
            PreferredDate2AtUtc = ToUtc(model.PreferredDate2At),
            CreatedAtUtc = DateTime.UtcNow
        }, cancellationToken);

        if (inquiryId == 0)
            return Conflict(new { success = false, message = "You already have an active inspection request for this vehicle." });

        await _audit.RecordAsync("BuyerInspectionRequested", "Succeeded", buyerId, "CarInquiry", inquiryId.ToString(), cancellationToken: cancellationToken);

        await _notifications.SendAsync(car.SellerId, "InspectionRequestReceived",
            "A buyer sent an inspection request for your vehicle.", "CarInquiry", inquiryId, cancellationToken);

        return Ok(new
        {
            success = true,
            message = "Inspection request sent.",
            nextSteps = "Next steps: 1. Wait for the seller to approve your request (up to 3 days). 2. Once approved and an inspector is assigned, submit your inspection fee receipt from your Buyer Dashboard."
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller")]
    public async Task<IActionResult> RequestSellerInspection(int listingId, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var car = await _carRepository.FindByIdAsync(listingId, cancellationToken);
        if (car is null || car.SellerId != sellerId || car.Status != "Available")
        {
            TempData["SellerError"] = "Seller inspection is available only for your active published listing.";
            return RedirectToAction(nameof(Seller));
        }

        InspectionFeeQuote quote;
        try { quote = InspectionFeeCalculator.Calculate(car); }
        catch (ArgumentException)
        {
            TempData["SellerError"] = "Enter the vehicle's engine capacity in CC before requesting an inspection.";
            return RedirectToAction(nameof(Seller));
        }

        var inquiryId = await _inquiryRepository.CreateSellerInspectionRequestAsync(new CarInquiry
        {
            CarListingId = car.Id,
            BuyerId = sellerId,
            Message = "Seller requested an independent inspection.",
            Status = "AwaitingSellerPayment",
            RequestType = "Seller",
            InspectionFee = quote.Fee,
            CompanyConcession = quote.CompanyConcession,
            FeeCategory = quote.Category,
            CreatedAtUtc = DateTime.UtcNow
        }, cancellationToken);

        if (inquiryId == 0)
        {
            TempData["SellerError"] = "You already have an active inspection request for this vehicle.";
            return RedirectToAction(nameof(Seller));
        }

        await _audit.RecordAsync("SellerInspectionRequested", "Succeeded", sellerId, "CarInquiry", inquiryId.ToString(), cancellationToken: cancellationToken);

        var admins = await _userManager.GetUsersInRoleAsync("Administrator");
        foreach (var admin in admins)
            await _notifications.SendAsync(admin.Id, "SellerInspectionRequested",
                $"A listed seller requested an inspection awaiting payment verification ({AutoVerifyMVC.Services.InspectionFeeCalculator.SellerPaymentRate:P0} seller payable; {AutoVerifyMVC.Services.InspectionFeeCalculator.CompanyConcessionRate:P0} company concession applies upon approval).",
                "CarInquiry", inquiryId, cancellationToken);
        TempData["SellerMessage"] = $"Payment due: PKR {quote.SellerPayment:N0}. Submit a receipt for administrator verification; AutoVerify concession: PKR {quote.CompanyConcession:N0}.";
        return RedirectToAction("SubmitInspection", "Payments", new { inquiryId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller")]
    public async Task<IActionResult> CancelSellerInspection(
        int inquiryId, string reason, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cancelled = await _inquiryRepository.CancelSellerInspectionAsync(
            inquiryId, sellerId, reason, cancellationToken);
        TempData[cancelled ? "SellerMessage" : "SellerError"] = cancelled
            ? "Seller inspection cancelled. Any successful payment is awaiting Admin refund approval."
            : "The inspection can no longer be cancelled because it is in progress or complete.";
        if (cancelled)
        {
            await _audit.RecordAsync("InspectionCancellation", "Succeeded", sellerId, "CarInquiry", inquiryId.ToString(), cancellationToken: cancellationToken);
            var recipients = await _inquiryRepository.GetNotificationRecipientsAsync(inquiryId, cancellationToken);
            if (!string.IsNullOrEmpty(recipients?.BuyerId))
                await _notifications.SendAsync(recipients.BuyerId, "SellerCancelledInspection", "The seller cancelled the inspection. Any successful payment is awaiting Admin approval of a full refund.", "CarInquiry", inquiryId, cancellationToken);
            await NotifyAdministratorsAsync("InspectionRefundPending", $"Seller cancelled inspection request #{inquiryId}; review any pending full refund.", "CarInquiry", inquiryId, cancellationToken);
        }
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller")]
    public async Task<IActionResult> UpdateListingStatus(
        UpdateListingStatusViewModel model, CancellationToken cancellationToken)
    {
        var allowedStatuses = new[] { "Available", "Reserved", "Unavailable", "Sold" };
        if (model.ListingId <= 0 || !allowedStatuses.Contains(model.Status))
            return BadRequest(new { success = false, message = "Choose a valid listing status." });

        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var updated = await _carRepository.UpdateStatusAsync(
            model.ListingId, sellerId, model.Status, cancellationToken);
        if (!updated)
            return NotFound(new { success = false, message = "Listing not found, or an active managed-sale case must be classified by Admin before changing its status." });

        await _audit.RecordAsync("ListingStatusChanged", "Succeeded", sellerId, "CarListing", model.ListingId.ToString(), cancellationToken: cancellationToken);

        return Ok(new { success = true, status = model.Status, message = "Listing status updated." });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller")]
    [RequestSizeLimit(45 * 1024 * 1024)]
    public async Task<IActionResult> CreateListing(
        [Bind(Prefix = "CreateListing")] CreateCarListingViewModel input,
        CancellationToken cancellationToken)
    {
        var imagePath = string.IsNullOrWhiteSpace(input.ImagePath)
            ? "/assets/images/Default.png"
            : input.ImagePath;
        if (!AllowedImagePaths.Contains(imagePath))
            ModelState.AddModelError(nameof(input.ImagePath), "Choose an image from the available vehicle photos.");

        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (!ModelState.IsValid)
        {
            var dashboard = await BuildSellerDashboardAsync(sellerId, cancellationToken);
            dashboard.CreateListing = input;
            return View("Seller", dashboard);
        }

        var listingId = await _carRepository.CreateAsync(new CarListing
        {
            SeedKey = $"seller-{Guid.NewGuid():N}",
            Make = input.Make.Trim(),
            Model = input.Model.Trim(),
            Trim = input.Trim.Trim(),
            ModelYear = input.ModelYear,
            Price = input.Price,
            MileageKm = input.MileageKm,
            EngineCapacityCc = input.EngineCapacityCc,
            Location = input.Location.Trim(),
            BodyType = input.BodyType.Trim(),
            IsImported = input.IsImported,
            IsFourWheelDrive = input.IsFourWheelDrive,
            Engine = input.Engine.Trim(),
            Transmission = input.Transmission.Trim(),
            FuelType = input.FuelType.Trim(),
            IsElectricVehicle = input.IsElectricVehicle || input.FuelType == "Electric",
            Description = input.Description.Trim(),
            ImagePath = imagePath,
            Status = "Available",
            SellerId = sellerId,
            IsSeedData = false,
            CreatedAtUtc = DateTime.UtcNow
        }, cancellationToken);

        await _audit.RecordAsync("ListingCreated", "Succeeded", sellerId, "CarListing", listingId.ToString(), cancellationToken: cancellationToken);

        if (input.Images.Count > 0)
        {
            var imageResult = await _listingImageService.AddImagesAsync(listingId, sellerId, input.Images, cancellationToken);
            TempData[imageResult.Succeeded ? "SellerMessage" : "SellerError"] = imageResult.Succeeded
                ? $"Thank you! Your vehicle listing was added. {imageResult.Message}"
                : $"Your vehicle listing was added, but photo upload failed: {imageResult.Message}";
            if (imageResult.Succeeded)
                TempData["SellerNextSteps"] = "Next steps: Your listing is now live in the marketplace. You can edit details, promote your listing, request a seller inspection, or apply for Sell It For Me below.";
            return RedirectToAction(nameof(Seller));
        }

        TempData["SellerMessage"] = "Thank you! Your vehicle listing has been added.";
        TempData["SellerNextSteps"] = "Next steps: Your listing is now live in the marketplace. You can upload additional photos, promote your listing, request a seller inspection, or apply for Sell It For Me below.";
        return RedirectToAction(nameof(Seller));
    }

    [HttpGet, Authorize(Roles = "Seller")]
    public async Task<IActionResult> EditListing(int id, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var listing = await _carRepository.FindOwnedForEditAsync(id, sellerId, cancellationToken);
        if (listing is null) return NotFound();
        return View(new EditCarListingViewModel
        {
            ListingId = listing.Id,
            Listing = new CreateCarListingViewModel
            {
                Make = listing.Make, Model = listing.Model, Trim = listing.Trim, ModelYear = listing.ModelYear,
                Price = listing.Price, MileageKm = listing.MileageKm, EngineCapacityCc = listing.EngineCapacityCc ?? 1,
                Location = listing.Location, BodyType = listing.BodyType,
                IsImported = listing.IsImported, IsFourWheelDrive = listing.IsFourWheelDrive,
                IsElectricVehicle = listing.IsElectricVehicle, Engine = listing.Engine,
                Transmission = listing.Transmission, FuelType = listing.FuelType,
                Description = listing.Description, ImagePath = listing.ImagePath
            },
            Images = (await _carRepository.GetOwnedListingImagesAsync(id, sellerId, cancellationToken)).Select(image => image.Path).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller")]
    [RequestSizeLimit(45 * 1024 * 1024)]
    public async Task<IActionResult> EditListing(EditCarListingViewModel model, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (!ModelState.IsValid)
        {
            var listing = await _carRepository.FindOwnedForEditAsync(model.ListingId, sellerId, cancellationToken);
            if (listing is null) return NotFound();
            model.Images = (await _carRepository.GetOwnedListingImagesAsync(model.ListingId, sellerId, cancellationToken)).Select(image => image.Path).ToList();
            return View(model);
        }
        var owned = await _carRepository.FindOwnedForEditAsync(model.ListingId, sellerId, cancellationToken);
        if (owned is null) return NotFound();
        owned.Make = model.Listing.Make.Trim();
        owned.Model = model.Listing.Model.Trim();
        owned.Trim = model.Listing.Trim.Trim();
        owned.ModelYear = model.Listing.ModelYear;
        owned.Price = model.Listing.Price;
        owned.MileageKm = model.Listing.MileageKm;
        owned.EngineCapacityCc = model.Listing.EngineCapacityCc;
        owned.Location = model.Listing.Location.Trim();
        owned.BodyType = model.Listing.BodyType.Trim();
        owned.IsImported = model.Listing.IsImported;
        owned.IsFourWheelDrive = model.Listing.IsFourWheelDrive;
        owned.IsElectricVehicle = model.Listing.IsElectricVehicle || model.Listing.FuelType == "Electric";
        owned.Engine = model.Listing.Engine.Trim();
        owned.Transmission = model.Listing.Transmission.Trim();
        owned.FuelType = model.Listing.FuelType.Trim();
        owned.Description = model.Listing.Description.Trim();
        var saved = await _carRepository.SaveListingEditsAsync(owned, cancellationToken);
        if (saved) await _audit.RecordAsync("ListingUpdated", "Succeeded", sellerId, "CarListing", owned.Id.ToString(), cancellationToken: cancellationToken);
        var imageResult = await _listingImageService.AddImagesAsync(owned.Id, sellerId, model.Listing.Images, cancellationToken);
        TempData[imageResult.Succeeded ? "SellerMessage" : "SellerError"] = saved && imageResult.Succeeded
            ? $"Listing updated. {imageResult.Message}"
            : imageResult.Message;
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller")]
    public async Task<IActionResult> DeleteListingImage(int imageId, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _listingImageService.DeleteImageAsync(imageId, sellerId, cancellationToken);
        if (result.Succeeded) await _audit.RecordAsync("ListingImageDeleted", "Succeeded", sellerId, "CarListingImage", imageId.ToString(), cancellationToken: cancellationToken);
        TempData[result.Succeeded ? "SellerMessage" : "SellerError"] = result.Message;
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller")]
    public async Task<IActionResult> PromoteListing(int listingId, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _promotionService.PurchaseAsync(listingId, sellerId, cancellationToken);
        if (result.Succeeded && result.PromotionId is int promotionId)
            return RedirectToAction("SubmitPromotion", "Payments", new { promotionId });
        TempData[result.Succeeded ? "SellerMessage" : "SellerError"] = result.Message;
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Seller")]
    public async Task<IActionResult> UpdateEngineCapacity(
        int listingId, int engineCapacityCc, CancellationToken cancellationToken)
    {
        if (engineCapacityCc is < 1 or > 10000)
        {
            TempData["SellerError"] = "Enter an engine capacity between 1 and 10,000 CC.";
            return RedirectToAction(nameof(Seller));
        }

        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var updated = await _carRepository.UpdateEngineCapacityAsync(
            listingId, sellerId, engineCapacityCc, cancellationToken);
        TempData[updated ? "SellerMessage" : "SellerError"] = updated
            ? "Engine capacity saved. The promotion fee uses this CC value."
            : "Listing not found or unavailable to this seller.";
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller")]
    public async Task<IActionResult> RequestManagedSale(int listingId, bool acceptAgreement, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.RequestAsync(listingId, sellerId, acceptAgreement, cancellationToken);
        TempData[result.Succeeded ? "SellerMessage" : "SellerError"] = result.Message;
        if (result.Succeeded)
            TempData["SellerNextSteps"] = "Next steps: An administrator will evaluate your vehicle's market value and send you a suggested asking-price range to accept or decline in your Sell It For Me cases table.";
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller")]
    public async Task<IActionResult> RespondToManagedEstimate(int caseId, bool accept, decimal? askingPrice, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.RespondToEstimateAsync(caseId, sellerId, accept, askingPrice, cancellationToken);
        TempData[result.Succeeded ? "SellerMessage" : "SellerError"] = result.Message;
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller")]
    public async Task<IActionResult> RespondToManagedExtension(int caseId, bool accept, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.RespondToExtensionAsync(caseId, sellerId, accept, cancellationToken);
        TempData[result.Succeeded ? "SellerMessage" : "SellerError"] = result.Message;
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller")]
    public async Task<IActionResult> RequestManagedSaleCancellation(int caseId, string reason, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.RequestCancellationAsync(caseId, sellerId, reason, cancellationToken);
        TempData[result.Succeeded ? "SellerMessage" : "SellerError"] = result.Message;
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Seller")]
    public async Task<IActionResult> ReportManagedIndependentSale(int caseId, string reason, CancellationToken cancellationToken)
    {
        var sellerId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.ReportIndependentSaleAsync(caseId, sellerId, reason, cancellationToken);
        TempData[result.Succeeded ? "SellerMessage" : "SellerError"] = result.Message;
        return RedirectToAction(nameof(Seller));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> EvaluateManagedSale(int caseId, decimal marketValue, CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.EvaluateAsync(caseId, marketValue, adminId, cancellationToken);
        if (result.Succeeded) await _audit.RecordAsync("ManagedSaleEvaluated", "Succeeded", adminId, "ManagedSaleCase", caseId.ToString(), cancellationToken: cancellationToken);
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> CompleteManagedInspection(int caseId, CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.CompletePhysicalInspectionAsync(caseId, adminId, cancellationToken);
        if (result.Succeeded) await _audit.RecordAsync("ManagedSaleInspectionCompleted", "Succeeded", adminId, "ManagedSaleCase", caseId.ToString(), cancellationToken: cancellationToken);
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> RecordManagedSale(int caseId, decimal salePrice, CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.RecordSaleAsync(caseId, salePrice, adminId, cancellationToken);
        if (result.Succeeded) await _audit.RecordAsync("ManagedSaleSettled", "Succeeded", adminId, "ManagedSaleCase", caseId.ToString(), cancellationToken: cancellationToken);
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> RecordManagedPayout(int caseId, CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.RecordPayoutAsync(caseId, adminId, cancellationToken);
        if (result.Succeeded) await _audit.RecordAsync("ManagedSalePayoutRecorded", "Succeeded", adminId, "ManagedSaleCase", caseId.ToString(), cancellationToken: cancellationToken);
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Admin));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> CloseManagedSale(int caseId, string eventType, string reason, CancellationToken cancellationToken)
    {
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await _managedSaleService.CloseWithSellerChargeAsync(caseId, eventType, reason, adminId, cancellationToken);
        if (result.Succeeded) await _audit.RecordAsync("ManagedSaleClosed", "Succeeded", adminId, "ManagedSaleCase", caseId.ToString(), cancellationToken: cancellationToken);
        TempData[result.Succeeded ? "AdminMessage" : "AdminError"] = result.Message;
        return RedirectToAction(nameof(Admin));
    }

    private async Task<SellerDashboardViewModel> BuildSellerDashboardAsync(
        string sellerId, CancellationToken cancellationToken)
    {
        var stats = await _dashboardRepository.GetSellerStatsAsync(sellerId, cancellationToken);
        return new SellerDashboardViewModel
        {
            Cars = await _carRepository.GetSellerListingsAsync(sellerId, cancellationToken),
            Inquiries = await _inquiryRepository.GetSellerInquiriesAsync(sellerId, cancellationToken),
            ActiveListings = stats.ActiveListings,
            ReservedListings = stats.ReservedListings,
            UnavailableListings = stats.UnavailableListings,
            SoldListings = stats.SoldListings,
            TotalInquiries = stats.TotalInquiries,
            PendingInquiries = stats.PendingInquiries
        };
    }

    private bool IsAjaxRequest() =>
        string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

    private async Task NotifyAdministratorsAsync(string eventType, string message, string relatedType, int relatedId, CancellationToken cancellationToken)
    {
        foreach (var admin in await _userManager.GetUsersInRoleAsync("Administrator"))
            await _notifications.SendAsync(admin.Id, eventType, message, relatedType, relatedId, cancellationToken);
    }

    private static DateTime? ToUtc(DateTime? localDateTime) => PakistanTime.ToUtc(localDateTime);

}
