using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AutoVerifyMVC.Tests;

public sealed class ManagedSaleDay28Tests : IDisposable
{
    private readonly SqliteConnection _connection;

    public ManagedSaleDay28Tests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Day28Reminder_SentOnceAtDay28_AndNotDuplicated()
    {
        var notifications = new RecordingNotificationService();
        using var provider = BuildServiceProvider(notifications);
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var caseId = await SeedActiveCaseAsync(provider, start, "Available");
        var timeline = new ManagedSaleTimelineService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ManagedSaleTimelineService>.Instance);

        await timeline.ProcessAsync(start.AddDays(27));
        Assert.Empty(notifications.Sent);

        await timeline.ProcessAsync(start.AddDays(28));
        await timeline.ProcessAsync(start.AddDays(29));

        Assert.Single(notifications.Sent);
        Assert.Equal("ManagedSaleDay28Reminder", notifications.Sent[0].Type);
        Assert.Equal(caseId, notifications.Sent[0].EntityId);

        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reminderCount = await db.ManagedSaleActivities.CountAsync(
            a => a.ManagedSaleCaseId == caseId && a.EventType == "Day28ExtensionReminderSent");
        Assert.Equal(1, reminderCount);
    }

    [Fact]
    public async Task Day28Reminder_NotSent_WhenVehicleSoldDuringInitial30Days()
    {
        var notifications = new RecordingNotificationService();
        using var provider = BuildServiceProvider(notifications);
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var caseId = await SeedActiveCaseAsync(provider, start, "Sold", caseStatus: "Sold");
        var timeline = new ManagedSaleTimelineService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ManagedSaleTimelineService>.Instance);

        await timeline.ProcessAsync(start.AddDays(28));
        await timeline.ProcessAsync(start.AddDays(31));

        Assert.Empty(notifications.Sent);
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var item = await db.ManagedSaleCases.FindAsync(caseId);
        Assert.Equal("Sold", item!.Status);
        Assert.Null(item.FreeExtensionStartedAtUtc);
    }

    [Fact]
    public async Task RespondToExtension_AcceptWithinWindow_Activates15DaysAtDay30_AndEndsAtDay45()
    {
        var notifications = new RecordingNotificationService();
        using var provider = BuildServiceProvider(notifications);
        var start = DateTime.UtcNow.AddDays(-28).AddHours(-1);
        var caseId = await SeedActiveCaseAsync(provider, start, "Available");

        using (var scope = provider.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IManagedSaleService>();
            var accept = await service.RespondToExtensionAsync(caseId, "seller-1", true);
            Assert.True(accept.Succeeded);

            var duplicate = await service.RespondToExtensionAsync(caseId, "seller-1", false);
            Assert.False(duplicate.Succeeded);
        }

        var timeline = new ManagedSaleTimelineService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ManagedSaleTimelineService>.Instance);

        await timeline.ProcessAsync(start.AddDays(30));
        await timeline.ProcessAsync(start.AddDays(31));

        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var item = await db.ManagedSaleCases.Include(c => c.Activities).FirstAsync(c => c.Id == caseId);
            Assert.Equal("ExtendedFreePeriod", item.Status);
            Assert.Equal(start.AddDays(30), item.FreeExtensionStartedAtUtc);
            Assert.Equal(start.AddDays(45), item.MandateEndsAtUtc);
            Assert.Equal(1, item.Activities.Count(a => a.EventType == "FreeExtensionStarted"));
        }

        await timeline.ProcessAsync(start.AddDays(45));

        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var item = await db.ManagedSaleCases.FindAsync(caseId);
            Assert.Equal("Unsold", item!.Status);
            Assert.Equal("CompanyBearsInspectionExpense", item.SettlementStatus);
            Assert.Equal(start.AddDays(45), item.MandateEndsAtUtc);
        }
    }

    [Fact]
    public async Task RespondToExtension_DeclineWithinWindow_EndsAtDay30WithoutExtension()
    {
        var notifications = new RecordingNotificationService();
        using var provider = BuildServiceProvider(notifications);
        var start = DateTime.UtcNow.AddDays(-28).AddHours(-1);
        var caseId = await SeedActiveCaseAsync(provider, start, "Available");

        using (var scope = provider.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IManagedSaleService>();
            var decline = await service.RespondToExtensionAsync(caseId, "seller-1", false);
            Assert.True(decline.Succeeded);
        }

        var timeline = new ManagedSaleTimelineService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ManagedSaleTimelineService>.Instance);

        await timeline.ProcessAsync(start.AddDays(30));

        using var scope2 = provider.CreateScope();
        var db = scope2.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var item = await db.ManagedSaleCases.FindAsync(caseId);
        Assert.Equal("Unsold", item!.Status);
        Assert.Null(item.FreeExtensionStartedAtUtc);
        Assert.Equal(start.AddDays(30), item.MandateEndsAtUtc);
        Assert.Equal("CompanyBearsInspectionExpense", item.SettlementStatus);
    }

    [Fact]
    public async Task RespondToExtension_RejectsBeforeDay28_AndAfterDay30Deadline()
    {
        var notifications = new RecordingNotificationService();
        using var provider = BuildServiceProvider(notifications);
        var tooEarlyId = await SeedActiveCaseAsync(provider, DateTime.UtcNow.AddDays(-10), "Available");
        var expiredId = await SeedActiveCaseAsync(provider, DateTime.UtcNow.AddDays(-31), "Available");

        using var scope = provider.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IManagedSaleService>();

        var early = await service.RespondToExtensionAsync(tooEarlyId, "seller-1", true);
        Assert.False(early.Succeeded);

        var late = await service.RespondToExtensionAsync(expiredId, "seller-1", true);
        Assert.False(late.Succeeded);
    }

    private ServiceProvider BuildServiceProvider(RecordingNotificationService notifications)
    {
        var services = new ServiceCollection();
        var dbOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
        services.AddSingleton(dbOptions);
        services.AddScoped<ApplicationDbContext, TestSqliteDbContext>();
        services.AddSingleton<INotificationService>(notifications);
        services.AddScoped<IManagedSaleService, ManagedSaleService>();
        services.AddScoped(_ => CreateUserManager());
        var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Database.EnsureCreated();
        db.Users.Add(new ApplicationUser { Id = "seller-1", UserName = "seller@test.local", Email = "seller@test.local", FullName = "Seller One" });
        db.SaveChanges();
        return provider;
    }

    private static async Task<int> SeedActiveCaseAsync(
        ServiceProvider provider, DateTime marketingStartedUtc, string listingStatus, string caseStatus = "ActiveMarketing")
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var listing = new CarListing
        {
            SeedKey = $"ms-{Guid.NewGuid():N}",
            Make = "Toyota", Model = "Corolla", Trim = "Altis",
            ModelYear = 2022, Price = 5_000_000m, MileageKm = 20_000,
            EngineCapacityCc = 1_600, Location = "Lahore", BodyType = "Sedan",
            Engine = "1.6L", Transmission = "Automatic", FuelType = "Petrol",
            Description = "Test vehicle", Status = listingStatus, SellerId = "seller-1",
            CreatedAtUtc = marketingStartedUtc.AddDays(-2)
        };
        db.CarListings.Add(listing);
        await db.SaveChangesAsync();

        var managedCase = new ManagedSaleCase
        {
            RowVersion = [1],
            CarListingId = listing.Id,
            SellerId = "seller-1",
            Status = caseStatus,
            AgreementAcceptedAtUtc = marketingStartedUtc.AddDays(-2),
            CreatedAtUtc = marketingStartedUtc.AddDays(-2),
            MarketingStartedAtUtc = marketingStartedUtc,
            MandateEndsAtUtc = marketingStartedUtc.AddDays(30),
            InspectionExpense = 5_000m
        };
        db.ManagedSaleCases.Add(managedCase);
        await db.SaveChangesAsync();
        return managedCase.Id;
    }

    private static UserManager<ApplicationUser> CreateUserManager() => new(
        new FakeUserStore(),
        Options.Create(new IdentityOptions()),
        new PasswordHasher<ApplicationUser>(),
        [],
        [],
        new UpperInvariantLookupNormalizer(),
        new IdentityErrorDescriber(),
        null!,
        NullLogger<UserManager<ApplicationUser>>.Instance);

    private sealed class RecordingNotificationService : INotificationService
    {
        public List<(string UserId, string Type, string Message, string? EntityType, int? EntityId)> Sent { get; } = [];

        public Task SendAsync(string userId, string type, string message, string? entityType = null, int? entityId = null, CancellationToken cancellationToken = default)
        {
            Sent.Add((userId, type, message, entityType, entityId));
            return Task.CompletedTask;
        }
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

    private sealed class TestSqliteDbContext(DbContextOptions<ApplicationDbContext> options)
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
