using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddInspectionPaymentsAndRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsElectricVehicle",
                table: "CarListings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsFourWheelDrive",
                table: "CarListings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsHighEndCategory",
                table: "CarListings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsImported",
                table: "CarListings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "AppointmentAtUtc",
                table: "CarInquiries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationActorId",
                table: "CarInquiries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                table: "CarInquiries",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CompanyConcession",
                table: "CarInquiries",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "FeeCategory",
                table: "CarInquiries",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "InspectionFee",
                table: "CarInquiries",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaidAtUtc",
                table: "CarInquiries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundAmount",
                table: "CarInquiries",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "RefundReason",
                table: "CarInquiries",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RefundStatus",
                table: "CarInquiries",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RefundedAtUtc",
                table: "CarInquiries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestType",
                table: "CarInquiries",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SellerDecision",
                table: "CarInquiries",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SellerDecisionAtUtc",
                table: "CarInquiries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SellerDecisionDueAtUtc",
                table: "CarInquiries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InspectionPayments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CarInquiryId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SettledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InspectionPayments_CarInquiries_CarInquiryId",
                        column: x => x.CarInquiryId,
                        principalTable: "CarInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InspectionRefunds",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CarInquiryId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ProcessedById = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionRefunds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InspectionRefunds_AspNetUsers_ProcessedById",
                        column: x => x.ProcessedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InspectionRefunds_CarInquiries_CarInquiryId",
                        column: x => x.CarInquiryId,
                        principalTable: "CarInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionPayments_CarInquiryId",
                table: "InspectionPayments",
                column: "CarInquiryId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InspectionRefunds_CarInquiryId",
                table: "InspectionRefunds",
                column: "CarInquiryId");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionRefunds_ProcessedById",
                table: "InspectionRefunds",
                column: "ProcessedById");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InspectionPayments");

            migrationBuilder.DropTable(
                name: "InspectionRefunds");

            migrationBuilder.DropColumn(
                name: "IsElectricVehicle",
                table: "CarListings");

            migrationBuilder.DropColumn(
                name: "IsFourWheelDrive",
                table: "CarListings");

            migrationBuilder.DropColumn(
                name: "IsHighEndCategory",
                table: "CarListings");

            migrationBuilder.DropColumn(
                name: "IsImported",
                table: "CarListings");

            migrationBuilder.DropColumn(
                name: "AppointmentAtUtc",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "CancellationActorId",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "CompanyConcession",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "FeeCategory",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "InspectionFee",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "PaidAtUtc",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "RefundAmount",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "RefundReason",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "RefundStatus",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "RefundedAtUtc",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "RequestType",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "SellerDecision",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "SellerDecisionAtUtc",
                table: "CarInquiries");

            migrationBuilder.DropColumn(
                name: "SellerDecisionDueAtUtc",
                table: "CarInquiries");
        }
    }
}
