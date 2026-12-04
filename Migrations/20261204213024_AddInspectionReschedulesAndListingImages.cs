using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddInspectionReschedulesAndListingImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CarListingImages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CarListingId = table.Column<int>(type: "int", nullable: false),
                    Path = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarListingImages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CarListingImages_CarListings_CarListingId",
                        column: x => x.CarListingId,
                        principalTable: "CarListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InspectionReschedules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CarInquiryId = table.Column<int>(type: "int", nullable: false),
                    PreviousAppointmentAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProposedAppointmentAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    BuyerReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SellerRespondedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SellerResponseNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SellerRespondedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    AdminConfirmedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AdminConfirmedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    ConfirmedInspectorId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    FinalAppointmentAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionReschedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InspectionReschedules_AspNetUsers_AdminConfirmedById",
                        column: x => x.AdminConfirmedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InspectionReschedules_AspNetUsers_ConfirmedInspectorId",
                        column: x => x.ConfirmedInspectorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InspectionReschedules_AspNetUsers_SellerRespondedById",
                        column: x => x.SellerRespondedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InspectionReschedules_CarInquiries_CarInquiryId",
                        column: x => x.CarInquiryId,
                        principalTable: "CarInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CarListingImages_CarListingId_CreatedAtUtc",
                table: "CarListingImages",
                columns: new[] { "CarListingId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionReschedules_AdminConfirmedById",
                table: "InspectionReschedules",
                column: "AdminConfirmedById");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionReschedules_CarInquiryId_Status",
                table: "InspectionReschedules",
                columns: new[] { "CarInquiryId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionReschedules_ConfirmedInspectorId",
                table: "InspectionReschedules",
                column: "ConfirmedInspectorId");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionReschedules_SellerRespondedById",
                table: "InspectionReschedules",
                column: "SellerRespondedById");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CarListingImages");

            migrationBuilder.DropTable(
                name: "InspectionReschedules");
        }
    }
}
