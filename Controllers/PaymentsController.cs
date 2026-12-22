using System.Security.Claims;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoVerifyMVC.Controllers;

public sealed class PaymentsController(
    PaymentVerificationService payments,
    IWebHostEnvironment environment,
    IAuthorizationService authorization) : Controller
{
    [HttpGet, Authorize(Roles = "Buyer, Seller")]
    public async Task<IActionResult> SubmitInspection(int inquiryId, CancellationToken cancellationToken)
    {
        var model = await payments.GetSubmissionPageAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, inquiryId, null, cancellationToken);
        if (model is null) return NotFound();
        return View("Submit", model);
    }

    [HttpGet, Authorize(Roles = "Seller")]
    public async Task<IActionResult> SubmitPromotion(int promotionId, CancellationToken cancellationToken)
    {
        var model = await payments.GetSubmissionPageAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, null, promotionId, cancellationToken);
        if (model is null) return NotFound();
        return View("Submit", model);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer, Seller")]
    [RequestSizeLimit(PaymentReceiptValidator.MaximumBytes + 256_000)]
    public async Task<IActionResult> SubmitReceipt(PaymentSubmissionInputModel input, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (!ModelState.IsValid)
        {
            var invalidModel = await payments.GetSubmissionPageAsync(userId, input.CarInquiryId, input.ListingPromotionId, cancellationToken);
            if (invalidModel is null) return NotFound();
            invalidModel.SelectedPaymentMethodCode = input.PaymentMethodCode;
            invalidModel.ErrorMessage = "Complete all payment details and upload a receipt.";
            return View("Submit", invalidModel);
        }

        var result = await payments.SubmitAsync(userId, input, cancellationToken);
        if (!result.Succeeded)
        {
            var model = await payments.GetSubmissionPageAsync(userId, input.CarInquiryId, input.ListingPromotionId, cancellationToken);
            if (model is null) return NotFound();
            model.SelectedPaymentMethodCode = input.PaymentMethodCode;
            model.ErrorMessage = result.Message;
            return View("Submit", model);
        }
        TempData["PaymentMessage"] = result.Message;
        return RedirectToAction(nameof(History));
    }

    [HttpGet, Authorize(Roles = "Buyer, Seller")]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var history = await payments.GetApplicantHistoryAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, cancellationToken);
        return View(history);
    }

    [HttpGet, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> Review(CancellationToken cancellationToken)
    {
        ViewBag.RecentDecisions = await payments.GetRecentDecisionsAsync(cancellationToken);
        ViewBag.ConfiguredMethodsCount = (await payments.GetConfiguredMethodsAsync(cancellationToken)).Count;
        return View(await payments.GetPendingReviewsAsync(cancellationToken));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> Decide(PaymentDecisionInputModel input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["PaymentAdminError"] = "Review details are invalid.";
            return RedirectToAction(nameof(Review));
        }
        var result = await payments.ReviewAsync(input.PaymentVerificationId, input.Approve, input.Reason,
            User.FindFirstValue(ClaimTypes.NameIdentifier)!, cancellationToken);
        TempData[result.Succeeded ? "PaymentAdminMessage" : "PaymentAdminError"] = result.Message;
        return RedirectToAction(nameof(Review));
    }

    [HttpGet, Authorize(Roles = "Buyer, Seller, Administrator")]
    public async Task<IActionResult> Receipt(int id, CancellationToken cancellationToken)
    {
        var isAdministrator = User.IsInRole("Administrator");
        if (isAdministrator && !(await authorization.AuthorizeAsync(User, "AdminMfa")).Succeeded)
            return Forbid();

        var applicantId = isAdministrator ? null : User.FindFirstValue(ClaimTypes.NameIdentifier);
        var payment = await payments.GetReceiptAsync(id, applicantId, isAdministrator, cancellationToken);
        if (payment is null) return NotFound();
        var root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "App_Data", "PaymentReceipts"));
        var path = Path.GetFullPath(Path.Combine(root, payment.ReceiptStorageName));
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(path))
            return NotFound();
        return PhysicalFile(path, payment.ReceiptContentType, payment.ReceiptFileName, enableRangeProcessing: false);
    }

    [HttpGet, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> Methods(CancellationToken cancellationToken) =>
        View(await payments.GetAllMethodsAsync(cancellationToken));

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> AddMethod(AddPaymentMethodInputModel input, CancellationToken cancellationToken)
    {
        var added = ModelState.IsValid && await payments.AddPaymentMethodAsync(input.DisplayName,
            User.FindFirstValue(ClaimTypes.NameIdentifier)!, cancellationToken);
        TempData[added ? "PaymentAdminMessage" : "PaymentAdminError"] = added
            ? $"{input.DisplayName.Trim()} was added disabled. Enter verified account details before enabling it."
            : "Enter a unique method name of 3 to 30 letters, numbers, spaces, hyphens, or underscores.";
        return RedirectToAction(nameof(Methods));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator", Policy = "AdminMfa")]
    public async Task<IActionResult> SaveMethod(PaymentMethodConfigurationInputModel input, CancellationToken cancellationToken)
    {
        var saved = ModelState.IsValid && await payments.SaveMethodConfigurationAsync(input.Code,
            input.AccountTitle ?? string.Empty, input.AccountIdentifier ?? string.Empty, input.Instructions ?? string.Empty, input.IsEnabled,
            User.FindFirstValue(ClaimTypes.NameIdentifier)!, cancellationToken);
        TempData[saved ? "PaymentAdminMessage" : "PaymentAdminError"] = saved
            ? $"{input.Code} payment instructions saved."
            : "Enter account title, account information, and instructions before enabling a payment method. Check all field lengths.";
        return RedirectToAction(nameof(Methods));
    }
}
