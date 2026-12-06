using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace STNG.Migrations
{
    /// <inheritdoc />
    public partial class AddUsageReportIntake : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ProvisionalAt",
                table: "AppUsagePermits",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReceivedAt",
                table: "AppUsagePermits",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReconcileAfter",
                table: "AppUsagePermits",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SubmittedMinutes",
                table: "AppUsagePermits",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubmittedReportId",
                table: "AppUsagePermits",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProvisionalAt",
                table: "AppUsagePermits");

            migrationBuilder.DropColumn(
                name: "ReceivedAt",
                table: "AppUsagePermits");

            migrationBuilder.DropColumn(
                name: "ReconcileAfter",
                table: "AppUsagePermits");

            migrationBuilder.DropColumn(
                name: "SubmittedMinutes",
                table: "AppUsagePermits");

            migrationBuilder.DropColumn(
                name: "SubmittedReportId",
                table: "AppUsagePermits");
        }
    }
}
