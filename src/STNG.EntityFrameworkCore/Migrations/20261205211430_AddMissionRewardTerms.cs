using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace STNG.Migrations
{
    /// <inheritdoc />
    public partial class AddMissionRewardTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FixedRewardMinutes",
                table: "AppMissionAssignments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresParentRewardApproval",
                table: "AppMissionAssignments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "RewardApprovedBy",
                table: "AppMissionAssignments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RewardExpiresAt",
                table: "AppMissionAssignments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RewardVersion",
                table: "AppMissionAssignments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "UsedRewardMinutes",
                table: "AppMissionAssignments",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FixedRewardMinutes",
                table: "AppMissionAssignments");

            migrationBuilder.DropColumn(
                name: "RequiresParentRewardApproval",
                table: "AppMissionAssignments");

            migrationBuilder.DropColumn(
                name: "RewardApprovedBy",
                table: "AppMissionAssignments");

            migrationBuilder.DropColumn(
                name: "RewardExpiresAt",
                table: "AppMissionAssignments");

            migrationBuilder.DropColumn(
                name: "RewardVersion",
                table: "AppMissionAssignments");

            migrationBuilder.DropColumn(
                name: "UsedRewardMinutes",
                table: "AppMissionAssignments");
        }
    }
}
