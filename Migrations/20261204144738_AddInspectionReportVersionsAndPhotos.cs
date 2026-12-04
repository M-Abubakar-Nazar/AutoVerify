using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddInspectionReportVersionsAndPhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InspectionReports",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CarInquiryId = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    OverallRating = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EngineCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TransmissionCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    BrakesCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SuspensionCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TyresCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ExteriorCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    InteriorCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ElectricalCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    LightsCondition = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EvBatteryHealth = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    EvChargingSystem = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    EvMotorDrivetrain = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Observations = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    InspectionDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InspectorId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ReviewedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    SupersedesReportId = table.Column<int>(type: "int", nullable: true),
                    ReviewNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InspectionReports_AspNetUsers_InspectorId",
                        column: x => x.InspectorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InspectionReports_AspNetUsers_ReviewedById",
                        column: x => x.ReviewedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InspectionReports_CarInquiries_CarInquiryId",
                        column: x => x.CarInquiryId,
                        principalTable: "CarInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InspectionReportImages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InspectionReportId = table.Column<int>(type: "int", nullable: false),
                    Component = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Path = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionReportImages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InspectionReportImages_InspectionReports_InspectionReportId",
                        column: x => x.InspectionReportId,
                        principalTable: "InspectionReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionReportImages_InspectionReportId",
                table: "InspectionReportImages",
                column: "InspectionReportId");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionReports_CarInquiryId_Version",
                table: "InspectionReports",
                columns: new[] { "CarInquiryId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InspectionReports_InspectorId",
                table: "InspectionReports",
                column: "InspectorId");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionReports_ReviewedById",
                table: "InspectionReports",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionReports_Status_SubmittedAtUtc",
                table: "InspectionReports",
                columns: new[] { "Status", "SubmittedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InspectionReportImages");

            migrationBuilder.DropTable(
                name: "InspectionReports");
        }
    }
}
