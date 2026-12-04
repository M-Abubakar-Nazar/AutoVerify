using AutoVerifyMVC.Models;
using Microsoft.AspNetCore.Identity;

namespace AutoVerifyMVC.Services;

public sealed class CommonPasswordValidator : IPasswordValidator<ApplicationUser>
{
    private static readonly HashSet<string> CommonPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "Password123!", "P@ssw0rd123", "Password@123", "Qwerty123!", "Welcome123!",
        "Admin123!", "Letmein123!", "Passw0rd!", "Iloveyou123!"
    };

    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password)
    {
        if (password is not null && CommonPasswords.Contains(password))
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = "PasswordTooCommon",
                Description = "Choose a password that is not commonly used."
            }));
        return Task.FromResult(IdentityResult.Success);
    }
}
