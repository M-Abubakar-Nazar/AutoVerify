using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminApprovedInspectionRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_InspectionRefunds_CarInquiryId",
                table: "InspectionRefunds");

            migrationBuilder.AlterColumn<string>(
                name: "ProcessedById",
                table: "InspectionRefunds",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AddColumn<DateTime>(
                name: "ProcessedAtUtc",
                table: "InspectionRefunds",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestedById",
                table: "InspectionRefunds",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.Sql("UPDATE dbo.InspectionRefunds SET RequestedById = ProcessedById WHERE RequestedById IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "RequestedById",
                table: "InspectionRefunds",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InspectionRefunds_CarInquiryId",
                table: "InspectionRefunds",
                column: "CarInquiryId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InspectionRefunds_RequestedById",
                table: "InspectionRefunds",
                column: "RequestedById");

            migrationBuilder.AddForeignKey(
                name: "FK_InspectionRefunds_AspNetUsers_RequestedById",
                table: "InspectionRefunds",
                column: "RequestedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InspectionRefunds_AspNetUsers_RequestedById",
                table: "InspectionRefunds");

            migrationBuilder.DropIndex(
                name: "IX_InspectionRefunds_CarInquiryId",
                table: "InspectionRefunds");

            migrationBuilder.DropIndex(
                name: "IX_InspectionRefunds_RequestedById",
                table: "InspectionRefunds");

            migrationBuilder.DropColumn(
                name: "ProcessedAtUtc",
                table: "InspectionRefunds");

            migrationBuilder.DropColumn(
                name: "RequestedById",
                table: "InspectionRefunds");

            migrationBuilder.AlterColumn<string>(
                name: "ProcessedById",
                table: "InspectionRefunds",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InspectionRefunds_CarInquiryId",
                table: "InspectionRefunds",
                column: "CarInquiryId");
        }
    }
}
