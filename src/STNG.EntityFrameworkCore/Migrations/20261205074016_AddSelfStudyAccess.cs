using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace STNG.Migrations
{
    /// <inheritdoc />
    public partial class AddSelfStudyAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppSelfStudyAccess",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChildId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSelfStudyAccess", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppSelfStudyAccess_AppChildProfiles_ChildId",
                        column: x => x.ChildId,
                        principalTable: "AppChildProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppSelfStudyAccess_AppLessonRevisions_RevisionId",
                        column: x => x.RevisionId,
                        principalTable: "AppLessonRevisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppSelfStudyAccess_ChildId_RevisionId",
                table: "AppSelfStudyAccess",
                columns: new[] { "ChildId", "RevisionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppSelfStudyAccess_RevisionId",
                table: "AppSelfStudyAccess",
                column: "RevisionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppSelfStudyAccess");
        }
    }
}
