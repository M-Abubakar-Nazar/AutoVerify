using System.ComponentModel.DataAnnotations;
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

public sealed class PaymentWorkflowTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly string _tempRoot;

    public PaymentWorkflowTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _tempRoot = Path.Combine(Path.GetTempPath(), $"AutoVerifyTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        _connection.Dispose();
        if (Directory.Exists(_tempRoot))
            Directory.Delete(_tempRoot, recursive: true);
    }

    [Fact]
    public void Disabled_payment_method_allows_blank_details_but_enabled_requires_all_fields()
    {
        var disabled = new PaymentMethodConfigurationInputModel
        {
            Code = PaymentMethodCodes.JazzCash,
            AccountTitle = "",
            AccountIdentifier = null,
            Instructions = "  ",
            IsEnabled = false
        };
        Assert.Empty(ValidateModel(disabled));

        var enabledMissing = new PaymentMethodConfigurationInputModel
        {
            Code = PaymentMethodCodes.JazzCash,
            AccountTitle = "",
            AccountIdentifier = "",
            Instructions = "",
            IsEnabled = true
        };
        var errors = ValidateModel(enabledMissing);
        Assert.Equal(3, errors.Count);
    }

    [Fact]
    public async Task SaveMethodConfiguration_saves_disabled_blank_method_and_rejects_enabling_blank()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAndMethodAsync(db, enabled: false);
        var service = CreatePaymentService(db);

        Assert.True(await service.SaveMethodConfigurationAsync(
            PaymentMethodCodes.JazzCash, "", "", "", enabled: false, "admin-1"));
        Assert.False(await service.SaveMethodConfigurationAsync(
            PaymentMethodCodes.JazzCash, "", "", "", enabled: true, "admin-1"));
    }

    [Fact]
    public async Task Submit_and_approve_buyer_inspection_unlocks_scheduled_state_and_records_full_fee()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAndMethodAsync(db, enabled: true);
        var listing = SeedListing(db, "seller-1");
        var inquiry = new CarInquiry
        {
            CarListingId = listing.Id,
            BuyerId = "buyer-1",
            RequestType = "Buyer",
            Status = "AwaitingPayment",
            InspectionFee = 5_000m,
            InspectorId = "inspector-1",
            AppointmentAtUtc = DateTime.UtcNow.AddDays(2),
            CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(inquiry);
        await db.SaveChangesAsync();

        var service = CreatePaymentService(db);
        var submit = await service.SubmitAsync("buyer-1", new PaymentSubmissionInputModel
        {
            CarInquiryId = inquiry.Id,
            PaymentMethodCode = PaymentMethodCodes.JazzCash,
            TransactionReference = "TXN-BUYER-100",
            Receipt = CreatePngFile("buyer.png")
        });
        Assert.True(submit.Succeeded);

        var duplicate = await service.SubmitAsync("buyer-1", new PaymentSubmissionInputModel
        {
            CarInquiryId = inquiry.Id,
            PaymentMethodCode = PaymentMethodCodes.JazzCash,
            TransactionReference = "TXN-BUYER-DUP",
            Receipt = CreatePngFile("dup.png")
        });
        Assert.False(duplicate.Succeeded);

        var review = await service.ReviewAsync(submit.PaymentId!.Value, approve: true, null, "admin-1");
        Assert.True(review.Succeeded);

        var updated = await db.CarInquiries.FindAsync(inquiry.Id);
        Assert.Equal("Scheduled", updated!.Status);
        Assert.NotNull(updated.PaidAtUtc);
        var payment = await db.InspectionPayments.SingleAsync(item => item.CarInquiryId == inquiry.Id);
        Assert.Equal(5_000m, payment.Amount);
        Assert.Equal("Successful", payment.Status);
    }

    [Fact]
    public async Task Submit_and_approve_seller_inspection_charges_85_percent_and_routes_to_assignment()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAndMethodAsync(db, enabled: true);
        var listing = SeedListing(db, "seller-1");
        var inquiry = new CarInquiry
        {
            CarListingId = listing.Id,
            BuyerId = "seller-1",
            RequestType = "Seller",
            Status = "AwaitingSellerPayment",
            InspectionFee = 6_000m,
            CompanyConcession = 900m,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(inquiry);
        await db.SaveChangesAsync();

        var service = CreatePaymentService(db);
        var submit = await service.SubmitAsync("seller-1", new PaymentSubmissionInputModel
        {
            CarInquiryId = inquiry.Id,
            PaymentMethodCode = PaymentMethodCodes.JazzCash,
            TransactionReference = "TXN-SELLER-85",
            Receipt = CreatePngFile("seller.png")
        });
        Assert.True(submit.Succeeded);

        var review = await service.ReviewAsync(submit.PaymentId!.Value, approve: true, null, "admin-1");
        Assert.True(review.Succeeded);

        var updated = await db.CarInquiries.FindAsync(inquiry.Id);
        Assert.Equal("AwaitingInspectorAssignment", updated!.Status);
        Assert.NotNull(updated.PaidAtUtc);
        var payment = await db.InspectionPayments.SingleAsync(item => item.CarInquiryId == inquiry.Id);
        Assert.Equal(5_100m, payment.Amount);
    }

    [Fact]
    public async Task Submit_reject_and_resubmit_promotion_payment_activates_45_days_after_approval()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAndMethodAsync(db, enabled: true);
        var listing = SeedListing(db, "seller-1");
        var promotion = new ListingPromotion
        {
            CarListingId = listing.Id,
            SellerId = "seller-1",
            Fee = 1_000m,
            Status = "PendingPayment",
            StartsAtUtc = DateTime.UtcNow,
            EndsAtUtc = DateTime.UtcNow.AddDays(45),
            CreatedAtUtc = DateTime.UtcNow
        };
        db.ListingPromotions.Add(promotion);
        await db.SaveChangesAsync();

        var service = CreatePaymentService(db);
        var first = await service.SubmitAsync("seller-1", new PaymentSubmissionInputModel
        {
            ListingPromotionId = promotion.Id,
            PaymentMethodCode = PaymentMethodCodes.JazzCash,
            TransactionReference = "PROMO-1",
            Receipt = CreatePngFile("promo1.png")
        });
        Assert.True(first.Succeeded);

        var badReject = await service.ReviewAsync(first.PaymentId!.Value, approve: false, "  ", "admin-1");
        Assert.False(badReject.Succeeded);

        var rejected = await service.ReviewAsync(first.PaymentId!.Value, approve: false, "Blurry receipt", "admin-1");
        Assert.True(rejected.Succeeded);

        var second = await service.SubmitAsync("seller-1", new PaymentSubmissionInputModel
        {
            ListingPromotionId = promotion.Id,
            PaymentMethodCode = PaymentMethodCodes.JazzCash,
            TransactionReference = "PROMO-2",
            Receipt = CreatePngFile("promo2.png")
        });
        Assert.True(second.Succeeded);

        var approved = await service.ReviewAsync(second.PaymentId!.Value, approve: true, null, "admin-1");
        Assert.True(approved.Succeeded);

        var updatedPromo = await db.ListingPromotions.FindAsync(promotion.Id);
        Assert.Equal("Active", updatedPromo!.Status);
        Assert.InRange((updatedPromo.EndsAtUtc - updatedPromo.StartsAtUtc).TotalDays, 44.99, 45.01);
        var promoPayment = await db.PromotionPayments.SingleAsync(item => item.ListingPromotionId == promotion.Id);
        Assert.Equal(1_000m, promoPayment.Amount);
        Assert.Equal("Successful", promoPayment.Status);
    }

    [Fact]
    public async Task Receipt_endpoint_enforces_strict_ownership_and_admin_mfa()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAndMethodAsync(db, enabled: true);
        var listing = SeedListing(db, "seller-1");
        var inquiry = new CarInquiry
        {
            CarListingId = listing.Id,
            BuyerId = "buyer-1",
            RequestType = "Buyer",
            Status = "AwaitingPayment",
            InspectionFee = 5_000m,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(inquiry);
        await db.SaveChangesAsync();

        var service = CreatePaymentService(db);
        var submit = await service.SubmitAsync("buyer-1", new PaymentSubmissionInputModel
        {
            CarInquiryId = inquiry.Id,
            PaymentMethodCode = PaymentMethodCodes.JazzCash,
            TransactionReference = "TXN-RECEIPT",
            Receipt = CreatePngFile("receipt.png")
        });
        var paymentId = submit.PaymentId!.Value;

        var ownerController = CreatePaymentsController(service, "buyer-1", "Buyer", mfaSucceeded: false);
        Assert.IsType<PhysicalFileResult>(await ownerController.Receipt(paymentId, CancellationToken.None));

        var otherBuyerController = CreatePaymentsController(service, "buyer-2", "Buyer", mfaSucceeded: false);
        Assert.IsType<NotFoundResult>(await otherBuyerController.Receipt(paymentId, CancellationToken.None));

        var adminNoMfaController = CreatePaymentsController(service, "admin-1", "Administrator", mfaSucceeded: false);
        Assert.IsType<ForbidResult>(await adminNoMfaController.Receipt(paymentId, CancellationToken.None));

        var adminMfaController = CreatePaymentsController(service, "admin-1", "Administrator", mfaSucceeded: true);
        Assert.IsType<PhysicalFileResult>(await adminMfaController.Receipt(paymentId, CancellationToken.None));
    }

    [Fact]
    public async Task Cancelling_buyer_seller_or_admin_inquiry_closes_pending_payment_verification()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAndMethodAsync(db, enabled: true);
        var listing = SeedListing(db, "seller-1");
        var service = CreatePaymentService(db);
        var inquiryRepo = new InquiryRepository(db);
        var adminRepo = new AdminRepository(db);

        // Buyer cancel
        var buyerInquiry = new CarInquiry
        {
            CarListingId = listing.Id, BuyerId = "buyer-1", RequestType = "Buyer",
            Status = "AwaitingPayment", InspectionFee = 5_000m, CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(buyerInquiry);
        await db.SaveChangesAsync();
        var buyerPay = await service.SubmitAsync("buyer-1", new PaymentSubmissionInputModel
        {
            CarInquiryId = buyerInquiry.Id, PaymentMethodCode = PaymentMethodCodes.JazzCash,
            TransactionReference = "TXN-C1", Receipt = CreatePngFile("c1.png")
        });
        Assert.True(await inquiryRepo.CancelBuyerInspectionAsync(buyerInquiry.Id, "buyer-1", "Changed mind"));
        Assert.Equal("Cancelled", (await db.PaymentVerifications.FindAsync(buyerPay.PaymentId!.Value))!.Status);
        Assert.False((await service.ReviewAsync(buyerPay.PaymentId!.Value, approve: true, null, "admin-1")).Succeeded);

        // Seller cancel
        var sellerInquiry = new CarInquiry
        {
            CarListingId = listing.Id, BuyerId = "seller-1", RequestType = "Seller",
            Status = "AwaitingSellerPayment", InspectionFee = 5_000m, CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(sellerInquiry);
        await db.SaveChangesAsync();
        var sellerPay = await service.SubmitAsync("seller-1", new PaymentSubmissionInputModel
        {
            CarInquiryId = sellerInquiry.Id, PaymentMethodCode = PaymentMethodCodes.JazzCash,
            TransactionReference = "TXN-C2", Receipt = CreatePngFile("c2.png")
        });
        Assert.True(await inquiryRepo.CancelSellerInspectionAsync(sellerInquiry.Id, "seller-1", "Sold elsewhere"));
        Assert.Equal("Cancelled", (await db.PaymentVerifications.FindAsync(sellerPay.PaymentId!.Value))!.Status);

        // Admin cancel records decision
        var adminInquiry = new CarInquiry
        {
            CarListingId = listing.Id, BuyerId = "buyer-2", RequestType = "Buyer",
            Status = "AwaitingPayment", InspectionFee = 5_000m, CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.Add(adminInquiry);
        await db.SaveChangesAsync();
        var adminPay = await service.SubmitAsync("buyer-2", new PaymentSubmissionInputModel
        {
            CarInquiryId = adminInquiry.Id, PaymentMethodCode = PaymentMethodCodes.JazzCash,
            TransactionReference = "TXN-C3", Receipt = CreatePngFile("c3.png")
        });
        Assert.True(await adminRepo.SetInquiryCancelledAsync(adminInquiry.Id, true, "admin-1", "Policy violation"));
        var cancelledVerification = await db.PaymentVerifications.Include(item => item.Decisions)
            .SingleAsync(item => item.Id == adminPay.PaymentId!.Value);
        Assert.Equal("Cancelled", cancelledVerification.Status);
        Assert.Contains(cancelledVerification.Decisions, d => d.Decision == "Cancelled" && d.AdministratorId == "admin-1");
    }

    [Fact]
    public void Reopen_never_routes_buyer_or_seller_inquiries_to_legacy_pending_status()
    {
        var now = DateTime.UtcNow;

        Assert.Equal("AwaitingSellerDecision", AdminRepository.DetermineReopenedStatus(new CarInquiry
        {
            RequestType = "Buyer", SellerDecision = null, SellerDecisionDueAtUtc = now.AddDays(1)
        }, now));
        Assert.Null(AdminRepository.DetermineReopenedStatus(new CarInquiry
        {
            RequestType = "Buyer", SellerDecision = null, SellerDecisionDueAtUtc = now.AddMinutes(-1)
        }, now));
        Assert.Equal("AwaitingInspectorAssignment", AdminRepository.DetermineReopenedStatus(new CarInquiry
        {
            RequestType = "Buyer", SellerDecision = "Approved", PaidAtUtc = null
        }, now));
        Assert.Equal("Scheduled", AdminRepository.DetermineReopenedStatus(new CarInquiry
        {
            RequestType = "Buyer", SellerDecision = "Approved", PaidAtUtc = now,
            InspectorId = "inspector-1", AppointmentAtUtc = now.AddDays(1)
        }, now));
        Assert.Equal("AwaitingSellerPayment", AdminRepository.DetermineReopenedStatus(new CarInquiry
        {
            RequestType = "Seller", PaidAtUtc = null
        }, now));
        Assert.Equal("AwaitingInspectorAssignment", AdminRepository.DetermineReopenedStatus(new CarInquiry
        {
            RequestType = "Seller", PaidAtUtc = now
        }, now));
        Assert.Equal("Pending", AdminRepository.DetermineReopenedStatus(new CarInquiry
        {
            RequestType = string.Empty
        }, now));
    }

    [Fact]
    public async Task ClaimInspection_blocks_buyer_and_seller_requests_even_if_marked_pending()
    {
        await using var db = await CreateDbAsync();
        await SeedUsersAndMethodAsync(db, enabled: true);
        var listing = SeedListing(db, "seller-1");
        var buyerPending = new CarInquiry
        {
            CarListingId = listing.Id, BuyerId = "buyer-1", RequestType = "Buyer",
            Status = "Pending", InspectionFee = 5_000m, CreatedAtUtc = DateTime.UtcNow
        };
        var sellerPending = new CarInquiry
        {
            CarListingId = listing.Id, BuyerId = "seller-1", RequestType = "Seller",
            Status = "Pending", InspectionFee = 5_000m, CreatedAtUtc = DateTime.UtcNow
        };
        db.CarInquiries.AddRange(buyerPending, sellerPending);
        await db.SaveChangesAsync();

        var repo = new InquiryRepository(db);
        Assert.False(await repo.ClaimInspectionAsync(buyerPending.Id, "inspector-1"));
        Assert.False(await repo.ClaimInspectionAsync(sellerPending.Id, "inspector-1"));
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

    private static async Task SeedUsersAndMethodAsync(ApplicationDbContext db, bool enabled)
    {
        foreach (var id in new[] { "buyer-1", "buyer-2", "seller-1", "inspector-1", "admin-1" })
        {
            db.Users.Add(new ApplicationUser
            {
                Id = id,
                UserName = $"{id}@test.local",
                NormalizedUserName = $"{id}@TEST.LOCAL",
                Email = $"{id}@test.local",
                NormalizedEmail = $"{id}@TEST.LOCAL",
                FullName = id
            });
        }
        db.PaymentMethodConfigurations.Add(new PaymentMethodConfiguration
        {
            Code = PaymentMethodCodes.JazzCash,
            DisplayName = "JazzCash",
            AccountTitle = enabled ? "AutoVerify Test" : "",
            AccountIdentifier = enabled ? "03000000000" : "",
            Instructions = enabled ? "Send exact amount and upload receipt." : "",
            IsEnabled = enabled
        });
        await db.SaveChangesAsync();
    }

    private static CarListing SeedListing(ApplicationDbContext db, string sellerId)
    {
        var listing = new CarListing
        {
            SeedKey = $"test-{Guid.NewGuid():N}",
            Make = "Toyota", Model = "Corolla", Trim = "GLi", ModelYear = 2020,
            Price = 3_500_000m, MileageKm = 40_000, EngineCapacityCc = 1_300,
            Engine = "1.3L", Transmission = "Manual", FuelType = "Petrol",
            Location = "Lahore", BodyType = "Sedan", Description = "Test listing",
            Status = "Available", SellerId = sellerId, CreatedAtUtc = DateTime.UtcNow
        };
        db.CarListings.Add(listing);
        db.SaveChanges();
        return listing;
    }

    private PaymentVerificationService CreatePaymentService(ApplicationDbContext db)
    {
        var userManager = new UserManager<ApplicationUser>(
            new Microsoft.AspNetCore.Identity.EntityFrameworkCore.UserStore<ApplicationUser>(db),
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            [], [], new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, NullLogger<UserManager<ApplicationUser>>.Instance);

        return new PaymentVerificationService(
            db,
            new TestHostEnvironment(_tempRoot),
            new NoOpNotificationService(),
            new NoOpAuditService(),
            userManager,
            NullLogger<PaymentVerificationService>.Instance);
    }

    private PaymentsController CreatePaymentsController(
        PaymentVerificationService service, string userId, string role, bool mfaSucceeded)
    {
        var controller = new PaymentsController(
            service,
            new TestHostEnvironment(_tempRoot),
            new StubAuthorizationService(mfaSucceeded));
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Role, role)
        ], "TestAuth");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    private static IFormFile CreatePngFile(string fileName)
    {
        byte[] content = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0];
        return new FormFile(new MemoryStream(content), 0, content.Length, "Receipt", fileName);
    }

    private static IList<ValidationResult> ValidateModel(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    private sealed class TestApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : ApplicationDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            // SQLite does not auto-generate SQL Server rowversion columns.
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

    private sealed class TestHostEnvironment(string root) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "AutoVerifyMVC.Tests";
        public string WebRootPath { get; set; } = root;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class NoOpNotificationService : INotificationService
    {
        public Task SendAsync(string recipientId, string eventType, string message,
            string? relatedEntity = null, int? relatedEntityId = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NoOpAuditService : ISecurityAuditService
    {
        public Task RecordAsync(string eventType, string outcome, string? actorId = null,
            string? entityType = null, string? entityId = null, string? details = null,
            string? clientAddress = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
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
