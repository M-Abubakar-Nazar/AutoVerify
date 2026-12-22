using System.Security.Claims;
using System.Text.Encodings.Web;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Identity;

namespace AutoVerifyMVC.Controllers;

public sealed class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IAppEmailSender emailSender,
    ISecurityAuditService audit,
    IConfiguration configuration) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Login()
    {
        if (User.Identity?.IsAuthenticated != true) return View();
        var current = await userManager.GetUserAsync(User);
        if (current is not null && await userManager.IsInRoleAsync(current, "Administrator") && !current.TwoFactorEnabled)
            return RedirectToAction(nameof(EnableAuthenticator));
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth-login")]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.FindByEmailAsync(model.Email.Trim());
        var result = user is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await signInManager.PasswordSignInAsync(user.UserName ?? user.Email!, model.Password,
                model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            await audit.RecordAsync("Login", "Succeeded", user?.Id, "ApplicationUser", user?.Id,
                clientAddress: ClientAddress(), cancellationToken: cancellationToken);
            if (user is not null && await userManager.IsInRoleAsync(user, "Administrator") && !user.TwoFactorEnabled)
                return RedirectToAction(nameof(EnableAuthenticator));
            return RedirectToAction("Index", "Dashboard");
        }
        if (result.RequiresTwoFactor) return RedirectToAction(nameof(TwoFactorLogin), new { model.RememberMe });

        var locked = result.IsLockedOut;
        await audit.RecordAsync(locked ? "AccountLockout" : "Login", locked ? "LockedOut" : "Failed",
            user?.Id, "ApplicationUser", user?.Id, clientAddress: ClientAddress(), cancellationToken: cancellationToken);
        ModelState.AddModelError(string.Empty, "Invalid email or password. Check that you are using the email address registered on this account.");
        return View(model);
    }

    [HttpGet]
    public IActionResult TwoFactorLogin(bool rememberMe) => View(new TwoFactorLoginViewModel { RememberMe = rememberMe });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth-login")]
    public async Task<IActionResult> TwoFactorLogin(TwoFactorLoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await signInManager.GetTwoFactorAuthenticationUserAsync();
        if (user is null) return RedirectToAction(nameof(Login));
        var code = model.Code.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        var result = code.Length == 6 && code.All(char.IsDigit)
            ? await signInManager.TwoFactorAuthenticatorSignInAsync(code, model.RememberMe, rememberClient: false)
            : await signInManager.TwoFactorRecoveryCodeSignInAsync(model.Code);
        if (result.Succeeded)
        {
            await audit.RecordAsync("TwoFactorLogin", "Succeeded", user.Id, "ApplicationUser", user.Id,
                clientAddress: ClientAddress(), cancellationToken: cancellationToken);
            return RedirectToAction("Index", "Dashboard");
        }
        await audit.RecordAsync("TwoFactorLogin", result.IsLockedOut ? "LockedOut" : "Failed", user.Id,
            "ApplicationUser", user.Id, clientAddress: ClientAddress(), cancellationToken: cancellationToken);
        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "This account is temporarily locked. Try again later."
            : "The verification code is invalid.");
        return View(model);
    }

    [HttpGet, Authorize(Roles = "Administrator")]
    public async Task<IActionResult> EnableAuthenticator()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        if (user.TwoFactorEnabled) return RedirectToAction("Admin", "Dashboard");
        var key = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(key))
        {
            await userManager.ResetAuthenticatorKeyAsync(user);
            key = await userManager.GetAuthenticatorKeyAsync(user);
        }
        var email = Uri.EscapeDataString(user.Email ?? user.UserName ?? "admin");
        var issuer = Uri.EscapeDataString("AutoVerify");
        return View(new AuthenticatorSetupViewModel
        {
            SharedKey = FormatKey(key ?? string.Empty),
            AuthenticatorUri = $"otpauth://totp/{issuer}:{email}?secret={key}&issuer={issuer}&digits=6"
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Administrator"), EnableRateLimiting("auth-login")]
    public async Task<IActionResult> EnableAuthenticator(AuthenticatorSetupViewModel model, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        if (user.TwoFactorEnabled) return RedirectToAction("Admin", "Dashboard");
        if (!ModelState.IsValid)
        {
            var key = await userManager.GetAuthenticatorKeyAsync(user) ?? string.Empty;
            model.SharedKey = FormatKey(key);
            model.AuthenticatorUri = $"otpauth://totp/AutoVerify:{Uri.EscapeDataString(user.Email ?? "admin")}?secret={key}&issuer=AutoVerify&digits=6";
            return View(model);
        }
        var code = model.Code.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        var valid = await userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code);
        if (!valid)
        {
            ModelState.AddModelError(nameof(model.Code), "That authenticator code is invalid. Check the device time and try again.");
            var key = await userManager.GetAuthenticatorKeyAsync(user) ?? string.Empty;
            model.SharedKey = FormatKey(key);
            model.AuthenticatorUri = $"otpauth://totp/AutoVerify:{Uri.EscapeDataString(user.Email ?? "admin")}?secret={key}&issuer=AutoVerify&digits=6";
            return View(model);
        }
        var enabled = await userManager.SetTwoFactorEnabledAsync(user, true);
        if (!enabled.Succeeded)
        {
            foreach (var error in enabled.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }
        var stamp = await userManager.UpdateSecurityStampAsync(user);
        if (!stamp.Succeeded) return Forbid();
        model.RecoveryCodes = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10) ?? []).ToList();
        await signInManager.RefreshSignInAsync(user);
        await audit.RecordAsync("AdministratorMfaEnabled", "Succeeded", user.Id, "ApplicationUser", user.Id,
            clientAddress: ClientAddress(), cancellationToken: cancellationToken);
        return View(model);
    }

    [HttpGet]
    public IActionResult Signup() => User.Identity?.IsAuthenticated == true
        ? RedirectToAction("Index", "Dashboard") : View(new RegisterViewModel());

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth-register")]
    public async Task<IActionResult> Signup(RegisterViewModel model, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(model.Website))
        {
            ModelState.AddModelError(string.Empty, "Registration could not be completed.");
            return View(model);
        }
        if (!ModelState.IsValid) return View(model);
        if (model.Role is not ("Buyer" or "Seller"))
        {
            ModelState.AddModelError(nameof(model.Role), "Choose Buyer or Seller.");
            return View(model);
        }
        if (model.Role == "Seller" && string.IsNullOrWhiteSpace(model.PhoneNumber))
        {
            ModelState.AddModelError(nameof(model.PhoneNumber), "Enter a phone number to complete your seller profile.");
            return View(model);
        }

        var normalizedEmail = model.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            FullName = model.FullName.Trim(),
            PhoneNumber = model.Role == "Seller" ? model.PhoneNumber?.Trim() : null,
            EmailConfirmed = true
        };
        var result = await userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors.Where(error => error.Code is not ("DuplicateEmail" or "DuplicateUserName")))
                ModelState.AddModelError(string.Empty, error.Description);
            if (result.Errors.Any(error => error.Code is "DuplicateEmail" or "DuplicateUserName"))
                ModelState.AddModelError(string.Empty, "Registration could not be completed. If this address already has an account, sign in or request a verification link.");
            return View(model);
        }

        var claimResult = await userManager.AddClaimAsync(user, new Claim("FullName", user.FullName));
        var roleResult = claimResult.Succeeded
            ? await userManager.AddToRoleAsync(user, "Buyer")
            : claimResult;
        if (roleResult.Succeeded && model.Role == "Seller")
            roleResult = await userManager.AddToRoleAsync(user, "Seller");
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            foreach (var error in roleResult.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        await audit.RecordAsync("Registration", "CreatedWithoutEmailConfirmation", user.Id, "ApplicationUser", user.Id,
            clientAddress: ClientAddress(), cancellationToken: cancellationToken);
        await signInManager.SignInAsync(user, isPersistent: false);
        TempData["RegistrationMessage"] = "Your account is ready. You are now signed in.";
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpGet]
    public IActionResult ConfirmEmail(string? userId, string? token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
            return View("ConfirmationResult", new ConfirmationResultViewModel { Succeeded = false });
        return View(new ConfirmEmailInputModel { UserId = userId, Token = token });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth-email")]
    public async Task<IActionResult> ConfirmEmail(ConfirmEmailInputModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View("ConfirmationResult", new ConfirmationResultViewModel { Succeeded = false });
        var user = await userManager.FindByIdAsync(model.UserId);
        if (user is null || user.EmailConfirmed)
            return View("ConfirmationResult", new ConfirmationResultViewModel { Succeeded = false });
        var result = await userManager.ConfirmEmailAsync(user, model.Token);
        if (result.Succeeded)
        {
            await userManager.UpdateSecurityStampAsync(user);
            await audit.RecordAsync("EmailConfirmation", "Succeeded", user.Id, "ApplicationUser", user.Id,
                clientAddress: ClientAddress(), cancellationToken: cancellationToken);
            return View("ConfirmationResult", new ConfirmationResultViewModel { Succeeded = true });
        }
        await audit.RecordAsync("EmailConfirmation", "Failed", user.Id, "ApplicationUser", user.Id,
            clientAddress: ClientAddress(), cancellationToken: cancellationToken);
        return View("ConfirmationResult", new ConfirmationResultViewModel { Succeeded = false });
    }

    [HttpGet]
    public IActionResult ResendConfirmation() => View(new EmailInputModel());

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth-email")]
    public async Task<IActionResult> ResendConfirmation(EmailInputModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.FindByEmailAsync(model.Email.Trim());
        var delivered = user is not null && !user.EmailConfirmed && await SendConfirmationAsync(user, cancellationToken);
        if (user is not null)
            await audit.RecordAsync("ResendEmailConfirmation", delivered ? "Delivered" : "NotDelivered",
                user.Id, "ApplicationUser", user.Id, clientAddress: ClientAddress(), cancellationToken: cancellationToken);
        return View("EmailRequestNotice", new EmailRequestNoticeViewModel
        {
            Message = "If the account exists and email delivery is configured, a verification message was sent. If it does not arrive, contact support; the site does not activate unverified accounts."
        });
    }

    [HttpGet]
    public IActionResult ForgotPassword() => View(new EmailInputModel());

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth-email")]
    public async Task<IActionResult> ForgotPassword(EmailInputModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.FindByEmailAsync(model.Email.Trim());
        var delivered = false;
        if (user is not null && user.EmailConfirmed)
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var link = BuildLink("ResetPassword", new Dictionary<string, string?>
            {
                ["userId"] = user.Id, ["token"] = token
            });
            delivered = await emailSender.SendAsync(user.Email!, "Reset your AutoVerify password",
                $"<p>A password reset was requested for your account.</p><p><a href=\"{HtmlEncoder.Default.Encode(link)}\">Reset password</a></p><p>If you did not request this, ignore this email.</p>", cancellationToken);
            await audit.RecordAsync("PasswordResetRequested", delivered ? "Delivered" : "NotDelivered",
                user.Id, "ApplicationUser", user.Id, clientAddress: ClientAddress(), cancellationToken: cancellationToken);
        }
        return View("EmailRequestNotice", new EmailRequestNoticeViewModel
        {
            Message = "If the account exists and email delivery is configured, password reset instructions were sent. If no message arrives, contact support; no password was changed."
        });
    }

    [HttpGet]
    public IActionResult ResetPassword(string? userId, string? token) =>
        string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token)
            ? View("ConfirmationResult", new ConfirmationResultViewModel { Succeeded = false })
            : View(new ResetPasswordInputModel { UserId = userId, Token = token });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth-email")]
    public async Task<IActionResult> ResetPassword(ResetPasswordInputModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.FindByIdAsync(model.UserId);
        if (user is null || !user.EmailConfirmed)
            return View("ConfirmationResult", new ConfirmationResultViewModel { Succeeded = false });
        var result = await userManager.ResetPasswordAsync(user, model.Token, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }
        await signInManager.RefreshSignInAsync(user);
        await audit.RecordAsync("PasswordReset", "Succeeded", user.Id, "ApplicationUser", user.Id,
            clientAddress: ClientAddress(), cancellationToken: cancellationToken);
        return View("ConfirmationResult", new ConfirmationResultViewModel { Succeeded = true, PasswordReset = true });
    }

    [HttpGet, Authorize(Roles = "Buyer")]
    public async Task<IActionResult> ActivateSeller()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        if (await userManager.IsInRoleAsync(user, "Seller")) return RedirectToAction("Seller", "Dashboard");
        return View(new SellerProfileInputModel { FullName = user.FullName, PhoneNumber = user.PhoneNumber ?? string.Empty });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = "Buyer")]
    public async Task<IActionResult> ActivateSeller(SellerProfileInputModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        if (await userManager.IsInRoleAsync(user, "Seller")) return RedirectToAction("Seller", "Dashboard");

        user.FullName = model.FullName.Trim();
        user.PhoneNumber = model.PhoneNumber.Trim();
        var update = await userManager.UpdateAsync(user);
        if (!update.Succeeded)
        {
            foreach (var error in update.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }
        var nameClaim = (await userManager.GetClaimsAsync(user)).FirstOrDefault(claim => claim.Type == "FullName");
        if (nameClaim is not null) await userManager.RemoveClaimAsync(user, nameClaim);
        var claimResult = await userManager.AddClaimAsync(user, new Claim("FullName", user.FullName));
        if (!claimResult.Succeeded)
        {
            foreach (var error in claimResult.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }
        var roleResult = await userManager.AddToRoleAsync(user, "Seller");
        if (!roleResult.Succeeded)
        {
            foreach (var error in roleResult.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }
        await userManager.UpdateSecurityStampAsync(user);
        await signInManager.RefreshSignInAsync(user);
        if (HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.ISessionFeature>()?.Session is ISession session)
        {
            session.SetString("PreferredWorkspace", "Seller");
        }
        await audit.RecordAsync("SellerCapabilityActivated", "Succeeded", user.Id, "ApplicationUser", user.Id);
        return RedirectToAction("Seller", "Dashboard");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => StatusCode(StatusCodes.Status403Forbidden);

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    private async Task<bool> SendConfirmationAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        if (user.EmailConfirmed || string.IsNullOrWhiteSpace(user.Email)) return false;
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = BuildLink("ConfirmEmail", new Dictionary<string, string?>
        {
            ["userId"] = user.Id, ["token"] = token
        });
        var delivered = await emailSender.SendAsync(user.Email, "Confirm your AutoVerify email",
            $"<p>Confirm your email address to activate your AutoVerify account.</p><p><a href=\"{HtmlEncoder.Default.Encode(link)}\">Confirm email</a></p><p>This link expires in three hours.</p>", cancellationToken);
        await audit.RecordAsync("ConfirmationEmail", delivered ? "Delivered" : "NotDelivered",
            user.Id, "ApplicationUser", user.Id, cancellationToken: cancellationToken);
        return delivered;
    }

    private string BuildLink(string action, IDictionary<string, string?> query)
    {
        var publicBaseUrl = configuration["Email:PublicBaseUrl"];
        if (string.IsNullOrWhiteSpace(publicBaseUrl) && HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment())
            publicBaseUrl = "https://localhost:7057";
        if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var baseUri)
            || baseUri.AbsolutePath != "/" || !string.IsNullOrEmpty(baseUri.Query)
            || !string.IsNullOrEmpty(baseUri.Fragment) || !string.IsNullOrEmpty(baseUri.UserInfo)
            || baseUri.Scheme != Uri.UriSchemeHttps && !HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment())
            throw new InvalidOperationException("Email:PublicBaseUrl must be configured as a trusted HTTPS application origin.");
        var path = Url.Action(action, "Account") ?? throw new InvalidOperationException("Could not generate account action URL.");
        var queryString = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(path, query);
        return new Uri(baseUri, queryString).ToString();
    }

    private string? ClientAddress() => HttpContext.Connection.RemoteIpAddress?.ToString();

    private static string FormatKey(string key) => string.Join(" ", Enumerable.Range(0, (key.Length + 3) / 4)
        .Select(index => key.Substring(index * 4, Math.Min(4, key.Length - index * 4))));
}




