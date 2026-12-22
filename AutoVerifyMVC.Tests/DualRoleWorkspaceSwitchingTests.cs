using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Security.Claims;
using AutoVerifyMVC.Controllers;
using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AutoVerifyMVC.Tests;

public sealed class DualRoleWorkspaceSwitchingTests : IDisposable
{
    private readonly SqliteConnection _connection;

    public DualRoleWorkspaceSwitchingTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void Buyer_only_account_redirects_to_buyer_dashboard_from_index()
    {
        var session = new TestSession();
        var controller = CreateDashboardController(CreatePrincipal("buyer-1", "Buyer"), session);

        var result = controller.Index();

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Buyer", redirect.ActionName);
    }

    [Fact]
    public async Task Completing_seller_profile_grants_seller_retains_buyer_and_refreshes_signin_immediately()
    {
        await using var db = await CreateDbAsync();
        using var userManager = CreateUserManager(db);
        using var roleManager = CreateRoleManager(db);
        await EnsureRolesAsync(roleManager);

        var user = new ApplicationUser
        {
            Id = "user-1",
            UserName = "dual@example.com",
            Email = "dual@example.com",
            FullName = "Dual User",
            EmailConfirmed = true
        };
        Assert.True((await userManager.CreateAsync(user)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, "Buyer")).Succeeded);

        var session = new TestSession();
        var httpContext = new DefaultHttpContext
        {
            Session = session,
            User = CreatePrincipal(user.Id, "Buyer")
        };
        var signInManager = new CapturingSignInManager(userManager, httpContext);
        var accountController = CreateAccountController(userManager, signInManager, httpContext);

        var result = await accountController.ActivateSeller(new SellerProfileInputModel
        {
            FullName = "Dual User",
            PhoneNumber = "+923001234567"
        });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Seller", redirect.ActionName);
        Assert.Equal("Dashboard", redirect.ControllerName);

        Assert.True(await userManager.IsInRoleAsync(user, "Buyer"));
        Assert.True(await userManager.IsInRoleAsync(user, "Seller"));
        Assert.True(signInManager.RefreshedPrincipal is not null);
        Assert.True(signInManager.RefreshedPrincipal!.IsInRole("Buyer"));
        Assert.True(signInManager.RefreshedPrincipal!.IsInRole("Seller"));
        Assert.Equal("Seller", session.GetString("PreferredWorkspace"));
    }

    [Fact]
    public void Buyer_to_seller_and_seller_to_buyer_switching_works_repeatedly_without_logout()
    {
        var session = new TestSession();
        var principal = CreatePrincipal("dual-1", "Buyer", "Seller");
        var controller = CreateDashboardController(principal, session);

        for (var i = 0; i < 3; i++)
        {
            var toSeller = Assert.IsType<RedirectToActionResult>(controller.SetWorkspace("Seller"));
            Assert.Equal("Seller", toSeller.ActionName);
            Assert.Equal("Seller", session.GetString("PreferredWorkspace"));
            Assert.True(principal.IsInRole("Buyer"));
            Assert.True(principal.IsInRole("Seller"));

            var toBuyer = Assert.IsType<RedirectToActionResult>(controller.SetWorkspace("Buyer"));
            Assert.Equal("Buyer", toBuyer.ActionName);
            Assert.Equal("Buyer", session.GetString("PreferredWorkspace"));
            Assert.True(principal.IsInRole("Buyer"));
            Assert.True(principal.IsInRole("Seller"));
        }
    }

    [Fact]
    public void Refreshing_dashboard_index_preserves_selected_workspace_across_requests()
    {
        var session = new TestSession();
        var principal = CreatePrincipal("dual-1", "Buyer", "Seller");

        var firstRequest = CreateDashboardController(principal, session);
        Assert.IsType<RedirectToActionResult>(firstRequest.SetWorkspace("Seller"));

        var refreshedRequest = CreateDashboardController(principal, session);
        var indexRedirect = Assert.IsType<RedirectToActionResult>(refreshedRequest.Index());
        Assert.Equal("Seller", indexRedirect.ActionName);

        Assert.IsType<RedirectToActionResult>(refreshedRequest.SetWorkspace("Buyer"));
        var secondRefresh = CreateDashboardController(principal, session);
        var buyerRedirect = Assert.IsType<RedirectToActionResult>(secondRefresh.Index());
        Assert.Equal("Buyer", buyerRedirect.ActionName);
    }

    [Fact]
    public async Task Logout_then_login_retains_both_capabilities_and_allows_workspace_switching()
    {
        await using var db = await CreateDbAsync();
        using var userManager = CreateUserManager(db);
        using var roleManager = CreateRoleManager(db);
        await EnsureRolesAsync(roleManager);

        var user = new ApplicationUser
        {
            Id = "dual-2",
            UserName = "dual2@example.com",
            Email = "dual2@example.com",
            FullName = "Dual Two",
            PhoneNumber = "+923001112233",
            EmailConfirmed = true
        };
        Assert.True((await userManager.CreateAsync(user, "StrongPass!1234")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, "Buyer")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, "Seller")).Succeeded);

        var session = new TestSession();
        session.SetString("PreferredWorkspace", "Seller");
        var httpContext = new DefaultHttpContext { Session = session };
        var signInManager = new CapturingSignInManager(userManager, httpContext);
        var accountController = CreateAccountController(userManager, signInManager, httpContext);

        var logoutResult = Assert.IsType<RedirectToActionResult>(await accountController.Logout());
        Assert.Equal("Index", logoutResult.ActionName);
        Assert.Equal("Home", logoutResult.ControllerName);
        Assert.Null(session.GetString("PreferredWorkspace"));

        var loginResult = Assert.IsType<RedirectToActionResult>(await accountController.Login(new LoginViewModel
        {
            Email = "dual2@example.com",
            Password = "StrongPass!1234"
        }, CancellationToken.None));
        Assert.Equal("Index", loginResult.ActionName);
        Assert.Equal("Dashboard", loginResult.ControllerName);

        var loggedInPrincipal = signInManager.SignedInPrincipal!;
        Assert.True(loggedInPrincipal.IsInRole("Buyer"));
        Assert.True(loggedInPrincipal.IsInRole("Seller"));

        var dashboard = CreateDashboardController(loggedInPrincipal, session);
        var defaultIndex = Assert.IsType<RedirectToActionResult>(dashboard.Index());
        Assert.Equal("Buyer", defaultIndex.ActionName);

        var switchToSeller = Assert.IsType<RedirectToActionResult>(dashboard.SetWorkspace("Seller"));
        Assert.Equal("Seller", switchToSeller.ActionName);
    }

    [Fact]
    public void Buyer_only_account_cannot_switch_to_or_access_seller_workspace()
    {
        var session = new TestSession();
        session.SetString("PreferredWorkspace", "Seller");
        var buyerOnlyPrincipal = CreatePrincipal("buyer-only", "Buyer");
        var dashboard = CreateDashboardController(buyerOnlyPrincipal, session);

        var indexRedirect = Assert.IsType<RedirectToActionResult>(dashboard.Index());
        Assert.Equal("Buyer", indexRedirect.ActionName);

        Assert.IsType<ForbidResult>(dashboard.SetWorkspace("Seller"));
        Assert.IsType<ForbidResult>(dashboard.SetWorkspace("Administrator"));
        Assert.IsType<ForbidResult>(dashboard.SetWorkspace(null!));

        var sellerAuthorize = typeof(DashboardController)
            .GetMethod(nameof(DashboardController.Seller))!
            .GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(sellerAuthorize);
        Assert.Equal("Seller", sellerAuthorize!.Roles);

        var accountController = CreateAccountController(
            CreateUserManager(new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options)),
            null!,
            new DefaultHttpContext());
        var denied = Assert.IsType<StatusCodeResult>(accountController.AccessDenied());
        Assert.Equal(StatusCodes.Status403Forbidden, denied.StatusCode);
    }

    [Fact]
    public void Site_js_defers_button_disabling_so_named_submit_buttons_post_values()
    {
        var jsPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "wwwroot", "js", "site.js"));
        var js = File.ReadAllText(jsPath);

        Assert.Contains("setTimeout", js, StringComparison.Ordinal);
        Assert.Contains("dataset.submitting", js, StringComparison.Ordinal);
    }

    private async Task<ApplicationDbContext> CreateDbAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;
        var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private static async Task EnsureRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var role in new[] { "Buyer", "Seller", "Inspector", "Administrator" })
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }
    }

    private static ClaimsPrincipal CreatePrincipal(string userId, params string[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, userId), new(ClaimTypes.Name, $"{userId}@example.com") };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Identity.Application"));
    }

    private static DashboardController CreateDashboardController(ClaimsPrincipal user, ISession session) =>
        new(null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = user,
                    Session = session
                }
            }
        };

    private static AccountController CreateAccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        HttpContext httpContext) =>
        new(userManager, signInManager, new NoopEmailSender(), new NoopAuditService(), new ConfigurationBuilder().Build())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

    private static UserManager<ApplicationUser> CreateUserManager(ApplicationDbContext db) => new(
        new UserStore<ApplicationUser>(db),
        Options.Create(new IdentityOptions()),
        new PasswordHasher<ApplicationUser>(),
        [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
        null!, NullLogger<UserManager<ApplicationUser>>.Instance);

    private static RoleManager<IdentityRole> CreateRoleManager(ApplicationDbContext db) => new(
        new RoleStore<IdentityRole>(db),
        [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
        NullLogger<RoleManager<IdentityRole>>.Instance);

    private sealed class CapturingSignInManager(UserManager<ApplicationUser> userManager, HttpContext httpContext)
        : SignInManager<ApplicationUser>(
            userManager,
            new HttpContextAccessor { HttpContext = httpContext },
            new RoleClaimsPrincipalFactory(userManager),
            Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<ApplicationUser>>.Instance,
            new FakeAuthenticationSchemeProvider(),
            new DefaultUserConfirmation<ApplicationUser>())
    {
        public ClaimsPrincipal? RefreshedPrincipal { get; private set; }
        public ClaimsPrincipal? SignedInPrincipal { get; private set; }

        public override async Task RefreshSignInAsync(ApplicationUser user)
        {
            RefreshedPrincipal = await ClaimsFactory.CreateAsync(user);
        }

        public override async Task<Microsoft.AspNetCore.Identity.SignInResult> PasswordSignInAsync(
            string userName, string password, bool isPersistent, bool lockoutOnFailure)
        {
            var user = await UserManager.FindByNameAsync(userName);
            if (user is null || !await UserManager.CheckPasswordAsync(user, password))
                return Microsoft.AspNetCore.Identity.SignInResult.Failed;

            SignedInPrincipal = await ClaimsFactory.CreateAsync(user);
            return Microsoft.AspNetCore.Identity.SignInResult.Success;
        }

        public override Task SignOutAsync() => Task.CompletedTask;
    }

    private sealed class RoleClaimsPrincipalFactory(UserManager<ApplicationUser> userManager)
        : IUserClaimsPrincipalFactory<ApplicationUser>
    {
        public async Task<ClaimsPrincipal> CreateAsync(ApplicationUser user)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id),
                new(ClaimTypes.Name, user.UserName ?? user.Email ?? string.Empty)
            };
            var roles = await userManager.GetRolesAsync(user);
            claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "Identity.Application"));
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
}
