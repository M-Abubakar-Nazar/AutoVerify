using System.Security.Claims;
using AutoVerifyMVC.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace AutoVerifyMVC.Security;

public sealed class AdminMfaRequirement : IAuthorizationRequirement;

public sealed class AdminMfaHandler(UserManager<ApplicationUser> users) : AuthorizationHandler<AdminMfaRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminMfaRequirement requirement)
    {
        if (!context.User.IsInRole("Administrator"))
        {
            context.Succeed(requirement);
            return;
        }
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id is not null && await users.FindByIdAsync(id) is { TwoFactorEnabled: true })
            context.Succeed(requirement);
    }
}
