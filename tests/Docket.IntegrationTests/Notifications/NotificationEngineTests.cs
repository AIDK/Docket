using Docket.Core.Reminders;
using Docket.Core.Entities;
using Docket.Core.Notifications;
using Docket.Core.Settings;
using Docket.Infrastructure.Notifications;
using Docket.Infrastructure.Persistence;
using Docket.IntegrationTests.Support;
using static Docket.IntegrationTests.Support.RollerFactory;
using Microsoft.EntityFrameworkCore;

namespace Docket.IntegrationTests.Notifications;

public sealed class NotificationEngineTests : IAsyncLifetime
{
    // 2026-12-18 10:00 UTC (UTC zone), after the default 09:00 notification time.
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private readonly TestEnvironment _env = new();
    private readonly RecordingSink _sink = new();
    private readonly CapturingLoggerProvider _logs = new();
    private static readonly DateOnly Today = new(2026, 12, 18);

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    private NotificationEngine CreateEngine(INotificationSink? sink = null)
        => new(
            _env.Get<IDbContextFactory<DocketDbContext>>(),
            _env.Get<ISettingsService>(),
            sink ?? _sink,
            RollerFor(_env, _clock, new ReminderChangeNotifier()),
            _clock,
            new CapturingLogger<NotificationEngine>(_logs));

    private async Task<PaymentReminder> AddAsync(
        DateOnly due, DateOnly? reminderDate = null, ReminderStatus status = ReminderStatus.Pending, DateTime? snoozedUntil = null, string? subject = null)
    {
        var reminder = ReminderFactory.Create();
        reminder.Subject = subject ?? reminder.Subject;
        reminder.DueDate = due;
        reminder.ReminderDate = reminderDate ?? due;
        reminder.Status = status;
        reminder.SnoozedUntil = snoozedUntil;
        reminder.EmailBody = "SECRET-BODY-TEXT";
        await using var db = await _env.CreateContextAsync();
        db.PaymentReminders.Add(reminder);
        await db.SaveChangesAsync();
        return reminder;
    }

    private async Task<List<NotificationHistory>> HistoryAsync()
    {
        await using var db = await _env.CreateContextAsync();
        return await db.NotificationHistory.AsNoTracking().OrderBy(h => h.ScheduledDate).ToListAsync();
    }

    [Fact]
    public async Task EvaluateAsync_ReminderDue_RecordsAndDeliversOnce()
    {
        var reminder = await AddAsync(Today, subject: "Invoice from Acme");
        var engine = CreateEngine();

        var first = await engine.EvaluateAsync("test", CancellationToken.None);
        var second = await engine.EvaluateAsync("test", CancellationToken.None);

        Assert.Equal(1, first);
        Assert.Equal(0, second);
        var batch = Assert.Single(_sink.Batches);
        Assert.False(batch.AsDigest);
        var item = Assert.Single(batch.Items);
        Assert.Equal(reminder.Id, item.ReminderId);
        Assert.Equal("Invoice from Acme", item.Subject);
        Assert.Equal(0, item.DaysUntilDue);
        var row = Assert.Single(await HistoryAsync());
        Assert.Equal(NotificationType.Reminder, row.NotificationType);
        Assert.Equal(NotificationStatus.Sent, row.Status);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, row.SentDate);
    }

    [Fact]
    public async Task EvaluateAsync_AfterRestart_DoesNotDeliverAgain()
    {
        await AddAsync(Today);
        await CreateEngine().EvaluateAsync("test", CancellationToken.None);

        var afterRestart = await CreateEngine().EvaluateAsync("startup", CancellationToken.None);

        Assert.Equal(0, afterRestart);
        Assert.Single(_sink.Batches);
    }

    [Fact]
    public async Task EvaluateAsync_ChangedNotifyTime_DoesNotDeliverTodayAgain()
    {
        await AddAsync(Today);
        var settings = _env.Get<ISettingsService>();
        await CreateEngine().EvaluateAsync("test", CancellationToken.None);

        var changed = await settings.GetAsync();
        changed.NotifyTime = new TimeOnly(7, 30);
        await settings.SaveAsync(changed);

        Assert.Equal(0, await CreateEngine().EvaluateAsync("test", CancellationToken.None));
    }

    [Fact]
    public async Task EvaluateAsync_NothingDue_DeliversNothing()
    {
        await AddAsync(Today.AddDays(5), Today.AddDays(2));                       // reminder date not reached
        await AddAsync(Today, status: ReminderStatus.Paid);
        await AddAsync(Today, status: ReminderStatus.Cancelled);
        await AddAsync(Today, snoozedUntil: _clock.GetUtcNow().UtcDateTime.AddHours(5)); // snoozed

        Assert.Equal(0, await CreateEngine().EvaluateAsync("test", CancellationToken.None));
        Assert.Empty(_sink.Batches);
        Assert.Empty(await HistoryAsync());
    }

    [Fact]
    public async Task EvaluateAsync_BeforeNotifyTime_DeliversNothingUntilItArrives()
    {
        _clock.Advance(TimeSpan.FromHours(-2)); // 08:00
        await AddAsync(Today);
        var engine = CreateEngine();

        Assert.Equal(0, await engine.EvaluateAsync("test", CancellationToken.None));

        _clock.Advance(TimeSpan.FromHours(1)); // 09:00
        Assert.Equal(1, await engine.EvaluateAsync("test", CancellationToken.None));
    }

    [Fact]
    public async Task EvaluateAsync_OffForDays_DeliversOneOverdueNotification()
    {
        await AddAsync(Today.AddDays(-4));
        var engine = CreateEngine();

        Assert.Equal(1, await engine.EvaluateAsync("startup", CancellationToken.None));

        var item = Assert.Single(Assert.Single(_sink.Batches).Items);
        Assert.Equal(NotificationType.Overdue, item.Type);
        Assert.Equal(-4, item.DaysUntilDue);
    }

    [Fact]
    public async Task EvaluateAsync_ReminderEarlierThanDue_NotifiesAgainOnTheDueDate()
    {
        await AddAsync(Today.AddDays(3), Today);
        var engine = CreateEngine();
        await engine.EvaluateAsync("test", CancellationToken.None);

        _clock.Advance(TimeSpan.FromDays(3));
        Assert.Equal(1, await engine.EvaluateAsync("test", CancellationToken.None));

        Assert.Equal([NotificationType.Reminder, NotificationType.DueToday], (await HistoryAsync()).Select(h => h.NotificationType).ToArray());
    }

    [Fact]
    public async Task EvaluateAsync_NextDay_SendsTheNextDailyOverdue()
    {
        await AddAsync(Today.AddDays(-1));
        var engine = CreateEngine();
        await engine.EvaluateAsync("test", CancellationToken.None);

        _clock.Advance(TimeSpan.FromDays(1));
        var next = await engine.EvaluateAsync("test", CancellationToken.None);

        Assert.Equal(1, next);
        Assert.Equal(2, (await HistoryAsync()).Count);
    }

    [Fact]
    public async Task EvaluateAsync_SnoozeEnds_DeliversSnoozedNotification()
    {
        var end = _clock.GetUtcNow().UtcDateTime.AddHours(2); // 12:00, after today's 09:00 slot
        var reminder = await AddAsync(Today, snoozedUntil: end);
        var engine = CreateEngine();
        Assert.Equal(0, await engine.EvaluateAsync("test", CancellationToken.None));

        _clock.Advance(TimeSpan.FromHours(2) + TimeSpan.FromMinutes(1));
        Assert.Equal(1, await engine.EvaluateAsync("test", CancellationToken.None));

        var row = Assert.Single(await HistoryAsync());
        Assert.Equal(NotificationType.Snoozed, row.NotificationType);
        Assert.Equal(end, row.ScheduledDate);
        Assert.Equal(reminder.Id, row.PaymentReminderId);
    }

    [Fact]
    public async Task EvaluateAsync_SnoozedAfterDelivery_DoesNotSendSnoozedNotification()
    {
        var reminder = await AddAsync(Today);
        var engine = CreateEngine();
        await engine.EvaluateAsync("test", CancellationToken.None); // today's slot delivered at 10:00

        await using (var db = await _env.CreateContextAsync())
        {
            var stored = await db.PaymentReminders.SingleAsync(r => r.Id == reminder.Id);
            stored.SnoozedUntil = _clock.GetUtcNow().UtcDateTime.AddHours(2);
            await db.SaveChangesAsync();
        }

        _clock.Advance(TimeSpan.FromHours(3));

        Assert.Equal(0, await engine.EvaluateAsync("test", CancellationToken.None));
        Assert.Single(await HistoryAsync());
    }

    [Fact]
    public async Task EvaluateAsync_MoreThanThreeDue_DeliversOneDigest()
    {
        for (var i = 0; i < 4; i++)
            await AddAsync(Today);

        var count = await CreateEngine().EvaluateAsync("test", CancellationToken.None);

        Assert.Equal(4, count);
        var batch = Assert.Single(_sink.Batches);
        Assert.True(batch.AsDigest);
        Assert.Equal(4, batch.Items.Count);
        Assert.All(await HistoryAsync(), h => Assert.Equal(NotificationStatus.Sent, h.Status));
    }

    [Fact]
    public async Task EvaluateAsync_ThreeDue_DeliversIndividually()
    {
        for (var i = 0; i < 3; i++)
            await AddAsync(Today);

        await CreateEngine().EvaluateAsync("test", CancellationToken.None);

        Assert.Equal(3, _sink.Batches.Count);
        Assert.All(_sink.Batches, b => Assert.False(b.AsDigest));
    }

    [Fact]
    public async Task EvaluateAsync_SinkThrows_RecordsFailureAndDoesNotRetry()
    {
        await AddAsync(Today);
        var failing = new ThrowingSink();
        var engine = CreateEngine(failing);

        await engine.EvaluateAsync("test", CancellationToken.None);
        await engine.EvaluateAsync("test", CancellationToken.None);

        Assert.Equal(1, failing.Calls);
        var row = Assert.Single(await HistoryAsync());
        Assert.Equal(NotificationStatus.Failed, row.Status);
        Assert.Contains("boom", row.ErrorMessage);
        Assert.Null(row.SentDate);
    }

    [Fact]
    public async Task EvaluateAsync_SinkSkips_RecordsSkippedWithReason()
    {
        await AddAsync(Today);

        await CreateEngine(new LoggingNotificationSink(new CapturingLogger<LoggingNotificationSink>(_logs)))
            .EvaluateAsync("test", CancellationToken.None);

        var row = Assert.Single(await HistoryAsync());
        Assert.Equal(NotificationStatus.Skipped, row.Status);
        Assert.Equal(LoggingNotificationSink.SkipReason, row.ErrorMessage);
        Assert.Null(row.SentDate);
    }

    [Fact]
    public async Task EvaluateAsync_CancelledDuringDelivery_LeavesNothingPending()
    {
        await AddAsync(Today);
        using var cts = new CancellationTokenSource();
        var engine = CreateEngine(new CancellingSink(cts));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => engine.EvaluateAsync("test", cts.Token));

        var row = Assert.Single(await HistoryAsync());
        Assert.Equal(NotificationStatus.Failed, row.Status);
    }

    [Fact]
    public async Task RecoverAtStartupAsync_PendingRows_AreRemovedSoTheSlotIsDeliveredAgain()
    {
        var reminder = await AddAsync(Today);
        await using (var db = await _env.CreateContextAsync())
        {
            db.NotificationHistory.Add(new NotificationHistory
            {
                Id = Guid.NewGuid(),
                PaymentReminderId = reminder.Id,
                NotificationType = NotificationType.Reminder,
                ScheduledDate = new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc),
                Status = NotificationStatus.Pending,
            });
            await db.SaveChangesAsync();
        }

        var changed = await CreateEngine().RecoverAtStartupAsync(CancellationToken.None);

        Assert.Equal(1, changed);
        Assert.Empty(await HistoryAsync());
        Assert.Equal(1, await CreateEngine().EvaluateAsync("startup", CancellationToken.None));
        Assert.Equal(NotificationStatus.Sent, Assert.Single(await HistoryAsync()).Status);
    }

    private async Task AddHistoryAsync(Guid reminderId, NotificationType type, DateTime scheduled, NotificationStatus status, string? error = null)
    {
        await using var db = await _env.CreateContextAsync();
        db.NotificationHistory.Add(new NotificationHistory
        {
            Id = Guid.NewGuid(),
            PaymentReminderId = reminderId,
            NotificationType = type,
            ScheduledDate = scheduled,
            Status = status,
            ErrorMessage = error,
            SentDate = status == NotificationStatus.Sent ? _clock.GetUtcNow().UtcDateTime : null,
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task RecoverAtStartupAsync_FailedRow_IsRemovedSoTheDeliveryIsRetriedOncePerStart()
    {
        var reminder = await AddAsync(Today);
        await AddHistoryAsync(reminder.Id, NotificationType.Reminder, new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc), NotificationStatus.Failed, "boom");

        Assert.Equal(1, await CreateEngine().RecoverAtStartupAsync(CancellationToken.None));
        Assert.Equal(1, await CreateEngine().EvaluateAsync("startup", CancellationToken.None));
        Assert.Equal(NotificationStatus.Sent, Assert.Single(await HistoryAsync()).Status);
    }

    [Fact]
    public async Task RecoverAtStartupAsync_FailedAgainDuringTheRun_IsNotRetriedUntilTheNextStart()
    {
        await AddAsync(Today);
        var failing = new ThrowingSink();

        await CreateEngine(failing).EvaluateAsync("startup", CancellationToken.None);
        await CreateEngine(failing).EvaluateAsync("timer", CancellationToken.None);
        await CreateEngine(failing).EvaluateAsync("timer", CancellationToken.None);

        Assert.Equal(1, failing.Calls);
        Assert.Equal(NotificationStatus.Failed, Assert.Single(await HistoryAsync()).Status);
    }

    [Fact]
    public async Task RecoverAtStartupAsync_RowsSkippedByTheStandIn_AreRemoved()
    {
        var reminder = await AddAsync(Today);
        await AddHistoryAsync(reminder.Id, NotificationType.Reminder, new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc), NotificationStatus.Skipped, LoggingNotificationSink.SkipReason);

        Assert.Equal(1, await CreateEngine().RecoverAtStartupAsync(CancellationToken.None));
        Assert.Equal(1, await CreateEngine().EvaluateAsync("startup", CancellationToken.None));
    }

    [Fact]
    public async Task RecoverAtStartupAsync_SentRowsAndOtherSkippedRows_AreKept()
    {
        var reminder = await AddAsync(Today);
        await AddHistoryAsync(reminder.Id, NotificationType.Reminder, new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc), NotificationStatus.Sent);
        await AddHistoryAsync(reminder.Id, NotificationType.Overdue, new DateTime(2026, 12, 18, 0, 0, 0, DateTimeKind.Utc), NotificationStatus.Skipped, "Turned off by the person.");

        Assert.Equal(0, await CreateEngine().RecoverAtStartupAsync(CancellationToken.None));
        Assert.Equal(2, (await HistoryAsync()).Count);
    }

    [Fact]
    public async Task EvaluateAsync_Logs_NeverContainBodyOrRecipients()
    {
        await AddAsync(Today, subject: "Invoice from Acme");

        await CreateEngine().EvaluateAsync("test", CancellationToken.None);

        var all = string.Join("\n", _logs.Lines);
        Assert.Contains("Invoice from Acme", all);
        Assert.Contains("sender@example.test", all);
        Assert.DoesNotContain("SECRET-BODY-TEXT", all);
        Assert.DoesNotContain("a@example.test", all);
        Assert.DoesNotContain("b@example.test", all);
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

    private sealed class ThrowingSink : INotificationSink
    {
        public int Calls { get; private set; }

        public Task<DeliveryResult> DeliverAsync(IReadOnlyList<NotificationItem> items, bool asDigest, CancellationToken cancellationToken)
        {
            Calls++;
            throw new InvalidOperationException("boom");
        }
    }

    private sealed class CancellingSink(CancellationTokenSource cts) : INotificationSink
    {
        public Task<DeliveryResult> DeliverAsync(IReadOnlyList<NotificationItem> items, bool asDigest, CancellationToken cancellationToken)
        {
            cts.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(DeliveryResult.Sent());
        }
    }
}
