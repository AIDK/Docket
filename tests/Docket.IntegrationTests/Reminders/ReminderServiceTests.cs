using Docket.Core.Entities;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Reminders;
using Docket.IntegrationTests.Support;
using static Docket.IntegrationTests.Support.RollerFactory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Docket.IntegrationTests.Reminders;

public sealed class ReminderServiceTests : IAsyncLifetime
{
    // 2026-12-18 10:00 UTC; with the fixed UTC zone, "today" is 18 December.
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private readonly TestEnvironment _env = new();
    private readonly ReminderChangeNotifier _changes = new();
    private ReminderService _service = null!;
    private static readonly DateOnly Today = new(2026, 12, 18);

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
        _service = new ReminderService(
            _env.Get<IDbContextFactory<DocketDbContext>>(),
            _env.Get<ISettingsService>(),
            _env.Paths,
            _clock,
            _changes,
            RollerFor(_env, _clock, _changes),
            NullLogger<ReminderService>.Instance);
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    private async Task<PaymentReminder> AddAsync(DateOnly due, ReminderStatus status = ReminderStatus.Pending, string? subject = null, string? emailFolder = null)
    {
        var reminder = ReminderFactory.Create();
        reminder.Subject = subject ?? reminder.Subject;
        reminder.DueDate = due;
        reminder.Status = status;
        if (status == ReminderStatus.Paid)
            reminder.CompletedDate = new DateTime(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);
        if (status == ReminderStatus.Cancelled)
            reminder.ArchivedDate = new DateTime(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc);
        if (emailFolder is not null)
            reminder.OriginalEmailPath = $"{emailFolder}/original.msg";
        reminder.Attachments.Add(new Attachment
        {
            Id = Guid.NewGuid(),
            PaymentReminderId = reminder.Id,
            FileName = "a.pdf",
            StoredFileName = "a.pdf",
            FilePath = $"{emailFolder ?? "Emails/x"}/attachments/a.pdf",
            FileSize = 3,
            CreatedDate = reminder.CreatedDate,
        });

        await using var db = await _env.CreateContextAsync();
        db.PaymentReminders.Add(reminder);
        await db.SaveChangesAsync();
        return reminder;
    }

    [Fact]
    public async Task ListAsync_EachView_ReturnsOnlyItsReminders()
    {
        var dueToday = await AddAsync(Today);
        var upcoming = await AddAsync(Today.AddDays(5));
        var overdue = await AddAsync(Today.AddDays(-3));
        var paid = await AddAsync(Today.AddDays(-9), ReminderStatus.Paid);
        var archived = await AddAsync(Today.AddDays(-40), ReminderStatus.Cancelled);

        async Task<HashSet<Guid>> Ids(ReminderView view) => (await _service.ListAsync(view)).Select(r => r.Id).ToHashSet();

        Assert.Equal([dueToday.Id], await Ids(ReminderView.DueToday));
        Assert.Equal([upcoming.Id], await Ids(ReminderView.Upcoming));
        Assert.Equal([overdue.Id], await Ids(ReminderView.Overdue));
        Assert.Equal([paid.Id], await Ids(ReminderView.Paid));
        Assert.Equal([archived.Id], await Ids(ReminderView.Archive));
        Assert.Equal([dueToday.Id, upcoming.Id, overdue.Id, paid.Id], await Ids(ReminderView.All));
    }

    [Fact]
    public async Task CountsAsync_MatchesTheListsAndIgnoresPaidAndArchived()
    {
        await AddAsync(Today);
        await AddAsync(Today.AddDays(2));
        await AddAsync(Today.AddDays(9));
        await AddAsync(Today.AddDays(-3));
        await AddAsync(Today.AddDays(-3), ReminderStatus.Paid);
        await AddAsync(Today, ReminderStatus.Cancelled);

        var counts = await _service.CountsAsync();

        Assert.Equal(new ReminderCounts(DueToday: 1, Upcoming: 2, Overdue: 1), counts);
        Assert.Equal(counts.Upcoming, (await _service.ListAsync(ReminderView.Upcoming)).Count);
    }

    [Fact]
    public async Task CountsAsync_NextDay_MovesDueTodayToOverdue()
    {
        await AddAsync(Today);
        _clock.Advance(TimeSpan.FromDays(1));

        Assert.Equal(new ReminderCounts(0, 0, 1), await _service.CountsAsync());
    }

    [Fact]
    public async Task ChangingReminders_RaisesChangedForEachKindOfChange()
    {
        var first = await AddAsync(Today.AddDays(1));
        var second = await AddAsync(Today.AddDays(2));
        var raised = 0;
        _changes.Changed += (_, _) => raised++;

        await _service.MarkPaidAsync(first.Id);
        await _service.ArchiveAsync([second.Id]);
        await _service.DeleteAsync(second.Id);

        Assert.Equal(3, raised);
    }

    [Fact]
    public async Task ListAsync_Views_AgreeWithTheCoreRules()
    {
        var all = new[]
        {
            await AddAsync(Today), await AddAsync(Today.AddDays(1)), await AddAsync(Today.AddDays(-1)),
            await AddAsync(Today, ReminderStatus.Paid), await AddAsync(Today, ReminderStatus.Cancelled),
        };

        foreach (var view in Enum.GetValues<ReminderView>())
        {
            var expected = all.Where(r => ReminderRules.IsInView(r, view, Today)).Select(r => r.Id).Order();
            var actual = (await _service.ListAsync(view)).Select(r => r.Id).Order();
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public async Task ListAsync_NextDay_MovesDueTodayToOverdueWithoutAnyWrite()
    {
        var reminder = await AddAsync(Today);
        Assert.Single(await _service.ListAsync(ReminderView.DueToday));

        _clock.Advance(TimeSpan.FromDays(1));

        Assert.Empty(await _service.ListAsync(ReminderView.DueToday));
        Assert.Equal(reminder.Id, Assert.Single(await _service.ListAsync(ReminderView.Overdue)).Id);
    }

    [Fact]
    public async Task ListAsync_OpenViews_AreOrderedBySoonestDueDate()
    {
        var late = await AddAsync(Today.AddDays(9));
        var soon = await AddAsync(Today.AddDays(2));
        var mid = await AddAsync(Today.AddDays(5));

        Assert.Equal([soon.Id, mid.Id, late.Id], (await _service.ListAsync(ReminderView.Upcoming)).Select(r => r.Id));
    }

    [Fact]
    public async Task GetAsync_Existing_LoadsAttachments()
    {
        var reminder = await AddAsync(Today);
        var loaded = await _service.GetAsync(reminder.Id);
        Assert.Single(loaded!.Attachments);
    }

    [Fact]
    public async Task GetAsync_Missing_ReturnsNull()
        => Assert.Null(await _service.GetAsync(Guid.NewGuid()));

    [Fact]
    public async Task MarkPaidAsync_ThenReopenAsync_RoundTripsAndPersists()
    {
        var reminder = await AddAsync(Today.AddDays(-2));

        await _service.MarkPaidAsync(reminder.Id);
        var paid = await _service.GetAsync(reminder.Id);
        Assert.Equal(ReminderStatus.Paid, paid!.Status);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, paid.CompletedDate);

        await _service.ReopenAsync(reminder.Id);
        var reopened = await _service.GetAsync(reminder.Id);
        Assert.Equal(ReminderStatus.Pending, reopened!.Status);
        Assert.Null(reopened.CompletedDate);
    }

    [Fact]
    public async Task MarkPaidAsync_AlreadyPaid_ThrowsAndChangesNothing()
    {
        var reminder = await AddAsync(Today, ReminderStatus.Paid);
        var before = (await _service.GetAsync(reminder.Id))!.CompletedDate;

        await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _service.MarkPaidAsync(reminder.Id));

        Assert.Equal(before, (await _service.GetAsync(reminder.Id))!.CompletedDate);
    }

    [Fact]
    public async Task MarkPaidAsync_MissingReminder_ThrowsFriendlyError()
    {
        var ex = await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _service.MarkPaidAsync(Guid.NewGuid()));
        Assert.Contains("no longer exists", ex.Message);
    }

    [Fact]
    public async Task EditAsync_ChangesFieldsAndResolvesReminderDate()
    {
        var reminder = await AddAsync(Today.AddDays(5));

        await _service.EditAsync(reminder.Id, new ReminderInput(Today.AddDays(20), ReminderPreference.SevenDaysBefore, null, "New supplier", "New note"));

        var saved = (await _service.GetAsync(reminder.Id))!;
        Assert.Equal(Today.AddDays(20), saved.DueDate);
        Assert.Equal(Today.AddDays(13), saved.ReminderDate);
        Assert.Equal(ReminderPreference.SevenDaysBefore, saved.ReminderPreference);
        Assert.Equal("New supplier", saved.SupplierName);
        Assert.Equal("New note", saved.Notes);
    }

    [Fact]
    public async Task SnoozeAsync_Tomorrow_StoresTomorrowAtTheNotifyTime()
    {
        var reminder = await AddAsync(Today);

        await _service.SnoozeAsync(reminder.Id, SnoozeOption.Tomorrow);

        // Default notify time is 09:00; the fixed zone is UTC.
        Assert.Equal(new DateTime(2026, 12, 19, 9, 0, 0, DateTimeKind.Utc), (await _service.GetAsync(reminder.Id))!.SnoozedUntil);
    }

    [Fact]
    public async Task ClearSnoozeAsync_RemovesTheSnooze()
    {
        var reminder = await AddAsync(Today);
        await _service.SnoozeAsync(reminder.Id, SnoozeOption.InOneWeek);

        await _service.ClearSnoozeAsync(reminder.Id);

        Assert.Null((await _service.GetAsync(reminder.Id))!.SnoozedUntil);
    }

    [Fact]
    public async Task KeepOverdueAsync_UsesTheConfiguredDays()
    {
        var settings = _env.Get<ISettingsService>();
        var current = await settings.GetAsync();
        current.LongOverdueDays = 45;
        await settings.SaveAsync(current);
        var reminder = await AddAsync(Today.AddDays(-60));

        await _service.KeepOverdueAsync(reminder.Id);

        Assert.Equal(Today.AddDays(45), (await _service.GetAsync(reminder.Id))!.OverduePromptSnoozedUntil);
    }

    [Fact]
    public async Task ArchiveAsync_Several_ArchivesPendingAndPaidAndSkipsArchivedAndMissing()
    {
        var pending = await AddAsync(Today.AddDays(-1));
        var paid = await AddAsync(Today, ReminderStatus.Paid);
        var already = await AddAsync(Today, ReminderStatus.Cancelled);

        var count = await _service.ArchiveAsync([pending.Id, paid.Id, already.Id, Guid.NewGuid()]);

        Assert.Equal(2, count);
        Assert.Equal(3, (await _service.ListAsync(ReminderView.Archive)).Count);
        Assert.Empty(await _service.ListAsync(ReminderView.Overdue));
    }

    [Fact]
    public async Task ArchiveAsync_EmptySelection_ReturnsZero()
        => Assert.Equal(0, await _service.ArchiveAsync([]));

    [Fact]
    public async Task RestoreAsync_ArchivedPaid_ComesBackPaid()
    {
        var paid = await AddAsync(Today, ReminderStatus.Paid);
        await _service.ArchiveAsync([paid.Id]);

        await _service.RestoreAsync(paid.Id);

        Assert.Equal(ReminderStatus.Paid, (await _service.GetAsync(paid.Id))!.Status);
    }

    [Fact]
    public async Task DeleteAsync_Archived_RemovesRecordAttachmentsAndFolder()
    {
        var folder = "Emails/2026/12/abc";
        var reminder = await AddAsync(Today, ReminderStatus.Cancelled, emailFolder: folder);
        var disk = Path.Combine(_env.Paths.Root, "Emails", "2026", "12", "abc");
        Directory.CreateDirectory(Path.Combine(disk, "attachments"));
        await File.WriteAllTextAsync(Path.Combine(disk, "original.msg"), "x");
        await File.WriteAllTextAsync(Path.Combine(disk, "attachments", "a.pdf"), "x");

        Assert.True(await _service.DeleteAsync(reminder.Id));

        Assert.Null(await _service.GetAsync(reminder.Id));
        Assert.False(Directory.Exists(disk));
        await using var db = await _env.CreateContextAsync();
        Assert.Empty(await db.Attachments.Where(a => a.PaymentReminderId == reminder.Id).ToListAsync());
    }

    [Fact]
    public async Task DeleteAsync_NotArchived_ThrowsAndKeepsEverything()
    {
        var reminder = await AddAsync(Today);
        await Assert.ThrowsAsync<InvalidReminderOperationException>(() => _service.DeleteAsync(reminder.Id));
        Assert.NotNull(await _service.GetAsync(reminder.Id));
    }

    [Fact]
    public async Task DeleteAsync_StoredPathEscapesDataDirectory_DeletesRecordButNoFilesOutside()
    {
        var outside = Path.Combine(Path.GetTempPath(), "docket-tests-outside-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(outside, "original.msg"), "x");
            var reminder = await AddAsync(Today, ReminderStatus.Cancelled);
            await using (var db = await _env.CreateContextAsync())
            {
                var tracked = await db.PaymentReminders.SingleAsync(r => r.Id == reminder.Id);
                tracked.OriginalEmailPath = Path.GetRelativePath(_env.Paths.Root, outside).Replace('\\', '/') + "/original.msg";
                Assert.StartsWith("..", tracked.OriginalEmailPath);
                await db.SaveChangesAsync();
            }

            await _service.DeleteAsync(reminder.Id);

            Assert.Null(await _service.GetAsync(reminder.Id));
            Assert.True(File.Exists(Path.Combine(outside, "original.msg")));
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    [Fact]
    public async Task DeleteAsync_StoredPathTooShort_DoesNotDeleteOtherRemindersFolders()
    {
        var other = Path.Combine(_env.Paths.Root, "Emails", "2026", "12", "other");
        Directory.CreateDirectory(other);
        await File.WriteAllTextAsync(Path.Combine(other, "original.msg"), "x");
        var reminder = await AddAsync(Today, ReminderStatus.Cancelled, emailFolder: "Emails/2026");

        Assert.False(await _service.DeleteAsync(reminder.Id)); // files were deliberately left

        Assert.Null(await _service.GetAsync(reminder.Id));
        Assert.True(File.Exists(Path.Combine(other, "original.msg")));
    }

    [Fact]
    public async Task ListAsync_DoesNotLoadBodyOrRecipients()
    {
        var reminder = ReminderFactory.Create();
        reminder.EmailBody = "secret body";
        await using (var db = await _env.CreateContextAsync())
        {
            db.PaymentReminders.Add(reminder);
            await db.SaveChangesAsync();
        }

        var listed = Assert.Single(await _service.ListAsync(ReminderView.All));

        Assert.Null(listed.EmailBody);
        Assert.Empty(listed.Recipients);
        Assert.Equal(reminder.Subject, listed.Subject);
    }

    private string MakeFolder(string year, string month, string name, bool old = true)
    {
        var folder = Path.Combine(_env.Paths.EmailsDirectory, year, month, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "original.msg"), "x");
        // The service clock is fixed in the past of the real clock, so "old" means older than the grace period before it.
        Directory.SetLastWriteTimeUtc(folder, old ? _clock.GetUtcNow().UtcDateTime.AddDays(-2) : _clock.GetUtcNow().UtcDateTime);
        return folder;
    }

    [Fact]
    public async Task QuarantineOrphanedFoldersAsync_MovesOnlyFoldersNoReminderOwns()
    {
        var owned = await AddAsync(Today);
        var ownedFolder = MakeFolder("2026", "12", owned.Id.ToString("N"));
        var orphanId = Guid.NewGuid().ToString("N");
        var orphan = MakeFolder("2026", "12", orphanId);
        var notOurs = MakeFolder("2026", "12", "my-notes"); // not named like an import id

        var moved = await _service.QuarantineOrphanedFoldersAsync();

        Assert.Equal(1, moved);
        Assert.False(Directory.Exists(orphan));
        Assert.True(File.Exists(Path.Combine(_env.Paths.OrphanedDirectory, orphanId, "original.msg"))); // moved, not deleted
        Assert.True(Directory.Exists(ownedFolder));
        Assert.True(Directory.Exists(notOurs));
    }

    [Fact]
    public async Task QuarantineOrphanedFoldersAsync_RecentFolder_IsLeftAlone()
    {
        var recent = MakeFolder("2026", "12", Guid.NewGuid().ToString("N"), old: false);

        Assert.Equal(0, await _service.QuarantineOrphanedFoldersAsync());

        Assert.True(Directory.Exists(recent));
    }

    [Fact]
    public async Task QuarantineOrphanedFoldersAsync_SameIdTwice_KeepsBothCopies()
    {
        var id = Guid.NewGuid().ToString("N");
        MakeFolder("2026", "11", id);
        MakeFolder("2026", "12", id);

        Assert.Equal(2, await _service.QuarantineOrphanedFoldersAsync());

        Assert.Equal(2, Directory.GetDirectories(_env.Paths.OrphanedDirectory).Length);
    }

    [Fact]
    public async Task QuarantineOrphanedFoldersAsync_RemovesMonthAndYearFoldersThatBecomeEmpty()
    {
        MakeFolder("2025", "03", Guid.NewGuid().ToString("N"));

        await _service.QuarantineOrphanedFoldersAsync();

        Assert.False(Directory.Exists(Path.Combine(_env.Paths.EmailsDirectory, "2025")));
        Assert.True(Directory.Exists(_env.Paths.EmailsDirectory));
    }

    [Fact]
    public async Task QuarantineOrphanedFoldersAsync_NothingStored_ReturnsZero()
        => Assert.Equal(0, await _service.QuarantineOrphanedFoldersAsync());

    [Fact]
    public async Task DeleteAsync_FolderAlreadyGone_StillDeletesTheRecord()
    {
        var reminder = await AddAsync(Today, ReminderStatus.Cancelled, emailFolder: "Emails/2026/12/gone");
        await _service.DeleteAsync(reminder.Id);
        Assert.Null(await _service.GetAsync(reminder.Id));
    }

    [Fact]
    public async Task RecentActivityAsync_MixedEvents_ReturnsNewestFirstAcrossKinds()
    {
        var a = await AddAsync(Today.AddDays(3), subject: "A");
        var b = await AddAsync(Today.AddDays(4), ReminderStatus.Paid, subject: "B");
        await using (var db = await _env.CreateContextAsync())
        {
            var ra = await db.PaymentReminders.SingleAsync(r => r.Id == a.Id);
            var rb = await db.PaymentReminders.SingleAsync(r => r.Id == b.Id);
            ra.ImportedDate = new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
            rb.ImportedDate = new DateTime(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc);
            rb.CompletedDate = new DateTime(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);
            db.NotificationHistory.Add(new NotificationHistory
            {
                Id = Guid.NewGuid(), PaymentReminderId = a.Id, ScheduledDate = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc),
                SentDate = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc), Status = NotificationStatus.Sent,
            });
            db.NotificationHistory.Add(new NotificationHistory
            {
                Id = Guid.NewGuid(), PaymentReminderId = a.Id, ScheduledDate = new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc),
                Status = NotificationStatus.Failed,
            });
            await db.SaveChangesAsync();
        }

        var activity = await _service.RecentActivityAsync(10);

        Assert.Equal([ActivityKind.ReminderSent, ActivityKind.MarkedPaid, ActivityKind.Registered, ActivityKind.Registered],
            activity.Select(x => x.Kind).ToArray());
        Assert.Equal(a.Id, activity[0].ReminderId);
        Assert.Equal(2, (await _service.RecentActivityAsync(2)).Count);
    }
}
