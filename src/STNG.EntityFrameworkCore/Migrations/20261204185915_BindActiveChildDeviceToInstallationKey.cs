using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace STNG.Migrations
{
    /// <inheritdoc />
    public partial class BindActiveChildDeviceToInstallationKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "KeyFingerprint",
                table: "AppChildDevices",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_AppChildDevices_KeyFingerprint",
                table: "AppChildDevices",
                column: "KeyFingerprint",
                unique: true,
                filter: "[State] <> 2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppChildDevices_KeyFingerprint",
                table: "AppChildDevices");

            migrationBuilder.DropColumn(
                name: "KeyFingerprint",
                table: "AppChildDevices");
        }
    }
}
