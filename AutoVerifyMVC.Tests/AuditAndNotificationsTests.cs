using System.Security.Claims;
using AutoVerifyMVC.Controllers;
using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AutoVerifyMVC.Tests;

public sealed class AuditAndNotificationsTests : IDisposable
{
    private readonly SqliteConnection _connection;

    public AuditAndNotificationsTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Notifications_index_returns_only_current_users_notifications_newest_first()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAsync(db);

        var now = DateTime.UtcNow;
        db.Notifications.AddRange(
            new AppNotification { RecipientId = "buyer-1", EventType = "Old", Message = "Older message", CreatedAtUtc = now.AddHours(-2) },
            new AppNotification { RecipientId = "buyer-1", EventType = "New", Message = "Newer message", CreatedAtUtc = now.AddMinutes(-5) },
            new AppNotification { RecipientId = "buyer-2", EventType = "Other", Message = "Private to buyer 2", CreatedAtUtc = now });
        await db.SaveChangesAsync();

        var controller = new NotificationsController(db)
        {
            ControllerContext = CreateContext("buyer-1", "Buyer")
        };

        var result = Assert.IsType<ViewResult>(await controller.Index(CancellationToken.None));
        var items = Assert.IsAssignableFrom<IReadOnlyList<AppNotification>>(result.Model);

        Assert.Equal(2, items.Count);
        Assert.Equal("New", items[0].EventType);
        Assert.Equal("Old", items[1].EventType);
        Assert.DoesNotContain(items, item => item.RecipientId == "buyer-2");
    }

    [Fact]
    public async Task Admin_audit_log_filters_by_event_type_and_outcome_and_orders_newest_first()
    {
        await using var db = await CreateDbAsync();
        var now = DateTime.UtcNow;

        db.SecurityAuditEvents.AddRange(
            new SecurityAuditEvent { EventType = "PaymentApproved", Outcome = "Succeeded", ActorId = "admin-1", RelatedType = "PaymentVerification", RelatedId = "1", CreatedAtUtc = now.AddMinutes(-10) },
            new SecurityAuditEvent { EventType = "PaymentRejected", Outcome = "Succeeded", ActorId = "admin-1", RelatedType = "PaymentVerification", RelatedId = "2", Details = "Blurry receipt", CreatedAtUtc = now.AddMinutes(-2) },
            new SecurityAuditEvent { EventType = "Login", Outcome = "Failed", RelatedType = "ApplicationUser", CreatedAtUtc = now.AddMinutes(-1) });
        await db.SaveChangesAsync();

        var controller = new DashboardController(
            null!, null!, null!, null!, db, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!)
        {
            ControllerContext = CreateContext("admin-1", "Administrator")
        };

        var allResult = Assert.IsType<ViewResult>(await controller.AuditLog(null, null, CancellationToken.None));
        var allEvents = Assert.IsAssignableFrom<IReadOnlyList<SecurityAuditEvent>>(allResult.Model);
        Assert.Equal(3, allEvents.Count);
        Assert.Equal("Login", allEvents[0].EventType);

        var filteredResult = Assert.IsType<ViewResult>(await controller.AuditLog("Payment", "Succeeded", CancellationToken.None));
        var filteredEvents = Assert.IsAssignableFrom<IReadOnlyList<SecurityAuditEvent>>(filteredResult.Model);
        Assert.Equal(2, filteredEvents.Count);
        Assert.Equal("PaymentRejected", filteredEvents[0].EventType);
        Assert.Equal("PaymentApproved", filteredEvents[1].EventType);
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
        foreach (var id in new[] { "buyer-1", "buyer-2" })
        {
            db.Users.Add(new ApplicationUser
            {
                Id = id, UserName = $"{id}@test.local", NormalizedUserName = $"{id}@TEST.LOCAL",
                Email = $"{id}@test.local", NormalizedEmail = $"{id}@TEST.LOCAL", FullName = id
            });
        }
        await db.SaveChangesAsync();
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
}
