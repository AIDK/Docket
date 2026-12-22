using Docket.Core.Entities;
using Docket.Core.Notifications;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Infrastructure.Notifications;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Reminders;
using Docket.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using static Docket.IntegrationTests.Support.RollerFactory;

namespace Docket.IntegrationTests.Reminders;

public sealed class RecurringReminderServiceTests : IAsyncLifetime
{
    // Tuesday 22 December 2026, 10:00 UTC.
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));
    private readonly TestEnvironment _env = new();
    private readonly string _scratch = Path.Combine(Path.GetTempPath(), "docket-recurring-src", Guid.NewGuid().ToString("N"));
    private ReminderService _service = null!;

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
        Directory.CreateDirectory(_scratch);
        var changes = new ReminderChangeNotifier();
        _service = new ReminderService(
            _env.Get<IDbContextFactory<DocketDbContext>>(), _env.Get<ISettingsService>(), _env.Paths, _clock, changes,
            RollerFor(_env, _clock, changes), NullLogger<ReminderService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _env.DisposeAsync();
        if (Directory.Exists(_scratch))
            Directory.Delete(_scratch, recursive: true);
    }

    private static ReminderInput Input(RecurrenceType type = RecurrenceType.Monthly, int day = 22, string title = "Pay rent")
        => new(null, ReminderPreference.OnDueDate, null, null, "monthly note", type, day, title);

    private string WriteFile(string name, string content = "data")
    {
        var path = Path.Combine(_scratch, name);
        File.WriteAllText(path, content);
        return path;
    }

    private async Task<PaymentReminder> SeedAsync(RecurrenceType type, int day, DateOnly due)
    {
        var reminder = ReminderTransitions.CreateRecurring(Input(type, day), due, DateTime.UtcNow);
        reminder.DueDate = due;
        reminder.ReminderDate = due;
        await using var db = await _env.CreateContextAsync();
        db.PaymentReminders.Add(reminder);
        await db.SaveChangesAsync();
        return reminder;
    }

    [Fact]
    public async Task CreateRecurringAsync_WithAttachments_StoresRecordAndCopiesFiles()
    {
        var created = await _service.CreateRecurringAsync(Input(), [WriteFile("rent.pdf"), WriteFile("budget.xlsx")]);

        var loaded = await _service.GetAsync(created.Id);
        Assert.NotNull(loaded);
        Assert.True(loaded.IsRecurring);
        Assert.Null(loaded.OriginalEmailPath);
        Assert.Equal(new DateOnly(2026, 12, 22), loaded.DueDate);
        Assert.Equal(2, loaded.Attachments.Count);
        foreach (var attachment in loaded.Attachments)
            Assert.True(File.Exists(Path.Combine(_env.Paths.Root, attachment.FilePath.Replace('/', Path.DirectorySeparatorChar))));
    }

    [Fact]
    public async Task CreateRecurringAsync_TwoFilesWithTheSameName_KeepsBoth()
    {
        Directory.CreateDirectory(Path.Combine(_scratch, "a"));
        Directory.CreateDirectory(Path.Combine(_scratch, "b"));
        var one = Path.Combine(_scratch, "a", "invoice.pdf");
        var two = Path.Combine(_scratch, "b", "invoice.pdf");
        File.WriteAllText(one, "1");
        File.WriteAllText(two, "2");

        var created = await _service.CreateRecurringAsync(Input(), [one, two]);

        Assert.Equal(2, created.Attachments.Select(a => a.StoredFileName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public async Task CreateRecurringAsync_MissingFile_ThrowsAndKeepsNothing()
    {
        await Assert.ThrowsAsync<InvalidReminderOperationException>(
            () => _service.CreateRecurringAsync(Input(), [WriteFile("ok.pdf"), Path.Combine(_scratch, "missing.pdf")]));

        Assert.Empty(await _service.ListAsync(ReminderView.All));
        Assert.Empty(Directory.EnumerateFiles(_env.Paths.EmailsDirectory, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task CreateRecurringAsync_InvalidInput_Throws()
        => await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _service.CreateRecurringAsync(Input(title: " "), []));

    [Fact]
    public async Task CreateRecurringAsync_TwoReminders_BothSaveWithoutContentHash()
    {
        await _service.CreateRecurringAsync(Input(title: "One"), []);
        await _service.CreateRecurringAsync(Input(title: "Two"), []);

        Assert.Equal(2, (await _service.ListAsync(ReminderView.All)).Count);
    }

    [Fact]
    public async Task AddAttachmentsAsync_OnARecurringReminder_AddsFiles()
    {
        var created = await _service.CreateRecurringAsync(Input(), [WriteFile("first.pdf")]);

        var added = await _service.AddAttachmentsAsync(created.Id, [WriteFile("second.xlsx")]);

        Assert.Single(added);
        Assert.Equal(2, (await _service.GetAsync(created.Id))!.Attachments.Count);
    }

    [Fact]
    public async Task MarkDoneAsync_MovesToNextMonthAndKeepsHistory()
    {
        var created = await _service.CreateRecurringAsync(Input(), []);

        var done = await _service.MarkDoneAsync(created.Id);

        Assert.Equal(ReminderStatus.Pending, done.Status);
        Assert.Equal(new DateOnly(2027, 1, 22), done.DueDate);
        var loaded = await _service.GetAsync(created.Id);
        var history = Assert.Single(loaded!.Occurrences);
        Assert.Equal(OccurrenceOutcome.Done, history.Outcome);
        Assert.Equal(new DateOnly(2026, 12, 22), history.DueDate);
        Assert.Empty(await _service.ListAsync(ReminderView.DueToday));
        Assert.Single(await _service.ListAsync(ReminderView.Upcoming));
    }

    [Fact]
    public async Task MarkDoneAsync_ScreenShowsAnOlderOccurrence_ThrowsAndChangesNothing()
    {
        var seeded = await SeedAsync(RecurrenceType.Monthly, 15, new DateOnly(2026, 11, 15)); // rolls to 15 Dec when read

        await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _service.MarkDoneAsync(seeded.Id, new DateOnly(2026, 11, 15)));

        var loaded = await _service.GetAsync(seeded.Id);
        Assert.Equal(new DateOnly(2026, 12, 15), loaded!.DueDate);
        Assert.DoesNotContain(loaded.Occurrences, o => o.Outcome == OccurrenceOutcome.Done);
    }

    [Fact]
    public async Task MarkPaidAsync_StaleNoticeForARecurringReminder_ThrowsAndChangesNothing()
    {
        var seeded = await SeedAsync(RecurrenceType.Monthly, 15, new DateOnly(2026, 11, 15));

        await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _service.MarkPaidAsync(seeded.Id, new DateOnly(2026, 11, 15)));

        Assert.Equal(new DateOnly(2026, 12, 15), (await _service.GetAsync(seeded.Id))!.DueDate);
    }

    [Fact]
    public async Task SnoozeAsync_WeeklyReminderOneWeek_EndsBeforeTheNextOccurrence()
    {
        var created = await _service.CreateRecurringAsync(Input(RecurrenceType.Weekly, 2), []); // due today, Tuesday 22 Dec

        var snoozed = await _service.SnoozeAsync(created.Id, SnoozeOption.InOneWeek);

        Assert.Equal(new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc), snoozed.SnoozedUntil!.Value.ToUniversalTime());
    }

    [Fact]
    public async Task SnoozeAsync_NextOccurrenceIsTomorrow_Throws()
    {
        var seeded = await SeedAsync(RecurrenceType.Weekly, 3, new DateOnly(2026, 12, 16)); // Wednesday 16th, still overdue; its next occurrence is tomorrow
        await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _service.SnoozeAsync(seeded.Id, SnoozeOption.Tomorrow));
    }

    [Fact]
    public async Task MarkPaidAsync_OnARecurringReminder_ActsAsDone()
    {
        var created = await _service.CreateRecurringAsync(Input(), []);

        var result = await _service.MarkPaidAsync(created.Id);

        Assert.True(result.IsRecurring);
        Assert.Equal(ReminderStatus.Pending, result.Status);
        Assert.Equal(new DateOnly(2027, 1, 22), result.DueDate);
    }

    [Fact]
    public async Task ListAsync_MissedOccurrence_IsOverdueAndCountedUntilTheNextOneArrives()
    {
        await SeedAsync(RecurrenceType.Monthly, 20, new DateOnly(2026, 12, 20));

        var counts = await _service.CountsAsync();
        var overdue = await _service.ListAsync(ReminderView.Overdue);

        Assert.Equal(1, counts.Overdue);
        var row = Assert.Single(overdue);
        Assert.Equal(new DateOnly(2026, 12, 20), row.DueDate);
        Assert.Equal(0, row.MissedCount);
    }

    [Fact]
    public async Task ListAsync_NextOccurrenceArrived_RollsOverAndRecordsMissed()
    {
        var seeded = await SeedAsync(RecurrenceType.Weekly, 2, new DateOnly(2026, 12, 8)); // Tuesdays; 8th and 15th missed, today the 22nd is current

        var upcoming = await _service.ListAsync(ReminderView.DueToday);
        var detail = await _service.GetAsync(seeded.Id);

        var row = Assert.Single(upcoming);
        Assert.Equal(new DateOnly(2026, 12, 22), row.DueDate);
        Assert.Equal(2, row.MissedCount);
        Assert.Equal(2, detail!.Occurrences.Count(o => o.Outcome == OccurrenceOutcome.Missed));
        Assert.Equal(0, (await _service.CountsAsync()).Overdue);
    }

    [Fact]
    public async Task ListAsync_CalledTwice_DoesNotRecordTheMissOccurrenceAgain()
    {
        var seeded = await SeedAsync(RecurrenceType.Monthly, 22, new DateOnly(2026, 11, 22));

        await _service.ListAsync(ReminderView.All);
        await _service.ListAsync(ReminderView.All);

        Assert.Single((await _service.GetAsync(seeded.Id))!.Occurrences);
    }

    [Fact]
    public async Task RecentActivityAsync_RecurringReminder_IsNamedByItsTitle()
    {
        await _service.CreateRecurringAsync(Input(title: "Pay rent"), []);

        var activity = await _service.RecentActivityAsync(5);

        Assert.Equal("Pay rent", Assert.Single(activity).Who);
    }

    [Fact]
    public async Task ArchiveAsync_StopRepeating_RemovesFromTheWorkingLists()
    {
        var created = await _service.CreateRecurringAsync(Input(), []);

        await _service.ArchiveAsync([created.Id]);

        Assert.Empty(await _service.ListAsync(ReminderView.All));
        Assert.Single(await _service.ListAsync(ReminderView.Archive));
    }

    [Fact]
    public async Task RestoreAsync_ArchivedRecurringReminder_ResumesFromTheNextOccurrenceWithoutMisses()
    {
        var seeded = await SeedAsync(RecurrenceType.Monthly, 5, new DateOnly(2026, 10, 5));
        await _service.ArchiveAsync([seeded.Id]);

        await _service.RestoreAsync(seeded.Id);
        var loaded = await _service.GetAsync(seeded.Id);

        Assert.Equal(ReminderStatus.Pending, loaded!.Status);
        Assert.Equal(new DateOnly(2027, 1, 5), loaded.DueDate); // nothing was missed while it was archived
        Assert.Equal(0, loaded.MissedCount);
        Assert.Empty(loaded.Occurrences);
    }

    [Fact]
    public async Task DeleteAsync_ArchivedRecurringReminder_RemovesRecordAndFiles()
    {
        var created = await _service.CreateRecurringAsync(Input(), [WriteFile("x.pdf")]);
        var folder = Path.GetDirectoryName(Path.GetDirectoryName(Path.Combine(_env.Paths.Root, created.Attachments[0].FilePath.Replace('/', Path.DirectorySeparatorChar))))!;
        Assert.True(Directory.Exists(folder));
        await _service.ArchiveAsync([created.Id]);

        var filesRemoved = await _service.DeleteAsync(created.Id);

        Assert.True(filesRemoved);
        Assert.False(Directory.Exists(folder));
        Assert.Null(await _service.GetAsync(created.Id));
    }

    [Fact]
    public async Task QuarantineOrphanedFoldersAsync_RecurringReminderFolder_IsLeftAlone()
    {
        var created = await _service.CreateRecurringAsync(Input(), [WriteFile("keep.pdf")]);
        _clock.Advance(TimeSpan.FromHours(3)); // past the grace period

        var moved = await _service.QuarantineOrphanedFoldersAsync();

        Assert.Equal(0, moved);
        Assert.True(File.Exists(Path.Combine(_env.Paths.Root, created.Attachments[0].FilePath.Replace('/', Path.DirectorySeparatorChar))));
    }

    [Fact]
    public async Task EditAsync_RecurringReminder_ChangesTitleNotesAndSchedule()
    {
        var created = await _service.CreateRecurringAsync(Input(), []);

        var edited = await _service.EditAsync(created.Id, new ReminderInput(null, ReminderPreference.OneDayBefore, null, null, "new", RecurrenceType.Weekly, 5, "Weekly report"));

        Assert.Equal("Weekly report", edited.Subject);
        Assert.Equal(RecurrenceType.Weekly, edited.Recurrence);
        Assert.Equal(new DateOnly(2026, 12, 25), edited.DueDate); // Friday
        Assert.Equal(new DateOnly(2026, 12, 24), edited.ReminderDate);
    }
}

public sealed class RecurringNotificationTests : IAsyncLifetime
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));
    private readonly TestEnvironment _env = new();
    private readonly RecordingSink _sink = new();

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    private NotificationEngine Engine()
        => new(_env.Get<IDbContextFactory<DocketDbContext>>(), _env.Get<ISettingsService>(), _sink,
            RollerFor(_env, _clock, new ReminderChangeNotifier()), _clock, NullLogger<NotificationEngine>.Instance);

    private async Task<PaymentReminder> SeedAsync(RecurrenceType type, int day, DateOnly due)
    {
        var reminder = ReminderTransitions.CreateRecurring(
            new ReminderInput(null, ReminderPreference.OnDueDate, null, null, null, type, day, "Pay rent"), due, DateTime.UtcNow);
        reminder.DueDate = due;
        reminder.ReminderDate = due;
        await using var db = await _env.CreateContextAsync();
        db.PaymentReminders.Add(reminder);
        await db.SaveChangesAsync();
        return reminder;
    }

    [Fact]
    public async Task EvaluateAsync_RecurringReminderDue_DeliversItAsRecurring()
    {
        await SeedAsync(RecurrenceType.Monthly, 22, new DateOnly(2026, 12, 22));

        await Engine().EvaluateAsync("test", CancellationToken.None);

        var item = Assert.Single(Assert.Single(_sink.Batches).Items);
        Assert.True(item.IsRecurring);
        Assert.Equal("Pay rent", item.Subject);
    }

    [Fact]
    public async Task EvaluateAsync_MissedRecurringReminder_SendsDailyOverdueNoticesLikeAnInvoice()
    {
        await SeedAsync(RecurrenceType.Monthly, 15, new DateOnly(2026, 12, 15));

        await Engine().EvaluateAsync("test", CancellationToken.None);

        var item = Assert.Single(Assert.Single(_sink.Batches).Items);
        Assert.Equal(NotificationType.Overdue, item.Type);
        Assert.Equal(-7, item.DaysUntilDue);
    }

    [Fact]
    public async Task EvaluateAsync_NextOccurrenceArrivesWhileOverdue_RollsOverAndNotifiesTheNewOccurrence()
    {
        var seeded = await SeedAsync(RecurrenceType.Weekly, 2, new DateOnly(2026, 12, 15)); // Tuesday 15th missed; today Tuesday 22nd

        await Engine().EvaluateAsync("test", CancellationToken.None);

        var item = Assert.Single(Assert.Single(_sink.Batches).Items);
        Assert.Equal(NotificationType.Reminder, item.Type);
        Assert.Equal(0, item.DaysUntilDue);
        await using var db = await _env.CreateContextAsync();
        var loaded = await db.PaymentReminders.Include(r => r.Occurrences).SingleAsync(r => r.Id == seeded.Id);
        Assert.Equal(new DateOnly(2026, 12, 22), loaded.DueDate);
        Assert.Equal(1, loaded.MissedCount);
        Assert.Equal(OccurrenceOutcome.Missed, Assert.Single(loaded.Occurrences).Outcome);
    }

    private sealed record Batch(IReadOnlyList<NotificationItem> Items, bool AsDigest);

    private sealed class RecordingSink : INotificationSink
    {
        public List<Batch> Batches { get; } = [];

        public Task<DeliveryResult> DeliverAsync(IReadOnlyList<NotificationItem> items, bool asDigest, CancellationToken cancellationToken)
        {
            Batches.Add(new Batch(items, asDigest));
            return Task.FromResult(DeliveryResult.Sent());
        }
    }
}
