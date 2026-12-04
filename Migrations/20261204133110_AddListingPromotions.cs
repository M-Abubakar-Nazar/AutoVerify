using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddListingPromotions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EngineCapacityCc",
                table: "CarListings",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ListingPromotions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CarListingId = table.Column<int>(type: "int", nullable: false),
                    SellerId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Fee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StartsAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndsAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReminderSentAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListingPromotions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ListingPromotions_AspNetUsers_SellerId",
                        column: x => x.SellerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ListingPromotions_CarListings_CarListingId",
                        column: x => x.CarListingId,
                        principalTable: "CarListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PromotionPayments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ListingPromotionId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotionPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PromotionPayments_ListingPromotions_ListingPromotionId",
                        column: x => x.ListingPromotionId,
                        principalTable: "ListingPromotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ListingPromotions_CarListingId_Status_EndsAtUtc",
                table: "ListingPromotions",
                columns: new[] { "CarListingId", "Status", "EndsAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ListingPromotions_SellerId",
                table: "ListingPromotions",
                column: "SellerId");

            migrationBuilder.CreateIndex(
                name: "IX_ListingPromotions_Status_EndsAtUtc_ReminderSentAtUtc",
                table: "ListingPromotions",
                columns: new[] { "Status", "EndsAtUtc", "ReminderSentAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionPayments_ListingPromotionId",
                table: "PromotionPayments",
                column: "ListingPromotionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PromotionPayments");

            migrationBuilder.DropTable(
                name: "ListingPromotions");

            migrationBuilder.DropColumn(
                name: "EngineCapacityCc",
                table: "CarListings");
        }
    }
}
