using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoVerifyMVC.Migrations
{
    /// <inheritdoc />
    public partial class AddManagedSaleAcceptanceAndClosureDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AcceptedAskingPrice",
                table: "ManagedSaleCases",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationRequestReason",
                table: "ManagedSaleCases",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancellationRequestedAtUtc",
                table: "ManagedSaleCases",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AcceptedAskingPrice",
                table: "ManagedSaleCases");

            migrationBuilder.DropColumn(
                name: "CancellationRequestReason",
                table: "ManagedSaleCases");

            migrationBuilder.DropColumn(
                name: "CancellationRequestedAtUtc",
                table: "ManagedSaleCases");
        }
    }
}
