using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace STNG.Migrations
{
    /// <inheritdoc />
    public partial class AddVerifiedPermitSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReportId",
                table: "AppUsagePermits",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SettledMinutes",
                table: "AppUsagePermits",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AllocationOrder",
                table: "AppPermitReservations",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "AppPermitReservations",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<int>(
                name: "Source",
                table: "AppPermitReservations",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReportId",
                table: "AppUsagePermits");

            migrationBuilder.DropColumn(
                name: "SettledMinutes",
                table: "AppUsagePermits");

            migrationBuilder.DropColumn(
                name: "AllocationOrder",
                table: "AppPermitReservations");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "AppPermitReservations");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "AppPermitReservations");
        }
    }
}
