using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace STNG.Migrations
{
    /// <inheritdoc />
    public partial class AddQuizSnapshotsAndAssessmentResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Quiz",
                table: "AppLessonRevisions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Quiz",
                table: "AppLessonDrafts",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppLessonAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChildId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubmissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppLessonAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppLessonAttempts_AppFamilies_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "AppFamilies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppLessonAttempts_AppLessonRevisions_RevisionId",
                        column: x => x.RevisionId,
                        principalTable: "AppLessonRevisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppAttemptAnswers",
                columns: table => new
                {
                    AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SelectedOptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WrittenAnswer = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EarnedPoints = table.Column<string>(type: "nvarchar(64)", nullable: true),
                    EvaluationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AiPercentage = table.Column<string>(type: "nvarchar(64)", nullable: true),
                    CriterionFeedbackJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppAttemptAnswers", x => new { x.AttemptId, x.QuestionId });
                    table.ForeignKey(
                        name: "FK_AppAttemptAnswers_AppLessonAttempts_AttemptId",
                        column: x => x.AttemptId,
                        principalTable: "AppLessonAttempts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppAttemptResults",
                columns: table => new
                {
                    AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    TotalPoints = table.Column<string>(type: "nvarchar(64)", nullable: false),
                    Passed = table.Column<bool>(type: "bit", nullable: false),
                    AnswerPointsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CorrectedByParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrectionReason = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppAttemptResults", x => new { x.AttemptId, x.Version });
                    table.ForeignKey(
                        name: "FK_AppAttemptResults_AppLessonAttempts_AttemptId",
                        column: x => x.AttemptId,
                        principalTable: "AppLessonAttempts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppLessonAttempts_FamilyId_ChildId_RevisionId",
                table: "AppLessonAttempts",
                columns: new[] { "FamilyId", "ChildId", "RevisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_AppLessonAttempts_RevisionId",
                table: "AppLessonAttempts",
                column: "RevisionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppAttemptAnswers");

            migrationBuilder.DropTable(
                name: "AppAttemptResults");

            migrationBuilder.DropTable(
                name: "AppLessonAttempts");

            migrationBuilder.DropColumn(
                name: "Quiz",
                table: "AppLessonRevisions");

            migrationBuilder.DropColumn(
                name: "Quiz",
                table: "AppLessonDrafts");
        }
    }
}
