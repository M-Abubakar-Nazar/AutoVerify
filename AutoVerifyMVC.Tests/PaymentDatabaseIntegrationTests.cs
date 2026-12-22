using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AutoVerifyMVC.Tests;

public sealed class PaymentDatabaseIntegrationTests
{
    [Fact]
    public async Task Application_schema_can_be_created_in_an_isolated_relational_database()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        Assert.True(await db.Database.CanConnectAsync());
        Assert.True(await db.Database.GetAppliedMigrationsAsync() is not null);
    }

    [Fact]
    public void Model_defines_all_three_required_unique_payment_indexes()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=.;Database=ModelMetadataOnly;Trusted_Connection=True;")
            .Options;

        using var db = new ApplicationDbContext(options);

        var verificationEntity = db.Model.FindEntityType(typeof(PaymentVerification))!;
        var inquiryUnique = verificationEntity.GetIndexes().SingleOrDefault(index =>
            index.IsUnique && index.Properties.Select(p => p.Name).SequenceEqual(["CarInquiryId"]));
        var promotionUnique = verificationEntity.GetIndexes().SingleOrDefault(index =>
            index.IsUnique && index.Properties.Select(p => p.Name).SequenceEqual(["ListingPromotionId"]));

        Assert.NotNull(inquiryUnique);
        Assert.Equal("[CarInquiryId] IS NOT NULL AND [Status] = 'AwaitingVerification'", inquiryUnique!.GetFilter());
        Assert.NotNull(promotionUnique);
        Assert.Equal("[ListingPromotionId] IS NOT NULL AND [Status] = 'AwaitingVerification'", promotionUnique!.GetFilter());

        var promotionPaymentEntity = db.Model.FindEntityType(typeof(PromotionPayment))!;
        var promoPaymentUnique = promotionPaymentEntity.GetIndexes().SingleOrDefault(index =>
            index.IsUnique && index.Properties.Select(p => p.Name).SequenceEqual(["ListingPromotionId"]));

        Assert.NotNull(promoPaymentUnique);
    }
}
