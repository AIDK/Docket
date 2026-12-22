using Docket.Core.Entities;
using Docket.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;

namespace Docket.IntegrationTests.Persistence;

public class PaymentReminderPersistenceTests
{
    private static async Task<TestEnvironment> CreateAsync()
    {
        var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        return env;
    }

    [Fact]
    public async Task SaveAndLoad_Reminder_RoundTripsAllTypes()
    {
        await using var env = await CreateAsync();
        var reminder = ReminderFactory.Create();
        reminder.OverduePromptSnoozedUntil = new DateOnly(2027, 1, 15);
        reminder.SnoozedUntil = new DateTime(2026, 12, 20, 7, 0, 0, DateTimeKind.Utc);
        await using (var write = await env.CreateContextAsync())
        {
            write.PaymentReminders.Add(reminder);
            await write.SaveChangesAsync();
        }

        await using var read = await env.CreateContextAsync();
        var loaded = await read.PaymentReminders.SingleAsync();

        Assert.Equal(reminder.DueDate, loaded.DueDate);
        Assert.Equal(reminder.ReminderDate, loaded.ReminderDate);
        Assert.Equal(reminder.OverduePromptSnoozedUntil, loaded.OverduePromptSnoozedUntil);
        Assert.Equal(reminder.Recipients, loaded.Recipients);
        Assert.Equal(ReminderPreference.ThreeDaysBefore, loaded.ReminderPreference);
        Assert.Equal(ReminderStatus.Pending, loaded.Status);
        Assert.Equal(reminder.EmailReceivedDate, loaded.EmailReceivedDate);
        Assert.Equal(DateTimeKind.Utc, loaded.EmailReceivedDate!.Value.Kind);
        Assert.Equal(DateTimeKind.Utc, loaded.SnoozedUntil!.Value.Kind);
    }

    [Fact]
    public async Task Save_LocalKindDateTime_IsStoredAsUtc()
    {
        await using var env = await CreateAsync();
        var reminder = ReminderFactory.Create();
        var local = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Local);
        reminder.EmailReceivedDate = local;
        await using (var write = await env.CreateContextAsync())
        {
            write.PaymentReminders.Add(reminder);
            await write.SaveChangesAsync();
        }

        await using var read = await env.CreateContextAsync();
        var loaded = await read.PaymentReminders.SingleAsync();

        Assert.Equal(local.ToUniversalTime(), loaded.EmailReceivedDate);
    }

    [Fact]
    public async Task Save_UnspecifiedKindDateTime_Throws()
    {
        await using var env = await CreateAsync();
        var reminder = ReminderFactory.Create();
        reminder.EmailReceivedDate = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Unspecified);
        await using var write = await env.CreateContextAsync();
        write.PaymentReminders.Add(reminder);

        await Assert.ThrowsAnyAsync<Exception>(() => write.SaveChangesAsync());
    }

    [Fact]
    public async Task Save_DuplicateContentHash_Throws()
    {
        await using var env = await CreateAsync();
        await using var write = await env.CreateContextAsync();
        write.PaymentReminders.Add(ReminderFactory.Create("same-hash"));
        write.PaymentReminders.Add(ReminderFactory.Create("same-hash"));

        await Assert.ThrowsAsync<DbUpdateException>(() => write.SaveChangesAsync());
    }

    [Fact]
    public async Task Save_TwoRemindersWithoutContentHash_IsAllowed()
    {
        await using var env = await CreateAsync();
        var a = ReminderFactory.Create();
        var b = ReminderFactory.Create();
        a.ContentHash = null;
        b.ContentHash = null;
        await using var write = await env.CreateContextAsync();
        write.PaymentReminders.AddRange(a, b);

        Assert.Equal(2, await write.SaveChangesAsync());
    }

    [Fact]
    public async Task Delete_Reminder_CascadesToAttachmentsAndNotifications()
    {
        await using var env = await CreateAsync();
        var reminder = ReminderFactory.Create();
        reminder.Attachments.Add(new Attachment
        {
            Id = Guid.NewGuid(), FileName = "a.pdf", StoredFileName = "a.pdf", FilePath = "Emails/x/a.pdf",
            FileSize = 10, CreatedDate = DateTime.UtcNow,
        });
        reminder.Notifications.Add(new NotificationHistory
        {
            Id = Guid.NewGuid(), NotificationType = NotificationType.Reminder,
            ScheduledDate = DateTime.UtcNow, Status = NotificationStatus.Pending,
        });
        await using (var write = await env.CreateContextAsync())
        {
            write.PaymentReminders.Add(reminder);
            await write.SaveChangesAsync();
        }

        await using (var delete = await env.CreateContextAsync())
        {
            delete.PaymentReminders.Remove(await delete.PaymentReminders.SingleAsync());
            await delete.SaveChangesAsync();
        }

        await using var check = await env.CreateContextAsync();
        Assert.Equal(0, await check.Attachments.CountAsync());
        Assert.Equal(0, await check.NotificationHistory.CountAsync());
    }

    [Fact]
    public async Task Save_AttachmentWithoutReminder_ViolatesForeignKey()
    {
        await using var env = await CreateAsync();
        await using var write = await env.CreateContextAsync();
        write.Attachments.Add(new Attachment
        {
            Id = Guid.NewGuid(), PaymentReminderId = Guid.NewGuid(), FileName = "a.pdf",
            StoredFileName = "a.pdf", FilePath = "x", CreatedDate = DateTime.UtcNow,
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => write.SaveChangesAsync());
    }

    [Fact]
    public async Task Save_DuplicateStoredFileNameForSameReminder_Throws()
    {
        await using var env = await CreateAsync();
        var reminder = ReminderFactory.Create();
        foreach (var _ in Enumerable.Range(0, 2))
            reminder.Attachments.Add(new Attachment
            {
                Id = Guid.NewGuid(), FileName = "a.pdf", StoredFileName = "a.pdf", FilePath = "x", CreatedDate = DateTime.UtcNow,
            });
        await using var write = await env.CreateContextAsync();
        write.PaymentReminders.Add(reminder);

        await Assert.ThrowsAsync<DbUpdateException>(() => write.SaveChangesAsync());
    }

    [Fact]
    public async Task Save_SameNotificationScheduledTwice_ViolatesDuplicateGuard()
    {
        await using var env = await CreateAsync();
        var reminder = ReminderFactory.Create();
        var when = new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc);
        foreach (var _ in Enumerable.Range(0, 2))
            reminder.Notifications.Add(new NotificationHistory
            {
                Id = Guid.NewGuid(), NotificationType = NotificationType.Reminder, ScheduledDate = when,
            });
        await using var write = await env.CreateContextAsync();
        write.PaymentReminders.Add(reminder);

        await Assert.ThrowsAsync<DbUpdateException>(() => write.SaveChangesAsync());
    }

    [Fact]
    public async Task Migrate_ExistingEmailReminder_SurvivesTheRecurringReminderMigration()
    {
        // A database from before repeating reminders existed, with an email reminder, an attachment and a notification in it.
        var env = new TestEnvironment();
        await using var _ = env;
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(env.Paths);
        var id = Guid.NewGuid();
        await using (var old = await env.CreateContextAsync())
        {
            var migrator = Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(old);
            await migrator.MigrateAsync("20261221060148_AddKeepNoticesOnScreen");
            var key = id.ToString().ToUpperInvariant();
            await old.Database.ExecuteSqlAsync(
                $"INSERT INTO PaymentReminders (Id, Subject, Recipients, OriginalEmailPath, DueDate, ReminderDate, ReminderPreference, Status, ImportedDate, CreatedDate, ModifiedDate) VALUES ({key}, 'Old invoice', '[]', 'Emails/2026/12/x/original.msg', '2026-12-31', '2026-12-31', 0, 0, '2026-12-10 09:00:00', '2026-12-10 09:00:00', '2026-12-10 09:00:00')");
        }

        await env.InitializeDatabaseAsync();

        await using var read = await env.CreateContextAsync();
        var loaded = await read.PaymentReminders.SingleAsync();
        Assert.Equal("Old invoice", loaded.Subject);
        Assert.Equal("Emails/2026/12/x/original.msg", loaded.OriginalEmailPath);
        Assert.Equal(RecurrenceType.None, loaded.Recurrence);
        Assert.Equal(0, loaded.MissedCount);
        Assert.False(loaded.IsRecurring);
    }
}
