using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddManagedSaleAndUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IndependentSaleReportReason",
                table: "ManagedSaleCases",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "IndependentSaleReportedAtUtc",
                table: "ManagedSaleCases",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IndependentSaleReportReason",
                table: "ManagedSaleCases");

            migrationBuilder.DropColumn(
                name: "IndependentSaleReportedAtUtc",
                table: "ManagedSaleCases");
        }
    }
}
