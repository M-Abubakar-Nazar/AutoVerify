using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PromotionPayments_ListingPromotionId",
                table: "PromotionPayments");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionPayments_ListingPromotionId",
                table: "PromotionPayments",
                column: "ListingPromotionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentVerifications_CarInquiryId",
                table: "PaymentVerifications",
                column: "CarInquiryId",
                unique: true,
                filter: "[CarInquiryId] IS NOT NULL AND [Status] = 'AwaitingVerification'");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentVerifications_ListingPromotionId",
                table: "PaymentVerifications",
                column: "ListingPromotionId",
                unique: true,
                filter: "[ListingPromotionId] IS NOT NULL AND [Status] = 'AwaitingVerification'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PromotionPayments_ListingPromotionId",
                table: "PromotionPayments");

            migrationBuilder.DropIndex(
                name: "IX_PaymentVerifications_CarInquiryId",
                table: "PaymentVerifications");

            migrationBuilder.DropIndex(
                name: "IX_PaymentVerifications_ListingPromotionId",
                table: "PaymentVerifications");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionPayments_ListingPromotionId",
                table: "PromotionPayments",
                column: "ListingPromotionId");
        }
    }
}
