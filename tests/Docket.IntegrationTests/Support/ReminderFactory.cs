using Docket.Core.Entities;

namespace Docket.IntegrationTests.Support;

internal static class ReminderFactory
{
    public static PaymentReminder Create(string? contentHash = null) => new()
    {
        Id = Guid.NewGuid(),
        Subject = "Test subject",
        SenderName = "Test Sender",
        SenderEmail = "sender@example.test",
        Recipients = ["a@example.test", "b@example.test"],
        EmailReceivedDate = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Utc),
        OriginalEmailPath = "Emails/2026/12/x/original.msg",
        ContentHash = contentHash ?? Guid.NewGuid().ToString("N"),
        DueDate = new DateOnly(2026, 12, 31),
        ReminderDate = new DateOnly(2026, 12, 28),
        ReminderPreference = ReminderPreference.ThreeDaysBefore,
        ImportedDate = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc),
        CreatedDate = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc),
        ModifiedDate = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc),
    };
}
