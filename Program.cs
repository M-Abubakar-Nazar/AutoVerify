using AutoVerifyMVC.Data;
using AutoVerifyMVC.Data.Repositories;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Hubs;
using AutoVerifyMVC.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.HttpOverrides;

using System.Threading.RateLimiting;
using AutoVerifyMVC.Services;


var builder = WebApplication.CreateBuilder(args);

// Railway sets PORT; use it only when present so local runs keep launchSettings.json
var railwayPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(railwayPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{railwayPort}");
}

// Trust Railway's reverse proxy headers (X-Forwarded-Proto/For) so HTTPS and client IPs are correct
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// MVC
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddMemoryCache();
builder.Services.AddSignalR();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.IdleTimeout = TimeSpan.FromHours(8);
});
builder.Services.Configure<SmtpEmailOptions>(builder.Configuration.GetSection(SmtpEmailOptions.SectionName));
builder.Services.AddScoped<IAppEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<ISecurityAuditService, SecurityAuditService>();
builder.Services.AddScoped<IAuthorizationHandler, AdminMfaHandler>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, AuditAuthorizationResultHandler>();
builder.Services.AddAuthorizationBuilder().AddPolicy("AdminMfa", policy =>
    policy.AddRequirements(new AdminMfaRequirement()));
builder.Services.AddScoped<IPasswordValidator<ApplicationUser>, CommonPasswordValidator>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            "<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Too Many Requests - AutoVerify</title></head>" +
            "<body style=\"font-family:system-ui,sans-serif;max-width:560px;margin:4rem auto;padding:1.5rem;\">" +
            "<h1>Too many requests</h1><p>Please wait a few minutes before trying again.</p>" +
            "<p><a href=\"/Account/Login\">Return to Login</a> · <a href=\"/\">Go to Homepage</a></p></body></html>",
            token);
    };
    options.AddPolicy("auth-login", context => Partition(context, builder.Environment.IsDevelopment() ? 100 : 30, TimeSpan.FromMinutes(15)));
    options.AddPolicy("auth-register", context => Partition(context, 5, TimeSpan.FromHours(1)));
    options.AddPolicy("auth-email", context => Partition(context, 3, TimeSpan.FromHours(1)));
    options.AddPolicy("browse", context => Partition(context, 120, TimeSpan.FromMinutes(1)));
});
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<PaymentVerificationService>();
builder.Services.AddScoped<IListingPromotionService, ListingPromotionService>();
builder.Services.AddScoped<IManagedSaleService, ManagedSaleService>();
builder.Services.AddScoped<IInspectionReportService, InspectionReportService>();
builder.Services.AddScoped<IVehicleMessagingService, VehicleMessagingService>();
builder.Services.AddScoped<IInspectionRescheduleService, InspectionRescheduleService>();
builder.Services.AddScoped<IListingImageService, ListingImageService>();
builder.Services.AddHostedService<PromotionExpiryService>();
builder.Services.AddHostedService<InspectionRequestExpiryService>();
builder.Services.AddHostedService<ManagedSaleTimelineService>();

builder.Services.AddScoped<ICarRepository, CarRepository>();
builder.Services.AddScoped<IInquiryRepository, InquiryRepository>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();
builder.Services.AddScoped<IAdminRepository, AdminRepository>();

// MySQL Database (Railway)
// SQL Server Database
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// ASP.NET Core Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = false;
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// Suspend actions invalidate existing sign-in cookies on the next request.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.Zero);
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
    options.TokenLifespan = TimeSpan.FromHours(3));

if (!builder.Environment.IsDevelopment())
{
    var allowedHosts = builder.Configuration["AllowedHosts"];
    if (string.IsNullOrWhiteSpace(allowedHosts) || allowedHosts.Contains('*'))
        throw new InvalidOperationException("Configure an explicit AllowedHosts value before running outside Development.");
    var productionConnection = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(productionConnection)
        || productionConnection.Contains("(localdb)", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Configure a production database connection through secure configuration; LocalDB is development-only.");
    var publicBaseUrl = builder.Configuration["Email:PublicBaseUrl"];
    if (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var publicOrigin)
        || publicOrigin.Scheme != Uri.UriSchemeHttps || publicOrigin.AbsolutePath != "/"
        || !string.IsNullOrEmpty(publicOrigin.Query) || !string.IsNullOrEmpty(publicOrigin.Fragment)
        || !string.IsNullOrEmpty(publicOrigin.UserInfo))
        throw new InvalidOperationException("Configure Email:PublicBaseUrl as the trusted HTTPS origin before running outside Development.");
    builder.Services.AddOptions<SmtpEmailOptions>()
        .Bind(builder.Configuration.GetSection(SmtpEmailOptions.SectionName))
        .Validate(settings => !string.IsNullOrWhiteSpace(settings.Host)
            && !string.IsNullOrWhiteSpace(settings.FromAddress)
            && settings.Port is > 0 and <= 65535 && settings.UseSsl
            && (string.IsNullOrWhiteSpace(settings.Username) == string.IsNullOrWhiteSpace(settings.Password)),
            "Production SMTP host, sender, port and matching credentials must be configured.")
        .ValidateOnStart();
}

var app = builder.Build();


using (var scope = app.Services.CreateScope())
{
    // Create the database and apply pending migrations before seeding, so a fresh server can start
    await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    await IdentitySeeder.SeedRolesAsync(scope.ServiceProvider);
    await IdentitySeeder.SeedBootstrapAdministratorAsync(scope.ServiceProvider, app.Configuration);
    await CarDataSeeder.SeedAsync(scope.ServiceProvider);
    await scope.ServiceProvider.GetRequiredService<PaymentVerificationService>().SeedPaymentMethodsAsync();
}


// Middleware
// Must run first so HTTPS and client IP detection work behind Railway's proxy
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");

app.Use(async (context, next) =>
{
    var nonce = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(18));
    context.Items["CspNonce"] = nonce;
    context.Response.OnStarting(() =>
    {
        var headers = context.Response.Headers;
        headers["Content-Security-Policy"] = $"default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'self'; form-action 'self'; script-src 'self' 'nonce-{nonce}' https://cdn.jsdelivr.net; style-src 'self' 'nonce-{nonce}' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self' ws: wss:" + (app.Environment.IsDevelopment() ? string.Empty : "; upgrade-insecure-requests");
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "SAMEORIGIN";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        return Task.CompletedTask;
    });
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapHub<NotificationHub>("/hubs/notifications");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

static RateLimitPartition<string> Partition(HttpContext context, int permitLimit, TimeSpan window)
{
    var partition = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = permitLimit,
        Window = window,
        QueueLimit = 0,
        AutoReplenishment = true
    });
}