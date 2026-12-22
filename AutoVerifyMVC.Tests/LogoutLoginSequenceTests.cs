using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using AutoVerifyMVC.Controllers;
using AutoVerifyMVC.Data;
using AutoVerifyMVC.Data.Repositories;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AutoVerifyMVC.Tests;

public sealed class LogoutLoginSequenceTests : IDisposable
{
    private readonly SqliteConnection _connection;

    public LogoutLoginSequenceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Logout_ClearsSession_SignsOut_AndRedirectsToHome()
    {
        var session = new TestSession();
        session.SetString("PreferredWorkspace", "Seller");
        var httpContext = new DefaultHttpContext { Session = session };
        var signInManager = new TrackingSignInManager(httpContext);

        var controller = new AccountController(
            CreateUserManager(),
            signInManager,
            new NoopEmailSender(),
            new NoopAuditService(),
            new ConfigurationBuilder().Build())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var result = await controller.Logout();

        Assert.True(signInManager.SignedOut);
        Assert.Null(session.GetString("PreferredWorkspace"));
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Home", redirect.ControllerName);
    }

    [Fact]
    public async Task LoginGet_AfterLogout_ReturnsLoginViewForUnauthenticatedUser()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity())
        };
        var controller = new AccountController(
            CreateUserManager(),
            new TrackingSignInManager(httpContext),
            new NoopEmailSender(),
            new NoopAuditService(),
            new ConfigurationBuilder().Build())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var result = await controller.Login();

        Assert.IsType<ViewResult>(result);
    }

    [Fact]
    public void StatusCode_AcceptsPostReExecution_Without405()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
        using var db = new ApplicationDbContext(options);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Post;

        var controller = new HomeController(new CarRepository(db, cache), db)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var result = controller.StatusCode(StatusCodes.Status404NotFound);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("NotFound", view.ViewName);
        Assert.Equal(StatusCodes.Status404NotFound, httpContext.Response.StatusCode);
    }

    private static UserManager<ApplicationUser> CreateUserManager() => new(
        new FakeUserStore(),
        Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
        new PasswordHasher<ApplicationUser>(),
        [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
        null!, NullLogger<UserManager<ApplicationUser>>.Instance);

    private sealed class TrackingSignInManager(HttpContext httpContext) : SignInManager<ApplicationUser>(
        CreateUserManager(),
        new HttpContextAccessor { HttpContext = httpContext },
        new FakeClaimsPrincipalFactory(),
        Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
        NullLogger<SignInManager<ApplicationUser>>.Instance,
        new FakeAuthenticationSchemeProvider(),
        new DefaultUserConfirmation<ApplicationUser>())
    {
        public bool SignedOut { get; private set; }

        public override Task SignOutAsync()
        {
            SignedOut = true;
            return Task.CompletedTask;
        }
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _store = new();
        public string Id => "test-session";
        public bool IsAvailable => true;
        public IEnumerable<string> Keys => _store.Keys;
        public void Clear() => _store.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _store.Remove(key);
        public void Set(string key, byte[] value) => _store[key] = value;
        public bool TryGetValue(string key, [NotNullWhen(true)] out byte[]? value) => _store.TryGetValue(key, out value);
    }

    private sealed class FakeClaimsPrincipalFactory : IUserClaimsPrincipalFactory<ApplicationUser>
    {
        public Task<ClaimsPrincipal> CreateAsync(ApplicationUser user) => Task.FromResult(new ClaimsPrincipal());
    }

    private sealed class FakeAuthenticationSchemeProvider : IAuthenticationSchemeProvider
    {
        public void AddScheme(AuthenticationScheme scheme) { }
        public Task<IEnumerable<AuthenticationScheme>> GetAllSchemesAsync() => Task.FromResult<IEnumerable<AuthenticationScheme>>([]);
        public Task<AuthenticationScheme?> GetDefaultAuthenticateSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
        public Task<AuthenticationScheme?> GetDefaultChallengeSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
        public Task<AuthenticationScheme?> GetDefaultForbidSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
        public Task<AuthenticationScheme?> GetDefaultSignInSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
        public Task<AuthenticationScheme?> GetDefaultSignOutSchemeAsync() => Task.FromResult<AuthenticationScheme?>(null);
        public Task<IEnumerable<AuthenticationScheme>> GetRequestHandlerSchemesAsync() => Task.FromResult<IEnumerable<AuthenticationScheme>>([]);
        public Task<AuthenticationScheme?> GetSchemeAsync(string name) => Task.FromResult<AuthenticationScheme?>(null);
        public void RemoveScheme(string name) { }
    }

    private sealed class NoopEmailSender : IAppEmailSender
    {
        public Task<bool> SendAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class NoopAuditService : ISecurityAuditService
    {
        public Task RecordAsync(string eventType, string outcome, string? actorUserId = null, string? targetType = null, string? targetId = null, string? ipAddress = null, string? details = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeUserStore : IUserRoleStore<ApplicationUser>
    {
        public Task AddToRoleAsync(ApplicationUser user, string roleName, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult(IdentityResult.Success);
        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult(IdentityResult.Success);
        public void Dispose() { }
        public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) => Task.FromResult<ApplicationUser?>(null);
        public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) => Task.FromResult<ApplicationUser?>(null);
        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.NormalizedUserName);
        public Task<IList<string>> GetRolesAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult<IList<string>>([]);
        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult(user.Id);
        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult<string?>(user.UserName);
        public Task<IList<ApplicationUser>> GetUsersInRoleAsync(string roleName, CancellationToken cancellationToken) => Task.FromResult<IList<ApplicationUser>>([]);
        public Task<bool> IsInRoleAsync(ApplicationUser user, string roleName, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task RemoveFromRoleAsync(ApplicationUser user, string roleName, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken) => Task.FromResult(IdentityResult.Success);
    }
}
