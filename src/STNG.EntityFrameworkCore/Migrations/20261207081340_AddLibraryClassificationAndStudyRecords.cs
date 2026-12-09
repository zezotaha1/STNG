using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace STNG.Migrations
{
    /// <inheritdoc />
    public partial class AddLibraryClassificationAndStudyRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ClassId",
                table: "AppLessons",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubjectId",
                table: "AppLessons",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppLessonStudyRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChildId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppLessonStudyRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppLessonStudyRecords_AppChildProfiles_ChildId",
                        column: x => x.ChildId,
                        principalTable: "AppChildProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppLessonStudyRecords_AppLessonRevisions_RevisionId",
                        column: x => x.RevisionId,
                        principalTable: "AppLessonRevisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppLibraryClasses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppLibraryClasses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppLibraryClasses_AppFamilies_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "AppFamilies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppLibrarySubjects",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppLibrarySubjects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppLibrarySubjects_AppLibraryClasses_ClassId",
                        column: x => x.ClassId,
                        principalTable: "AppLibraryClasses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppLessons_ClassId",
                table: "AppLessons",
                column: "ClassId");

            migrationBuilder.CreateIndex(
                name: "IX_AppLessons_SubjectId",
                table: "AppLessons",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_AppLessonStudyRecords_ChildId_RevisionId",
                table: "AppLessonStudyRecords",
                columns: new[] { "ChildId", "RevisionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppLessonStudyRecords_RevisionId",
                table: "AppLessonStudyRecords",
                column: "RevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_AppLibraryClasses_FamilyId_NormalizedName",
                table: "AppLibraryClasses",
                columns: new[] { "FamilyId", "NormalizedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppLibrarySubjects_ClassId_NormalizedName",
                table: "AppLibrarySubjects",
                columns: new[] { "ClassId", "NormalizedName" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AppLessons_AppLibraryClasses_ClassId",
                table: "AppLessons",
                column: "ClassId",
                principalTable: "AppLibraryClasses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AppLessons_AppLibrarySubjects_SubjectId",
                table: "AppLessons",
                column: "SubjectId",
                principalTable: "AppLibrarySubjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AppLessons_AppLibraryClasses_ClassId",
                table: "AppLessons");

            migrationBuilder.DropForeignKey(
                name: "FK_AppLessons_AppLibrarySubjects_SubjectId",
                table: "AppLessons");

            migrationBuilder.DropTable(
                name: "AppLessonStudyRecords");

            migrationBuilder.DropTable(
                name: "AppLibrarySubjects");

            migrationBuilder.DropTable(
                name: "AppLibraryClasses");

            migrationBuilder.DropIndex(
                name: "IX_AppLessons_ClassId",
                table: "AppLessons");

            migrationBuilder.DropIndex(
                name: "IX_AppLessons_SubjectId",
                table: "AppLessons");

            migrationBuilder.DropColumn(
                name: "ClassId",
                table: "AppLessons");

            migrationBuilder.DropColumn(
                name: "SubjectId",
                table: "AppLessons");
        }
    }
}
