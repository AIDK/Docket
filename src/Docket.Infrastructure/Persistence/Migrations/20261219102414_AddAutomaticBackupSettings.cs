using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Docket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAutomaticBackupSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AutoBackupDay",
                table: "ApplicationSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "AutoBackupEnabled",
                table: "ApplicationSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AutoBackupDay",
                table: "ApplicationSettings");

            migrationBuilder.DropColumn(
                name: "AutoBackupEnabled",
                table: "ApplicationSettings");
        }
    }
}
