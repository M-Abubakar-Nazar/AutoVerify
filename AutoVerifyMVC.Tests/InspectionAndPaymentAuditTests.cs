using System.Text;
using AutoVerifyMVC.Data;
using AutoVerifyMVC.Data.Repositories;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AutoVerifyMVC.Tests;

public sealed class InspectionAndPaymentAuditTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly string _tempRoot;

    public InspectionAndPaymentAuditTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _tempRoot = Path.Combine(Path.GetTempPath(), $"AutoVerifyAuditTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        _connection.Dispose();
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public async Task BuyerRequest_AppearsForCorrectSeller_AcceptAndReject_And3DayExpiryAllowsRetry()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAsync(db);
        var listing = SeedListing(db, "Available", engineCc: 1600, sellerId: "seller-1");
        var repo = new InquiryRepository(db);

        var inquiryId = await repo.CreateBuyerInspectionRequestAsync(new CarInquiry
        {
            CarListingId = listing.Id,
            BuyerId = "buyer-1",
            RequestType = "Buyer",
            Status = "AwaitingSellerDecision",
            InspectionFee = 5_000m,
            SellerDecisionDueAtUtc = DateTime.UtcNow.AddDays(3),
            CreatedAtUtc = DateTime.UtcNow
        });

        Assert.True(inquiryId > 0);
        Assert.True(await repo.HasActiveBuyerRequestAsync(listing.Id, "buyer-1"));

        // Wrong seller cannot decide
        Assert.False(await repo.DecideSellerRequestAsync(inquiryId, "seller-2", true));

        // Correct seller accepts -> AwaitingInspectorAssignment
        Assert.True(await repo.DecideSellerRequestAsync(inquiryId, "seller-1", true));
        var accepted = await db.CarInquiries.FindAsync(inquiryId);
        Assert.Equal("AwaitingInspectorAssignment", accepted!.Status);
        Assert.Equal("Approved", accepted.SellerDecision);
        Assert.NotNull(accepted.SellerDecisionAtUtc);

        // Simulate 3-day expiry on a second listing and verify retry is allowed
        var listing2 = SeedListing(db, "Available", engineCc: 1300, sellerId: "seller-1");
        var expiredId = await repo.CreateBuyerInspectionRequestAsync(new CarInquiry
        {
            CarListingId = listing2.Id,
            BuyerId = "buyer-1",
            RequestType = "Buyer",
            Status = "Expired",
            SellerDecision = "Expired",
            InspectionFee = 5_000m,
            SellerDecisionDueAtUtc = DateTime.UtcNow.AddDays(-1),
            CreatedAtUtc = DateTime.UtcNow.AddDays(-4)
        });
        Assert.True(expiredId > 0);
        Assert.False(await repo.HasActiveBuyerRequestAsync(listing2.Id, "buyer-1"));
        Assert.False(await repo.DecideSellerRequestAsync(expiredId, "seller-1", true));
    }

    [Fact]
    public async Task BuyerPayment_VisibleOnlyAfterInspectorAssignment_And100PercentFee()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAsync(db);
        var listing = SeedListing(db, "Available", engineCc: 1800, sellerId: "seller-1");
        var payments = CreatePaymentService(db);
        await payments.SeedPaymentMethodsAsync();
        await payments.SaveMethodConfigurationAsync("BankTransfer", "AutoVerify", "PK00AUTO0001", "Transfer exact amount", true, "admin-1");

        var inquiry = new CarInquiry
        {
            CarListingId = listing.Id,
            BuyerId = "buyer-1",
            RequestType = "Buyer",
            Status = "AwaitingInspectorAssignment",
            InspectionFee = 6_000m,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(inquiry);
        await db.SaveChangesAsync();

        var beforeAssign = await payments.GetSubmissionPageAsync("buyer-1", inquiry.Id, null);
        Assert.NotNull(beforeAssign);
        Assert.False(beforeAssign!.CanSubmit);

        var repo = new InquiryRepository(db);
        Assert.True(await repo.AssignInspectorAsync(inquiry.Id, "inspector-1", DateTime.UtcNow.AddDays(2)));

        var afterAssign = await payments.GetSubmissionPageAsync("buyer-1", inquiry.Id, null);
        Assert.NotNull(afterAssign);
        Assert.True(afterAssign!.CanSubmit);
        Assert.Equal(6_000m, afterAssign.Amount);
    }

    [Fact]
    public async Task SellerInspection_85PercentAmount_UploadRejectResubmitAndApprove()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAsync(db);
        var listing = SeedListing(db, "Available", engineCc: 2500, sellerId: "seller-1"); // 7,000 fee -> 5,950 (85%)
        var payments = CreatePaymentService(db);
        await payments.SeedPaymentMethodsAsync();

        // Disabled method is hidden
        Assert.Empty(await payments.GetConfiguredMethodsAsync());
        await payments.SaveMethodConfigurationAsync("JazzCash", "AutoVerify", "03000000000", "Send to JazzCash", true, "admin-1");
        Assert.Single(await payments.GetConfiguredMethodsAsync());

        var quote = InspectionFeeCalculator.Calculate(listing);
        var inquiry = new CarInquiry
        {
            CarListingId = listing.Id,
            BuyerId = "seller-1",
            RequestType = "Seller",
            Status = "AwaitingSellerPayment",
            InspectionFee = quote.Fee,
            CompanyConcession = quote.CompanyConcession,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(inquiry);
        await db.SaveChangesAsync();

        var page = await payments.GetSubmissionPageAsync("seller-1", inquiry.Id, null);
        Assert.NotNull(page);
        Assert.True(page!.CanSubmit);
        Assert.Equal(5_100m, page.Amount);

        var submit1 = await payments.SubmitAsync("seller-1", new PaymentSubmissionInputModel
        {
            CarInquiryId = inquiry.Id,
            PaymentMethodCode = "JazzCash",
            TransactionReference = "JC-1001",
            Receipt = CreatePngFile("receipt1.png")
        });
        Assert.True(submit1.Succeeded);

        // Reject without reason fails
        var badReject = await payments.ReviewAsync(submit1.PaymentId!.Value, false, "   ", "admin-1");
        Assert.False(badReject.Succeeded);

        // Reject with reason allows resubmission
        var reject = await payments.ReviewAsync(submit1.PaymentId!.Value, false, "Blurry receipt", "admin-1");
        Assert.True(reject.Succeeded);

        var submit2 = await payments.SubmitAsync("seller-1", new PaymentSubmissionInputModel
        {
            CarInquiryId = inquiry.Id,
            PaymentMethodCode = "JazzCash",
            TransactionReference = "JC-1002",
            Receipt = CreatePngFile("receipt2.png")
        });
        Assert.True(submit2.Succeeded);

        var approve = await payments.ReviewAsync(submit2.PaymentId!.Value, true, null, "admin-1");
        Assert.True(approve.Succeeded);

        var updatedInquiry = await db.CarInquiries.FindAsync(inquiry.Id);
        Assert.Equal("AwaitingInspectorAssignment", updatedInquiry!.Status);
    }

    [Fact]
    public void PublicListingRanking_PreservesPriorityOrderAndAvailableFilter()
    {
        var sql = CarRepository.BuildPublicListingsSql("newest");
        Assert.Contains("WHERE c.Status = N'Available'", sql);
        Assert.Contains(PublicListingRanking.PriorityOrderExpression, sql);
        Assert.Contains("c.CreatedAtUtc DESC", sql);
    }

    private async Task<ApplicationDbContext> CreateDbAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
        var db = new TestAuditDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return db;
    }

    private static async Task SeedUsersAsync(ApplicationDbContext db)
    {
        db.Users.AddRange(
            new ApplicationUser { Id = "buyer-1", UserName = "b1@test.local", Email = "b1@test.local", FullName = "Buyer One" },
            new ApplicationUser { Id = "seller-1", UserName = "s1@test.local", Email = "s1@test.local", FullName = "Seller One" },
            new ApplicationUser { Id = "seller-2", UserName = "s2@test.local", Email = "s2@test.local", FullName = "Seller Two" },
            new ApplicationUser { Id = "inspector-1", UserName = "i1@test.local", Email = "i1@test.local", FullName = "Inspector One" },
            new ApplicationUser { Id = "admin-1", UserName = "a1@test.local", Email = "a1@test.local", FullName = "Admin One" });
        await db.SaveChangesAsync();
    }

    private static CarListing SeedListing(ApplicationDbContext db, string status, int engineCc, string sellerId)
    {
        var listing = new CarListing
        {
            SeedKey = $"audit-{Guid.NewGuid():N}",
            Make = "Toyota", Model = "Corolla", Trim = "Altis",
            ModelYear = 2022, Price = 5_000_000m, MileageKm = 25_000,
            EngineCapacityCc = engineCc, Location = "Lahore", BodyType = "Sedan",
            Engine = "1.6L", Transmission = "Automatic", FuelType = "Petrol",
            Description = "Audit test vehicle", Status = status, SellerId = sellerId,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.CarListings.Add(listing);
        db.SaveChanges();
        return listing;
    }

    private PaymentVerificationService CreatePaymentService(ApplicationDbContext db) => new(
        db,
        new TestWebHostEnvironment(_tempRoot),
        new NoopNotificationService(),
        new NoopAuditService(),
        CreateUserManager(),
        NullLogger<PaymentVerificationService>.Instance);

    private static IFormFile CreatePngFile(string fileName)
    {
        byte[] bytes = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0];
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, bytes.Length, "Receipt", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
    }

    private static UserManager<ApplicationUser> CreateUserManager() => new(
        new FakeUserStore(),
        Options.Create(new IdentityOptions()),
        new PasswordHasher<ApplicationUser>(),
        [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
        null!, NullLogger<UserManager<ApplicationUser>>.Instance);

    private sealed class TestAuditDbContext(DbContextOptions<ApplicationDbContext> options) : ApplicationDbContext(options)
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

    private sealed class TestWebHostEnvironment(string root) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "AutoVerifyMVC";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class NoopNotificationService : INotificationService
    {
        public Task SendAsync(string recipientId, string eventType, string message, string? relatedEntity = null, int? relatedEntityId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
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
