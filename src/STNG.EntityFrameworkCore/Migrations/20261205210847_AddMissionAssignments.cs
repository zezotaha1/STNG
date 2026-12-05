using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace STNG.Migrations
{
    /// <inheritdoc />
    public partial class AddMissionAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignmentId",
                table: "AppLessonAttempts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AssignmentVersion",
                table: "AppLessonAttempts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppMissionAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChildId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MissionRevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Condition = table.Column<int>(type: "int", nullable: false),
                    LessonRevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PassingPercentage = table.Column<string>(type: "nvarchar(64)", nullable: true),
                    State = table.Column<int>(type: "int", nullable: false),
                    CompletionVersion = table.Column<int>(type: "int", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppMissionAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppMissionAssignments_AppChildProfiles_ChildId",
                        column: x => x.ChildId,
                        principalTable: "AppChildProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppMissionAssignments_AppLessonRevisions_LessonRevisionId",
                        column: x => x.LessonRevisionId,
                        principalTable: "AppLessonRevisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppMissionRewardRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompletionVersion = table.Column<int>(type: "int", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResultVersion = table.Column<int>(type: "int", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppMissionRewardRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppMissionRewardRequests_AppMissionAssignments_AssignmentId",
                        column: x => x.AssignmentId,
                        principalTable: "AppMissionAssignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppLessonAttempts_AssignmentId",
                table: "AppLessonAttempts",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_AppMissionAssignments_ChildId",
                table: "AppMissionAssignments",
                column: "ChildId");

            migrationBuilder.CreateIndex(
                name: "IX_AppMissionAssignments_FamilyId_ChildId_MissionRevisionId",
                table: "AppMissionAssignments",
                columns: new[] { "FamilyId", "ChildId", "MissionRevisionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppMissionAssignments_LessonRevisionId",
                table: "AppMissionAssignments",
                column: "LessonRevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_AppMissionRewardRequests_AssignmentId_CompletionVersion",
                table: "AppMissionRewardRequests",
                columns: new[] { "AssignmentId", "CompletionVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppMissionRewardRequests_AssignmentId_RequestId",
                table: "AppMissionRewardRequests",
                columns: new[] { "AssignmentId", "RequestId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AppLessonAttempts_AppMissionAssignments_AssignmentId",
                table: "AppLessonAttempts",
                column: "AssignmentId",
                principalTable: "AppMissionAssignments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AppLessonAttempts_AppMissionAssignments_AssignmentId",
                table: "AppLessonAttempts");

            migrationBuilder.DropTable(
                name: "AppMissionRewardRequests");

            migrationBuilder.DropTable(
                name: "AppMissionAssignments");

            migrationBuilder.DropIndex(
                name: "IX_AppLessonAttempts_AssignmentId",
                table: "AppLessonAttempts");

            migrationBuilder.DropColumn(
                name: "AssignmentId",
                table: "AppLessonAttempts");

            migrationBuilder.DropColumn(
                name: "AssignmentVersion",
                table: "AppLessonAttempts");
        }
    }
}
