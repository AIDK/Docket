using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Docket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApplicationSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    NotifyTime = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    LongOverdueDays = table.Column<int>(type: "INTEGER", nullable: false),
                    DefaultReminderPreference = table.Column<int>(type: "INTEGER", nullable: false),
                    CheckIntervalSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    StartWithWindows = table.Column<bool>(type: "INTEGER", nullable: false),
                    StartMinimised = table.Column<bool>(type: "INTEGER", nullable: false),
                    BackupRetentionCount = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationSettings", x => x.Id);
                    table.CheckConstraint("CK_ApplicationSettings_Singleton", "\"Id\" = 1");
                });

            migrationBuilder.CreateTable(
                name: "PaymentReminders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Subject = table.Column<string>(type: "TEXT", maxLength: 998, nullable: false),
                    SenderName = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    SenderEmail = table.Column<string>(type: "TEXT", maxLength: 320, nullable: true),
                    Recipients = table.Column<string>(type: "TEXT", nullable: false),
                    EmailReceivedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EmailBody = table.Column<string>(type: "TEXT", nullable: true),
                    OriginalEmailPath = table.Column<string>(type: "TEXT", nullable: false),
                    ContentHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    MessageId = table.Column<string>(type: "TEXT", maxLength: 998, nullable: true),
                    SupplierName = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    DueDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    ReminderDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    ReminderPreference = table.Column<int>(type: "INTEGER", nullable: false),
                    SnoozedUntil = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    ArchivedDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    OverduePromptSnoozedUntil = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    ImportedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ModifiedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CompletedDate = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentReminders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Attachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PaymentReminderId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    StoredFileName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    FilePath = table.Column<string>(type: "TEXT", nullable: false),
                    ContentType = table.Column<string>(type: "TEXT", maxLength: 255, nullable: true),
                    FileSize = table.Column<long>(type: "INTEGER", nullable: false),
                    IsInline = table.Column<bool>(type: "INTEGER", nullable: false),
                    ContentId = table.Column<string>(type: "TEXT", maxLength: 998, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Attachments_PaymentReminders_PaymentReminderId",
                        column: x => x.PaymentReminderId,
                        principalTable: "PaymentReminders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NotificationHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PaymentReminderId = table.Column<Guid>(type: "TEXT", nullable: false),
                    NotificationType = table.Column<int>(type: "INTEGER", nullable: false),
                    ScheduledDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SentDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    ErrorMessage = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationHistory_PaymentReminders_PaymentReminderId",
                        column: x => x.PaymentReminderId,
                        principalTable: "PaymentReminders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_PaymentReminderId",
                table: "Attachments",
                column: "PaymentReminderId");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_PaymentReminderId_StoredFileName",
                table: "Attachments",
                columns: new[] { "PaymentReminderId", "StoredFileName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationHistory_PaymentReminderId_NotificationType_ScheduledDate",
                table: "NotificationHistory",
                columns: new[] { "PaymentReminderId", "NotificationType", "ScheduledDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReminders_ContentHash",
                table: "PaymentReminders",
                column: "ContentHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReminders_MessageId",
                table: "PaymentReminders",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReminders_ReminderDate",
                table: "PaymentReminders",
                column: "ReminderDate");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReminders_Status_DueDate",
                table: "PaymentReminders",
                columns: new[] { "Status", "DueDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationSettings");

            migrationBuilder.DropTable(
                name: "Attachments");

            migrationBuilder.DropTable(
                name: "NotificationHistory");

            migrationBuilder.DropTable(
                name: "PaymentReminders");
        }
    }
}
