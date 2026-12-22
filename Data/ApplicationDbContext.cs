
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public DbSet<CarListing> CarListings => Set<CarListing>();
        public DbSet<CarInquiry> CarInquiries => Set<CarInquiry>();
        public DbSet<AppNotification> Notifications => Set<AppNotification>();
        public DbSet<ListingPromotion> ListingPromotions => Set<ListingPromotion>();
        public DbSet<PromotionPayment> PromotionPayments => Set<PromotionPayment>();
        public DbSet<InspectionPayment> InspectionPayments => Set<InspectionPayment>();
        public DbSet<InspectionRefund> InspectionRefunds => Set<InspectionRefund>();
        public DbSet<ManagedSaleCase> ManagedSaleCases => Set<ManagedSaleCase>();
        public DbSet<ManagedSaleActivity> ManagedSaleActivities => Set<ManagedSaleActivity>();
        public DbSet<InspectionReport> InspectionReports => Set<InspectionReport>();
        public DbSet<InspectionReportImage> InspectionReportImages => Set<InspectionReportImage>();
        public DbSet<FavoriteListing> FavoriteListings => Set<FavoriteListing>();
        public DbSet<VehicleConversation> VehicleConversations => Set<VehicleConversation>();
        public DbSet<VehicleMessage> VehicleMessages => Set<VehicleMessage>();
        public DbSet<InspectionReschedule> InspectionReschedules => Set<InspectionReschedule>();
        public DbSet<CarListingImage> CarListingImages => Set<CarListingImage>();
        public DbSet<SecurityAuditEvent> SecurityAuditEvents => Set<SecurityAuditEvent>();
        public DbSet<AccountDeletionRequest> AccountDeletionRequests => Set<AccountDeletionRequest>();
        public DbSet<PaymentMethodConfiguration> PaymentMethodConfigurations => Set<PaymentMethodConfiguration>();
        public DbSet<PaymentVerification> PaymentVerifications => Set<PaymentVerification>();
        public DbSet<PaymentVerificationDecision> PaymentVerificationDecisions => Set<PaymentVerificationDecision>();

        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<ApplicationUser>().HasIndex(user => user.NormalizedEmail)
                .IsUnique().HasDatabaseName("EmailIndex").HasFilter("[NormalizedEmail] IS NOT NULL");

            builder.Entity<AccountDeletionRequest>(entity =>
            {
                entity.HasIndex(item => new { item.Status, item.CreatedAtUtc });
                entity.HasOne(item => item.User).WithMany().HasForeignKey(item => item.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<PaymentMethodConfiguration>(entity =>
            {
                entity.HasKey(item => item.Code);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.UpdatedById).OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<PaymentVerification>(entity =>
            {
                entity.Property(item => item.RowVersion).IsRowVersion();
                entity.Property(item => item.Amount).HasPrecision(18, 2);
                entity.HasIndex(item => new { item.ApplicantId, item.SubmittedAtUtc });
                entity.HasIndex(item => new { item.Status, item.SubmittedAtUtc });
                entity.HasIndex(item => new { item.CarInquiryId, item.Status });
                entity.HasIndex(item => new { item.ListingPromotionId, item.Status });
                entity.HasIndex(item => item.CarInquiryId).IsUnique()
                    .HasFilter("[CarInquiryId] IS NOT NULL AND [Status] = 'AwaitingVerification'");
                entity.HasIndex(item => item.ListingPromotionId).IsUnique()
                    .HasFilter("[ListingPromotionId] IS NOT NULL AND [Status] = 'AwaitingVerification'");
                entity.HasOne(item => item.Applicant).WithMany().HasForeignKey(item => item.ApplicantId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(item => item.CarInquiry).WithMany().HasForeignKey(item => item.CarInquiryId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(item => item.ListingPromotion).WithMany().HasForeignKey(item => item.ListingPromotionId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.ReviewedById).OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<PaymentVerificationDecision>(entity =>
            {
                entity.HasIndex(item => new { item.PaymentVerificationId, item.ReviewedAtUtc });
                entity.HasOne(item => item.PaymentVerification).WithMany(item => item.Decisions).HasForeignKey(item => item.PaymentVerificationId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(item => item.Administrator).WithMany().HasForeignKey(item => item.AdministratorId).OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<CarListing>(entity =>
            {
                entity.Property(car => car.Price).HasPrecision(18, 2);
                entity.HasIndex(car => car.SeedKey).IsUnique();
                entity.HasIndex(car => new { car.Status, car.ModelYear });
                entity.HasOne(car => car.Seller)
                    .WithMany()
                    .HasForeignKey(car => car.SellerId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<CarInquiry>(entity =>
            {
                entity.Property(inquiry => inquiry.RowVersion).IsRowVersion();
                entity.Property(inquiry => inquiry.InspectionFee).HasPrecision(18, 2);
                entity.Property(inquiry => inquiry.CompanyConcession).HasPrecision(18, 2);
                entity.Property(inquiry => inquiry.RefundAmount).HasPrecision(18, 2);
                entity.HasIndex(inquiry => new { inquiry.BuyerId, inquiry.CreatedAtUtc });
                entity.HasIndex(inquiry => new { inquiry.CarListingId, inquiry.Status });
                entity.HasOne(inquiry => inquiry.CarListing)
                    .WithMany()
                    .HasForeignKey(inquiry => inquiry.CarListingId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(inquiry => inquiry.Buyer)
                    .WithMany()
                    .HasForeignKey(inquiry => inquiry.BuyerId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(inquiry => inquiry.Inspector)
                    .WithMany()
                    .HasForeignKey(inquiry => inquiry.InspectorId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(inquiry => new { inquiry.InspectorId, inquiry.Status });
            });

            builder.Entity<AppNotification>(entity =>
            {
                entity.HasIndex(item => new { item.RecipientId, item.ReadAtUtc, item.CreatedAtUtc });
                entity.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(item => item.RecipientId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<ListingPromotion>(entity =>
            {
                entity.Property(item => item.RowVersion).IsRowVersion();
                entity.Property(item => item.Fee).HasPrecision(18, 2);
                entity.HasIndex(item => new { item.CarListingId, item.Status, item.EndsAtUtc });
                entity.HasIndex(item => new { item.Status, item.EndsAtUtc, item.ReminderSentAtUtc });
                entity.HasOne(item => item.CarListing)
                    .WithMany()
                    .HasForeignKey(item => item.CarListingId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(item => item.SellerId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<PromotionPayment>(entity =>
            {
                entity.Property(item => item.Amount).HasPrecision(18, 2);
                entity.HasIndex(item => item.ListingPromotionId).IsUnique();
                entity.HasOne(item => item.ListingPromotion)
                    .WithMany()
                    .HasForeignKey(item => item.ListingPromotionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<InspectionPayment>(entity =>
            {
                entity.Property(item => item.RowVersion).IsRowVersion();
                entity.Property(item => item.Amount).HasPrecision(18, 2);
                entity.HasIndex(item => item.CarInquiryId).IsUnique();
                entity.HasOne(item => item.CarInquiry)
                    .WithMany()
                    .HasForeignKey(item => item.CarInquiryId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<InspectionRefund>(entity =>
            {
                entity.Property(item => item.RowVersion).IsRowVersion();
                entity.Property(item => item.Amount).HasPrecision(18, 2);
                entity.HasIndex(item => item.CarInquiryId).IsUnique();
                entity.HasOne(item => item.CarInquiry)
                    .WithMany()
                    .HasForeignKey(item => item.CarInquiryId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(item => item.RequestedById)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(item => item.ProcessedById)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<ManagedSaleCase>(entity =>
            {
                entity.Property(item => item.RowVersion).IsRowVersion();
                entity.Property(item => item.EstimatedMarketValue).HasPrecision(18, 2);
                entity.Property(item => item.SuggestedAskMinimum).HasPrecision(18, 2);
                entity.Property(item => item.SuggestedAskMaximum).HasPrecision(18, 2);
                entity.Property(item => item.AcceptedAskingPrice).HasPrecision(18, 2);
                entity.Property(item => item.InspectionExpense).HasPrecision(18, 2);
                entity.Property(item => item.SalePrice).HasPrecision(18, 2);
                entity.Property(item => item.CommissionRate).HasPrecision(6, 5);
                entity.Property(item => item.PercentageCommission).HasPrecision(18, 2);
                entity.Property(item => item.GrossCompanyDeduction).HasPrecision(18, 2);
                entity.Property(item => item.SellerNetPayout).HasPrecision(18, 2);
                entity.Property(item => item.PenaltyAmount).HasPrecision(18, 2);
                entity.HasIndex(item => new { item.SellerId, item.CreatedAtUtc });
                entity.HasIndex(item => new { item.Status, item.MandateEndsAtUtc });
                entity.HasOne(item => item.CarListing).WithMany().HasForeignKey(item => item.CarListingId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.SellerId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.LastChangedById).OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<ManagedSaleActivity>(entity =>
            {
                entity.HasIndex(item => new { item.ManagedSaleCaseId, item.CreatedAtUtc });
                entity.HasOne(item => item.ManagedSaleCase).WithMany(item => item.Activities).HasForeignKey(item => item.ManagedSaleCaseId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.ActorId).OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<InspectionReport>(entity =>
            {
                entity.Property(item => item.RowVersion).IsRowVersion();
                entity.HasIndex(item => new { item.CarInquiryId, item.Version }).IsUnique();
                entity.HasIndex(item => new { item.Status, item.SubmittedAtUtc });
                entity.HasOne(item => item.CarInquiry).WithMany(item => item.Reports).HasForeignKey(item => item.CarInquiryId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(item => item.Inspector).WithMany().HasForeignKey(item => item.InspectorId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.ReviewedById).OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<InspectionReportImage>(entity =>
            {
                entity.HasOne(item => item.InspectionReport).WithMany(item => item.Images).HasForeignKey(item => item.InspectionReportId).OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<FavoriteListing>(entity =>
            {
                entity.HasIndex(item => new { item.BuyerId, item.CarListingId }).IsUnique();
                entity.HasIndex(item => new { item.BuyerId, item.CreatedAtUtc });
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.BuyerId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(item => item.CarListing).WithMany().HasForeignKey(item => item.CarListingId).OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<VehicleConversation>(entity =>
            {
                entity.HasIndex(item => new { item.CarListingId, item.BuyerId }).IsUnique();
                entity.HasIndex(item => new { item.BuyerId, item.UpdatedAtUtc });
                entity.HasOne(item => item.CarListing).WithMany().HasForeignKey(item => item.CarListingId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(item => item.Buyer).WithMany().HasForeignKey(item => item.BuyerId).OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<VehicleMessage>(entity =>
            {
                entity.HasIndex(item => new { item.VehicleConversationId, item.CreatedAtUtc });
                entity.HasIndex(item => new { item.SenderId, item.ReadAtUtc });
                entity.HasOne(item => item.VehicleConversation).WithMany(item => item.Messages).HasForeignKey(item => item.VehicleConversationId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(item => item.Sender).WithMany().HasForeignKey(item => item.SenderId).OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<InspectionReschedule>(entity =>
            {
                entity.HasIndex(item => new { item.CarInquiryId, item.Status });
                entity.HasOne(item => item.CarInquiry).WithMany().HasForeignKey(item => item.CarInquiryId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.SellerRespondedById).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.AdminConfirmedById).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.ConfirmedInspectorId).OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<CarListingImage>(entity =>
            {
                entity.HasIndex(item => new { item.CarListingId, item.CreatedAtUtc });
                entity.HasOne(item => item.CarListing).WithMany(item => item.Images).HasForeignKey(item => item.CarListingId).OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<SecurityAuditEvent>(entity =>
            {
                entity.HasIndex(item => new { item.CreatedAtUtc, item.EventType });
                entity.HasIndex(item => new { item.ActorId, item.CreatedAtUtc });
            });
        }
    }
}
