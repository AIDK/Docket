using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Docket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccentColour : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccentId",
                table: "ApplicationSettings",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "teal");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccentId",
                table: "ApplicationSettings");
        }
    }
}
