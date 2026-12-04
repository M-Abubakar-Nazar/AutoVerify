using System.Security.Claims;
using AutoVerifyMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Caching.Memory;

namespace AutoVerifyMVC.Security;

public sealed class AuditAuthorizationResultHandler(ILogger<AuditAuthorizationResultHandler> logger, IMemoryCache cache)
    : IAuthorizationMiddlewareResultHandler
{
    private readonly IAuthorizationMiddlewareResultHandler fallback = new AuthorizationMiddlewareResultHandler();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden && context.User.Identity?.IsAuthenticated == true)
        {
            try
            {
                var actor = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
                var route = $"{context.Request.Method} {context.Request.Path}";
                var throttleKey = $"forbidden-audit:{actor}:{route}";
                if (!cache.TryGetValue(throttleKey, out _))
                {
                    cache.Set(throttleKey, true, TimeSpan.FromMinutes(1));
                    var audit = context.RequestServices.GetRequiredService<ISecurityAuditService>();
                    await audit.RecordAsync("AuthorizationDenied", "Forbidden", actor, "Route", route,
                        clientAddress: context.Connection.RemoteIpAddress?.ToString(), cancellationToken: context.RequestAborted);
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning("Could not record a forbidden request ({FailureType}).", exception.GetType().Name);
            }
        }
        await fallback.HandleAsync(next, context, policy, authorizeResult);
    }
}
