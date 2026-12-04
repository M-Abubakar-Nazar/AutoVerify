using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddManagedSales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ManagedSaleCases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CarListingId = table.Column<int>(type: "int", nullable: false),
                    SellerId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AgreementVersion = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AgreementLanguageVersion = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AgreementAcceptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EvaluationAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EstimatedMarketValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SuggestedAskMinimum = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SuggestedAskMaximum = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SellerAcceptedEstimate = table.Column<bool>(type: "bit", nullable: true),
                    SellerAcceptedEstimateAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MarketingStartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FreeExtensionStartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MandateEndsAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InspectionExpense = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SalePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    BuyerPaymentClearedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CommissionRate = table.Column<decimal>(type: "decimal(6,5)", precision: 6, scale: 5, nullable: false),
                    PercentageCommission = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    GrossCompanyDeduction = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SellerNetPayout = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SettlementStatus = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    PayoutDueAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PaidOutAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosureEvent = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    PenaltyAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AdminDecisionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastChangedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    LastChangedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManagedSaleCases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ManagedSaleCases_AspNetUsers_LastChangedById",
                        column: x => x.LastChangedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManagedSaleCases_AspNetUsers_SellerId",
                        column: x => x.SellerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManagedSaleCases_CarListings_CarListingId",
                        column: x => x.CarListingId,
                        principalTable: "CarListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ManagedSaleCases_CarListingId",
                table: "ManagedSaleCases",
                column: "CarListingId");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedSaleCases_LastChangedById",
                table: "ManagedSaleCases",
                column: "LastChangedById");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedSaleCases_SellerId_CreatedAtUtc",
                table: "ManagedSaleCases",
                columns: new[] { "SellerId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ManagedSaleCases_Status_MandateEndsAtUtc",
                table: "ManagedSaleCases",
                columns: new[] { "Status", "MandateEndsAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ManagedSaleCases");
        }
    }
}
