using System.Security.Claims;
using AutoVerifyMVC.Controllers;
using AutoVerifyMVC.Data;
using AutoVerifyMVC.Data.Repositories;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AutoVerifyMVC.Tests;

public sealed class P2WorkflowTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly string _tempRoot;

    public P2WorkflowTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _tempRoot = Path.Combine(Path.GetTempPath(), $"AutoVerifyP2Tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        _connection.Dispose();
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Theory]
    [InlineData("Sold")]
    [InlineData("Reserved")]
    [InlineData("Unavailable")]
    public async Task VehicleDetails_exposes_published_reports_for_historical_statuses_to_authenticated_users_only(string status)
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAsync(db);
        var listing = SeedListing(db, status, engineCc: 1_800);
        var inquiry = new CarInquiry
        {
            CarListingId = listing.Id, BuyerId = "buyer-1", InspectorId = "inspector-1",
            RequestType = "Buyer", Status = "Completed", InspectionFee = 5_000m, CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(inquiry);
        await db.SaveChangesAsync();

        db.InspectionReports.AddRange(
            CreateReport(inquiry.Id, "inspector-1", version: 1, status: "Published"),
            CreateReport(inquiry.Id, "inspector-1", version: 2, status: "Restricted"));
        await db.SaveChangesAsync();

        var authController = CreateHomeController(db, authenticated: true, role: "Buyer", userId: "buyer-2");
        var authResult = Assert.IsType<ViewResult>(await authController.VehicleDetails(listing.Id, CancellationToken.None));
        var authModel = Assert.IsType<VehicleDetailsViewModel>(authResult.Model);
        Assert.True(authModel.CanViewReports);
        var visibleReport = Assert.Single(authModel.PublishedReports);
        Assert.Equal("Published", visibleReport.Status);
        Assert.Null(authModel.EstimatedInspectionFee);

        var guestController = CreateHomeController(db, authenticated: false, role: null, userId: null);
        var guestResult = Assert.IsType<ViewResult>(await guestController.VehicleDetails(listing.Id, CancellationToken.None));
        var guestModel = Assert.IsType<VehicleDetailsViewModel>(guestResult.Model);
        Assert.False(guestModel.CanViewReports);
        Assert.Empty(guestModel.PublishedReports);
    }

    [Fact]
    public async Task VehicleDetails_returns_not_found_for_removed_vehicle_and_calculates_fee_for_available_vehicle()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAsync(db);
        var removed = SeedListing(db, "Removed", engineCc: 1_800);
        var available = SeedListing(db, "Available", engineCc: 1_800);

        var controller = CreateHomeController(db, authenticated: true, role: "Buyer", userId: "buyer-1");
        Assert.IsType<NotFoundResult>(await controller.VehicleDetails(removed.Id, CancellationToken.None));

        var result = Assert.IsType<ViewResult>(await controller.VehicleDetails(available.Id, CancellationToken.None));
        var model = Assert.IsType<VehicleDetailsViewModel>(result.Model);
        Assert.Equal(5_000m, model.EstimatedInspectionFee);
        Assert.False(model.HasActiveBuyerRequest);
    }

    [Theory]
    [InlineData(null, "c.CreatedAtUtc DESC, c.Id")]
    [InlineData("price-asc", "c.Price ASC, c.CreatedAtUtc DESC, c.Id")]
    [InlineData("price-desc", "c.Price DESC, c.CreatedAtUtc DESC, c.Id")]
    [InlineData("year-desc", "c.ModelYear DESC, c.CreatedAtUtc DESC, c.Id")]
    [InlineData("mileage-asc", "c.MileageKm ASC, c.CreatedAtUtc DESC, c.Id")]
    [InlineData("invalid; DROP TABLE CarListings;--", "c.CreatedAtUtc DESC, c.Id")]
    public void Public_query_adds_body_type_4x4_filters_and_safe_secondary_sort_after_priority(string? sortBy, string expectedSecondary)
    {
        var sql = CarRepository.BuildPublicListingsSql(sortBy);

        Assert.Contains("(@BodyType IS NULL OR c.BodyType = @BodyType)", sql);
        Assert.Contains("(@IsFourWheelDrive IS NULL OR c.IsFourWheelDrive = @IsFourWheelDrive)", sql);
        Assert.Contains($"ORDER BY {PublicListingRanking.PriorityOrderExpression}, {expectedSecondary}", sql);
    }

    [Fact]
    public async Task Admin_restricting_published_report_requires_reason_audits_and_blocks_image_access()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAsync(db);
        var listing = SeedListing(db, "Available", engineCc: 1_500);
        var inquiry = new CarInquiry
        {
            CarListingId = listing.Id, BuyerId = "buyer-1", InspectorId = "inspector-1",
            RequestType = "Buyer", Status = "Completed", InspectionFee = 5_000m, CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(inquiry);
        await db.SaveChangesAsync();

        var report = CreateReport(inquiry.Id, "inspector-1", version: 1, status: "Published");
        report.Images.Add(new InspectionReportImage { Component = "Engine", Path = "1/engine.png" });
        db.InspectionReports.Add(report);
        await db.SaveChangesAsync();

        var notifications = new RecordingNotificationService();
        var audits = new RecordingAuditService();
        var service = CreateReportService(db, notifications, audits);

        Assert.False((await service.RestrictPublishedAsync(report.Id, "admin-1", "   ")).Succeeded);
        Assert.False((await service.RestrictPublishedAsync(report.Id, "admin-1", new string('x', 501))).Succeeded);

        var restrict = await service.RestrictPublishedAsync(report.Id, "admin-1", "Incorrect VIN noted");
        Assert.True(restrict.Succeeded);

        var updated = await db.InspectionReports.FindAsync(report.Id);
        Assert.Equal("Restricted", updated!.Status);
        Assert.Equal("Incorrect VIN noted", updated.ReviewNotes);
        Assert.Equal("admin-1", updated.ReviewedById);
        Assert.Contains(audits.Events, e => e.EventType == "InspectionReportRestricted" && e.Details == "Incorrect VIN noted");
        Assert.Equal(3, notifications.Sent.Count);

        // Cannot restrict again once already Restricted.
        Assert.False((await service.RestrictPublishedAsync(report.Id, "admin-1", "Duplicate")).Succeeded);

        // Restricted report image is forbidden for ordinary authenticated buyers.
        var imageId = await db.InspectionReportImages.Select(i => i.Id).FirstAsync();
        var imageController = new InspectionReportsController(
            db, new TestHostEnvironment(_tempRoot), new StubAuthorizationService(false))
        {
            ControllerContext = CreateContext("buyer-2", "Buyer")
        };
        Assert.IsType<ForbidResult>(await imageController.Image(imageId, CancellationToken.None));
    }

    [Fact]
    public async Task Manual_promotion_reminder_sends_once_within_two_days_and_blocks_duplicates_or_early_triggers()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAsync(db);
        var listing = SeedListing(db, "Available", engineCc: 1_500);
        var now = DateTime.UtcNow;

        var tooEarly = new ListingPromotion
        {
            CarListingId = listing.Id, SellerId = "seller-1", Fee = 1_000m,
            Status = "Active", StartsAtUtc = now.AddDays(-10), EndsAtUtc = now.AddDays(5), CreatedAtUtc = now.AddDays(-10)
        };
        var dueSoon = new ListingPromotion
        {
            CarListingId = listing.Id, SellerId = "seller-1", Fee = 1_000m,
            Status = "Active", StartsAtUtc = now.AddDays(-44), EndsAtUtc = now.AddDays(1), CreatedAtUtc = now.AddDays(-44)
        };
        var expired = new ListingPromotion
        {
            CarListingId = listing.Id, SellerId = "seller-1", Fee = 1_000m,
            Status = "Active", StartsAtUtc = now.AddDays(-46), EndsAtUtc = now.AddHours(-1), CreatedAtUtc = now.AddDays(-46)
        };
        db.ListingPromotions.AddRange(tooEarly, dueSoon, expired);
        await db.SaveChangesAsync();

        var notifications = new RecordingNotificationService();
        var audits = new RecordingAuditService();
        var service = new ListingPromotionService(db, notifications, audits);

        Assert.False((await service.SendExpiryReminderAsync(tooEarly.Id, "admin-1")).Succeeded);
        Assert.False((await service.SendExpiryReminderAsync(expired.Id, "admin-1")).Succeeded);

        var first = await service.SendExpiryReminderAsync(dueSoon.Id, "admin-1");
        Assert.True(first.Succeeded);
        Assert.Single(notifications.Sent);
        Assert.Contains(audits.Events, e => e.EventType == "PromotionExpiryReminderManual");

        var duplicate = await service.SendExpiryReminderAsync(dueSoon.Id, "admin-1");
        Assert.False(duplicate.Succeeded);
        Assert.Single(notifications.Sent);
    }

    private async Task<TestApplicationDbContext> CreateDbAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;
        var db = new TestApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private static async Task SeedUsersAsync(ApplicationDbContext db)
    {
        foreach (var id in new[] { "buyer-1", "buyer-2", "seller-1", "inspector-1", "admin-1" })
        {
            db.Users.Add(new ApplicationUser
            {
                Id = id, UserName = $"{id}@test.local", NormalizedUserName = $"{id}@TEST.LOCAL",
                Email = $"{id}@test.local", NormalizedEmail = $"{id}@TEST.LOCAL", FullName = id
            });
        }
        await db.SaveChangesAsync();
    }

    private static CarListing SeedListing(ApplicationDbContext db, string status, int engineCc)
    {
        var listing = new CarListing
        {
            SeedKey = $"p2-{Guid.NewGuid():N}",
            Make = "Honda", Model = "Civic", Trim = "RS", ModelYear = 2022,
            Price = 7_500_000m, MileageKm = 25_000, EngineCapacityCc = engineCc,
            Engine = "1.5L Turbo", Transmission = "Automatic", FuelType = "Petrol",
            Location = "Islamabad", BodyType = "Sedan", Description = "Test",
            Status = status, SellerId = "seller-1", CreatedAtUtc = DateTime.UtcNow
        };
        db.CarListings.Add(listing);
        db.SaveChanges();
        return listing;
    }

    private static InspectionReport CreateReport(int inquiryId, string inspectorId, int version, string status) => new()
    {
        CarInquiryId = inquiryId, InspectorId = inspectorId, Version = version, Status = status,
        OverallRating = "Good", EngineCondition = "Good", TransmissionCondition = "Good",
        BrakesCondition = "Good", SuspensionCondition = "Good", TyresCondition = "Good",
        ExteriorCondition = "Good", InteriorCondition = "Good", ElectricalCondition = "Good",
        LightsCondition = "Good", InspectionDateUtc = DateTime.UtcNow, SubmittedAtUtc = DateTime.UtcNow
    };

    private static HomeController CreateHomeController(
        ApplicationDbContext db, bool authenticated, string? role, string? userId)
    {
        var identity = authenticated
            ? new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, userId!),
                new Claim(ClaimTypes.Role, role!)
            ], "TestAuth")
            : new ClaimsIdentity();
        return new HomeController(null!, db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            }
        };
    }

    private static ControllerContext CreateContext(string userId, string role) => new()
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, role)
            ], "TestAuth"))
        }
    };

    private static InspectionReportService CreateReportService(
        ApplicationDbContext db, INotificationService notifications, ISecurityAuditService audits)
    {
        var userManager = new UserManager<ApplicationUser>(
            new Microsoft.AspNetCore.Identity.EntityFrameworkCore.UserStore<ApplicationUser>(db),
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            [], [], new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);
        return new InspectionReportService(db, userManager, notifications, audits);
    }

    private sealed class TestApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : ApplicationDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            foreach (var entityType in builder.Model.GetEntityTypes())
            {
                var rowVersion = entityType.FindProperty("RowVersion");
                if (rowVersion is not null)
                {
                    rowVersion.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
                    rowVersion.SetDefaultValue(Array.Empty<byte>());
                }
            }
        }
    }

    private sealed class RecordingNotificationService : INotificationService
    {
        public List<(string RecipientId, string EventType, string Message)> Sent { get; } = [];
        public Task SendAsync(string recipientId, string eventType, string message,
            string? relatedEntity = null, int? relatedEntityId = null,
            CancellationToken cancellationToken = default)
        {
            Sent.Add((recipientId, eventType, message));
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingAuditService : ISecurityAuditService
    {
        public List<(string EventType, string? Details)> Events { get; } = [];
        public Task RecordAsync(string eventType, string outcome, string? actorId = null,
            string? entityType = null, string? entityId = null, string? details = null,
            string? clientAddress = null, CancellationToken cancellationToken = default)
        {
            Events.Add((eventType, details));
            return Task.CompletedTask;
        }
    }

    private sealed class TestHostEnvironment(string root) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "AutoVerifyMVC.Tests";
        public string WebRootPath { get; set; } = root;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class StubAuthorizationService(bool succeed) : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements) =>
            Task.FromResult(succeed ? AuthorizationResult.Success() : AuthorizationResult.Failed());

        public Task<AuthorizationResult> AuthorizeAsync(
            ClaimsPrincipal user, object? resource, string policyName) =>
            Task.FromResult(succeed ? AuthorizationResult.Success() : AuthorizationResult.Failed());
    }
}
