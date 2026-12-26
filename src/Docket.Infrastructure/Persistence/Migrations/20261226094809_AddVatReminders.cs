using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Docket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVatReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VatCustomerCode",
                table: "PaymentReminders",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VatCustomerName",
                table: "PaymentReminders",
                type: "TEXT",
                maxLength: 800,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VatPeriod",
                table: "PaymentReminders",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VatStatus",
                table: "PaymentReminders",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "VatWorkbookPath",
                table: "ApplicationSettings",
                type: "TEXT",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReminders_VatPeriod_VatCustomerCode",
                table: "PaymentReminders",
                columns: new[] { "VatPeriod", "VatCustomerCode" },
                unique: true,
                filter: "\"VatPeriod\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentReminders_VatPeriod_VatCustomerCode",
                table: "PaymentReminders");

            migrationBuilder.DropColumn(
                name: "VatCustomerCode",
                table: "PaymentReminders");

            migrationBuilder.DropColumn(
                name: "VatCustomerName",
                table: "PaymentReminders");

            migrationBuilder.DropColumn(
                name: "VatPeriod",
                table: "PaymentReminders");

            migrationBuilder.DropColumn(
                name: "VatStatus",
                table: "PaymentReminders");

            migrationBuilder.DropColumn(
                name: "VatWorkbookPath",
                table: "ApplicationSettings");
        }
    }
}
