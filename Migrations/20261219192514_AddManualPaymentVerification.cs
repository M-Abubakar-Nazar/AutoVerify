using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddManualPaymentVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PaymentMethodConfigurations",
                columns: table => new
                {
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AccountTitle = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AccountIdentifier = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Instructions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentMethodConfigurations", x => x.Code);
                    table.ForeignKey(
                        name: "FK_PaymentMethodConfigurations_AspNetUsers_UpdatedById",
                        column: x => x.UpdatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentVerifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    ApplicantId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ServiceType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CarInquiryId = table.Column<int>(type: "int", nullable: true),
                    ListingPromotionId = table.Column<int>(type: "int", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaymentMethodCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TransactionReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ReceiptStorageName = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ReceiptFileName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ReceiptContentType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentVerifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentVerifications_AspNetUsers_ApplicantId",
                        column: x => x.ApplicantId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentVerifications_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentVerifications_CarInquiries_CarInquiryId",
                        column: x => x.CarInquiryId,
                        principalTable: "CarInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentVerifications_ListingPromotions_ListingPromotionId",
                        column: x => x.ListingPromotionId,
                        principalTable: "ListingPromotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentVerificationDecisions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaymentVerificationId = table.Column<int>(type: "int", nullable: false),
                    AdministratorId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentVerificationDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentVerificationDecisions_AspNetUsers_AdministratorId",
                        column: x => x.AdministratorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentVerificationDecisions_PaymentVerifications_PaymentVerificationId",
                        column: x => x.PaymentVerificationId,
                        principalTable: "PaymentVerifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethodConfigurations_UpdatedById",
                table: "PaymentMethodConfigurations",
                column: "UpdatedById");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentVerificationDecisions_AdministratorId",
                table: "PaymentVerificationDecisions",
                column: "AdministratorId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentVerificationDecisions_PaymentVerificationId_ReviewedAtUtc",
                table: "PaymentVerificationDecisions",
                columns: new[] { "PaymentVerificationId", "ReviewedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentVerifications_ApplicantId_SubmittedAtUtc",
                table: "PaymentVerifications",
                columns: new[] { "ApplicantId", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentVerifications_CarInquiryId_Status",
                table: "PaymentVerifications",
                columns: new[] { "CarInquiryId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentVerifications_ListingPromotionId_Status",
                table: "PaymentVerifications",
                columns: new[] { "ListingPromotionId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentVerifications_ReviewedById",
                table: "PaymentVerifications",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentVerifications_Status_SubmittedAtUtc",
                table: "PaymentVerifications",
                columns: new[] { "Status", "SubmittedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaymentMethodConfigurations");

            migrationBuilder.DropTable(
                name: "PaymentVerificationDecisions");

            migrationBuilder.DropTable(
                name: "PaymentVerifications");
        }
    }
}
