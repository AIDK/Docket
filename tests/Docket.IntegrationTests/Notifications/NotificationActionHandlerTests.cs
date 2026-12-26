using Docket.Core.Entities;
using Docket.Core.Notifications;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Infrastructure.Notifications;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Reminders;
using Docket.IntegrationTests.Support;
using static Docket.IntegrationTests.Support.RollerFactory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Docket.IntegrationTests.Notifications;

public sealed class NotificationActionHandlerTests : IAsyncLifetime
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private readonly TestEnvironment _env = new();
    private readonly CapturingLoggerProvider _logs = new();
    private NotificationActionHandler _handler = null!;

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
        var service = new ReminderService(
            _env.Get<IDbContextFactory<DocketDbContext>>(), _env.Get<ISettingsService>(), _env.Paths, _clock, new ReminderChangeNotifier(),
            RollerFor(_env, _clock, new ReminderChangeNotifier()), NullLogger<ReminderService>.Instance);
        _handler = new NotificationActionHandler(service, new CapturingLogger<NotificationActionHandler>(_logs));
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    private async Task<PaymentReminder> AddAsync(ReminderStatus status = ReminderStatus.Pending)
    {
        var reminder = ReminderFactory.Create();
        reminder.DueDate = new DateOnly(2026, 12, 18);
        reminder.ReminderDate = reminder.DueDate;
        reminder.Status = status;
        await using var db = await _env.CreateContextAsync();
        db.PaymentReminders.Add(reminder);
        await db.SaveChangesAsync();
        return reminder;
    }

    private async Task<PaymentReminder> LoadAsync(Guid id)
    {
        await using var db = await _env.CreateContextAsync();
        return await db.PaymentReminders.AsNoTracking().SingleAsync(r => r.Id == id);
    }

    [Fact]
    public async Task HandleAsync_MarkPaid_MarksThePendingReminderPaid()
    {
        var reminder = await AddAsync();

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.MarkPaid, reminder.Id), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.Done, result.Outcome);
        Assert.Equal(ReminderStatus.Paid, (await LoadAsync(reminder.Id)).Status);
    }

    private async Task<PaymentReminder> AddVatAsync(VatStatus status = VatStatus.NotStarted)
    {
        var reminder = ReminderTransitions.CreateVat(
            new VatReminderInput("A101", "Acme Traders (Pty) Ltd", "202611", new DateOnly(2026, 12, 20), ReminderPreference.OnDueDate), new DateOnly(2026, 12, 18), DateTime.UtcNow);
        reminder.VatStatus = status;
        await using var db = await _env.CreateContextAsync();
        db.PaymentReminders.Add(reminder);
        await db.SaveChangesAsync();
        return reminder;
    }

    [Fact]
    public async Task HandleAsync_MarkReceivedOnAVatReminder_SetsReceived()
    {
        var reminder = await AddVatAsync();

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.MarkReceived, reminder.Id), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.Done, result.Outcome);
        Assert.Equal(VatStatus.Received, (await LoadAsync(reminder.Id)).VatStatus);
    }

    [Theory]
    [InlineData(VatStatus.Received)]
    [InlineData(VatStatus.Captured)]
    public async Task HandleAsync_MarkReceivedFromAStaleNotice_ChangesNothing(VatStatus current)
    {
        var reminder = await AddVatAsync(current);

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.MarkReceived, reminder.Id), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.NoLongerApplies, result.Outcome);
        Assert.Equal(current, (await LoadAsync(reminder.Id)).VatStatus);
    }

    [Fact]
    public async Task HandleAsync_MarkReceivedOnAnArchivedVatReminder_ChangesNothing()
    {
        var reminder = await AddVatAsync();
        await using (var db = await _env.CreateContextAsync())
        {
            var row = await db.PaymentReminders.SingleAsync(r => r.Id == reminder.Id);
            row.Status = ReminderStatus.Cancelled;
            await db.SaveChangesAsync();
        }

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.MarkReceived, reminder.Id), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.NoLongerApplies, result.Outcome);
        Assert.Equal(VatStatus.NotStarted, (await LoadAsync(reminder.Id)).VatStatus);
    }

    [Fact]
    public async Task HandleAsync_MarkReceivedOnANonVatReminder_ChangesNothing()
    {
        var reminder = await AddAsync();

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.MarkReceived, reminder.Id), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.NoLongerApplies, result.Outcome);
        Assert.Equal(ReminderStatus.Pending, (await LoadAsync(reminder.Id)).Status);
    }

    [Fact]
    public async Task HandleAsync_SnoozeFromAStaleVatNotice_IsIgnoredAndLeavesNoSnooze()
    {
        var reminder = await AddVatAsync(VatStatus.Received);

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.Snooze, reminder.Id, SnoozeOption.Tomorrow), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.NoLongerApplies, result.Outcome);
        Assert.Null((await LoadAsync(reminder.Id)).SnoozedUntil);
    }

    [Fact]
    public async Task HandleAsync_SnoozeOnAVatReminderNotStarted_Works()
    {
        var reminder = await AddVatAsync();

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.Snooze, reminder.Id, SnoozeOption.Tomorrow), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.Done, result.Outcome);
        Assert.NotNull((await LoadAsync(reminder.Id)).SnoozedUntil);
    }

    [Fact]
    public async Task HandleAsync_MarkPaidOnARecurringReminder_MarksItDoneAndMovesItOn()
    {
        var reminder = ReminderTransitions.CreateRecurring(
            new ReminderInput(null, ReminderPreference.OnDueDate, null, null, null, RecurrenceType.Monthly, 18, "Pay rent"), new DateOnly(2026, 12, 18), DateTime.UtcNow);
        await using (var db = await _env.CreateContextAsync())
        {
            db.PaymentReminders.Add(reminder);
            await db.SaveChangesAsync();
        }

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.MarkPaid, reminder.Id), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.Done, result.Outcome);
        Assert.Equal("Marked as done.", result.Message);
        var loaded = await LoadAsync(reminder.Id);
        Assert.Equal(ReminderStatus.Pending, loaded.Status);
        Assert.Equal(new DateOnly(2027, 1, 18), loaded.DueDate);
    }

    [Fact]
    public async Task HandleAsync_SnoozeRefusedByTheNextOccurrence_ReportsFailureSoTheMessageIsShown()
    {
        // Weekly on Saturdays, last due on 12 Dec and still overdue; its next occurrence (19 Dec) is tomorrow.
        var reminder = ReminderTransitions.CreateRecurring(
            new ReminderInput(null, ReminderPreference.OnDueDate, null, null, null, RecurrenceType.Weekly, 6, "Weekly report"), new DateOnly(2026, 12, 12), DateTime.UtcNow);
        await using (var db = await _env.CreateContextAsync())
        {
            db.PaymentReminders.Add(reminder);
            await db.SaveChangesAsync();
        }

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.Snooze, reminder.Id, SnoozeOption.Tomorrow), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.Failed, result.Outcome);
        Assert.Contains("too close", result.Message);
        Assert.Null((await LoadAsync(reminder.Id)).SnoozedUntil);
    }

    [Fact]
    public async Task HandleAsync_Snooze_StoresTheChosenSnoozeEnd()
    {
        var reminder = await AddAsync();

        var result = await _handler.HandleAsync(
            new NotificationAction(NotificationActionKind.Snooze, reminder.Id, SnoozeOption.InOneWeek), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.Done, result.Outcome);
        var snoozedUntil = (await LoadAsync(reminder.Id)).SnoozedUntil;
        Assert.NotNull(snoozedUntil);
        Assert.Equal(new DateTime(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc), snoozedUntil!.Value.ToUniversalTime()); // a week on, at the 09:00 default (UTC clock)
    }

    [Fact]
    public async Task HandleAsync_AlreadyPaid_IsNotAnError()
    {
        var reminder = await AddAsync(ReminderStatus.Paid);

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.MarkPaid, reminder.Id), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.NoLongerApplies, result.Outcome);
    }

    [Fact]
    public async Task HandleAsync_ReminderDeleted_IsNotAnError()
    {
        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.Snooze, Guid.NewGuid(), SnoozeOption.Tomorrow), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.NoLongerApplies, result.Outcome);
    }

    [Fact]
    public async Task HandleAsync_OpenOrNoReminder_IsAProgrammingError()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(new NotificationAction(NotificationActionKind.Open, null), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => _handler.HandleAsync(new NotificationAction(NotificationActionKind.MarkPaid, null), CancellationToken.None));
    }

    [Fact]
    public async Task HandleAsync_DatabaseFails_ReturnsFailedAndLogsTheException()
    {
        var reminder = await AddAsync();
        await _env.DisposeAsync(); // the database is gone: any write throws

        var result = await _handler.HandleAsync(new NotificationAction(NotificationActionKind.MarkPaid, reminder.Id), CancellationToken.None);

        Assert.Equal(NotificationActionOutcome.Failed, result.Outcome);
        Assert.Contains(_logs.Lines, l => l.Contains(reminder.Id.ToString()));
    }
}
