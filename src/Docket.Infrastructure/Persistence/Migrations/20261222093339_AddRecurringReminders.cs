using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Docket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecurringReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "OriginalEmailPath",
                table: "PaymentReminders",
                type: "TEXT",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "TEXT");

            migrationBuilder.AddColumn<int>(
                name: "MissedCount",
                table: "PaymentReminders",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Recurrence",
                table: "PaymentReminders",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceDay",
                table: "PaymentReminders",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RecurrenceOccurrences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PaymentReminderId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Outcome = table.Column<int>(type: "INTEGER", nullable: false),
                    RecordedDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecurrenceOccurrences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecurrenceOccurrences_PaymentReminders_PaymentReminderId",
                        column: x => x.PaymentReminderId,
                        principalTable: "PaymentReminders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecurrenceOccurrences_PaymentReminderId_DueDate",
                table: "RecurrenceOccurrences",
                columns: new[] { "PaymentReminderId", "DueDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecurrenceOccurrences");

            migrationBuilder.DropColumn(
                name: "MissedCount",
                table: "PaymentReminders");

            migrationBuilder.DropColumn(
                name: "Recurrence",
                table: "PaymentReminders");

            migrationBuilder.DropColumn(
                name: "RecurrenceDay",
                table: "PaymentReminders");

            migrationBuilder.AlterColumn<string>(
                name: "OriginalEmailPath",
                table: "PaymentReminders",
                type: "TEXT",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldNullable: true);
        }
    }
}
