using Docket.Core.Entities;
using Docket.Core.Notifications;
using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class RecurringReminderTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 22);

    private static ReminderInput Input(RecurrenceType type = RecurrenceType.Monthly, int? day = 22, string? title = "Pay rent",
        ReminderPreference pref = ReminderPreference.OnDueDate, string? notes = null)
        => new(null, pref, null, null, notes, type, day, title);

    private static PaymentReminder Created(RecurrenceType type = RecurrenceType.Monthly, int day = 22, ReminderPreference pref = ReminderPreference.OnDueDate)
        => ReminderTransitions.CreateRecurring(Input(type, day, pref: pref), Today, Now);

    [Fact]
    public void CreateRecurring_Monthly_StartsOnTheNextOccurrenceTodayIncluded()
    {
        var r = Created();

        Assert.Equal("Pay rent", r.Subject);
        Assert.Equal(Today, r.DueDate);
        Assert.Equal(ReminderStatus.Pending, r.Status);
        Assert.True(r.IsRecurring);
        Assert.Null(r.OriginalEmailPath);
        Assert.Null(r.ContentHash);
    }

    [Fact]
    public void CreateRecurring_Weekly_PicksTheNextWeekday()
        => Assert.Equal(new DateOnly(2026, 12, 28), Created(RecurrenceType.Weekly, 1).DueDate); // Tuesday 22nd -> Monday 28th

    [Fact]
    public void CreateRecurring_OffsetBeforeToday_FiresToday()
    {
        var r = Created(RecurrenceType.Monthly, 24, ReminderPreference.SevenDaysBefore);

        Assert.Equal(new DateOnly(2026, 12, 24), r.DueDate);
        Assert.Equal(Today, r.ReminderDate);
    }

    [Fact]
    public void CreateRecurring_NoDay_Throws()
    {
        var input = new ReminderInput(null, ReminderPreference.OnDueDate, null, null, null, RecurrenceType.Weekly, null, "Title");

        Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.CreateRecurring(input, Today, Now));
    }

    [Fact]
    public void CreateRecurring_NotRecurring_Throws()
    {
        var input = new ReminderInput(null, ReminderPreference.OnDueDate, null, null, null, RecurrenceType.None, null, "Title");

        Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.CreateRecurring(input, Today, Now));
    }

    [Fact]
    public void Validate_RecurringWithoutTitle_Reports()
        => Assert.Contains(ReminderValidator.Validate(Input(title: "  ")), e => e.Contains("title", StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Validate_RecurringNeedsNoDueDate()
        => Assert.Empty(ReminderValidator.Validate(Input()));

    [Fact]
    public void Validate_RecurringCustomPreference_Reports()
        => Assert.NotEmpty(ReminderValidator.Validate(Input(pref: ReminderPreference.Custom)));

    [Fact]
    public void Validate_WeeklySevenDaysBefore_Reports()
        => Assert.NotEmpty(ReminderValidator.Validate(Input(RecurrenceType.Weekly, 1, pref: ReminderPreference.SevenDaysBefore)));

    [Theory]
    [InlineData(RecurrenceType.Monthly, 0)]
    [InlineData(RecurrenceType.Monthly, 32)]
    [InlineData(RecurrenceType.Weekly, 8)]
    public void Validate_DayOutOfRange_Reports(RecurrenceType type, int day)
        => Assert.NotEmpty(ReminderValidator.Validate(Input(type, day)));

    [Fact]
    public void MarkDone_MovesToNextOccurrenceAndKeepsHistory()
    {
        var r = Created();
        r.MissedCount = 2;
        r.SnoozedUntil = Now.AddDays(1);

        ReminderTransitions.MarkDone(r, Today, Now);

        Assert.Equal(ReminderStatus.Pending, r.Status);
        Assert.Equal(new DateOnly(2027, 1, 22), r.DueDate);
        Assert.Equal(0, r.MissedCount);
        Assert.Null(r.SnoozedUntil);
        Assert.Null(r.CompletedDate);
        var occurrence = Assert.Single(r.Occurrences);
        Assert.Equal(Today, occurrence.DueDate);
        Assert.Equal(OccurrenceOutcome.Done, occurrence.Outcome);
    }

    [Fact]
    public void MarkDone_OnTheOverdueOccurrence_MovesToTheNextOneInTheFuture()
    {
        var r = Created();
        r.DueDate = new DateOnly(2026, 12, 15); // weekly-style lateness: still overdue today
        r.Recurrence = RecurrenceType.Weekly;
        r.RecurrenceDay = 2; // Tuesday

        ReminderTransitions.MarkDone(r, Today, Now);

        Assert.Equal(new DateOnly(2026, 12, 22), r.DueDate); // the next Tuesday after the 15th
    }

    [Fact]
    public void MarkDone_OneOffReminder_Throws()
    {
        var r = new PaymentReminder { Status = ReminderStatus.Pending, DueDate = Today };

        Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.MarkDone(r, Today, Now));
    }

    [Fact]
    public void MarkPaid_RecurringReminder_Throws()
        => Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.MarkPaid(Created(), Now));

    [Fact]
    public void Edit_ChangingTheDay_StartsANewCycleFromToday()
    {
        var r = Created();
        r.MissedCount = 1;

        ReminderTransitions.Edit(r, Input(RecurrenceType.Monthly, 25, "Pay rent now", notes: "  note  "), Today, Now);

        Assert.Equal(new DateOnly(2026, 12, 25), r.DueDate);
        Assert.Equal(1, r.MissedCount); // only Done clears the missed count
        Assert.Equal("Pay rent now", r.Subject);
        Assert.Equal("note", r.Notes);
    }

    [Fact]
    public void Edit_NotesOnly_KeepsTheDueDate()
    {
        var r = Created();
        r.DueDate = new DateOnly(2026, 12, 15); // overdue
        r.ReminderDate = r.DueDate;

        ReminderTransitions.Edit(r, Input(notes: "changed"), Today, Now);

        Assert.Equal(new DateOnly(2026, 12, 15), r.DueDate);
        Assert.Equal(new DateOnly(2026, 12, 15), r.ReminderDate);
    }

    [Fact]
    public void Edit_TurningOneOffIntoRecurring_Throws()
    {
        var oneOff = new PaymentReminder { Status = ReminderStatus.Pending, DueDate = Today, ReminderDate = Today };

        Assert.Throws<InvalidReminderOperationException>(() => ReminderTransitions.Edit(oneOff, Input(), Today, Now));
    }

    [Fact]
    public void IsLongOverdue_RecurringReminder_IsNeverLongOverdue()
    {
        var r = Created();
        r.DueDate = Today.AddDays(-100);

        Assert.False(ReminderRules.IsLongOverdue(r, Today, 30));
    }

    [Fact]
    public void StatusOf_MissedRecurringReminder_IsOverdueUntilTheNextOccurrenceArrives()
    {
        var r = Created();
        r.DueDate = new DateOnly(2026, 12, 20);

        Assert.Equal(EffectiveStatus.Overdue, ReminderRules.StatusOf(r, Today));
    }

    [Fact]
    public void LatestDue_RecurringOverdueBeyondLongOverdueDays_StillSendsTheDailyNotice()
    {
        var r = Created();
        r.Id = Guid.NewGuid();
        r.DueDate = new DateOnly(2026, 11, 1); // 51 days late, past the 30-day limit that silences one-off reminders
        r.ReminderDate = r.DueDate;

        var planned = NotificationPlanner.LatestDue(r, new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc), TimeZoneInfo.Utc, new TimeOnly(9, 0), 30);

        Assert.NotNull(planned);
        Assert.Equal(NotificationType.Overdue, planned.Type);
    }

    [Fact]
    public void Title_RecurringItem_SaysRecurringReminder()
    {
        var item = new NotificationItem(Guid.NewGuid(), NotificationType.Reminder, "Pay rent", null, Today, 0, IsRecurring: true);

        Assert.Equal(NotificationText.RecurringTitle, NotificationText.Title(item));
        Assert.Equal("Pay rent", NotificationText.Subject(item));
    }

    [Fact]
    public void Restore_ArchivedRecurringReminder_StartsFromTheNextOccurrenceWithoutMisses()
    {
        var r = Created(RecurrenceType.Weekly, 1);
        r.DueDate = new DateOnly(2026, 1, 5);
        r.MissedCount = 3;
        ReminderTransitions.Archive(r, Now);

        ReminderTransitions.Restore(r, Now, Today);

        Assert.Equal(ReminderStatus.Pending, r.Status);
        Assert.Equal(new DateOnly(2026, 12, 28), r.DueDate);
        Assert.Equal(0, r.MissedCount);
        Assert.Empty(r.Occurrences);
    }

    [Fact]
    public void Edit_ChangingTheScheduleOfAnOverdueReminder_RecordsTheOverdueOccurrenceAsMissed()
    {
        var r = Created();
        r.DueDate = new DateOnly(2026, 12, 15);

        ReminderTransitions.Edit(r, Input(RecurrenceType.Monthly, 25), Today, Now);

        Assert.Equal(1, r.MissedCount);
        var missed = Assert.Single(r.Occurrences);
        Assert.Equal(new DateOnly(2026, 12, 15), missed.DueDate);
        Assert.Equal(OccurrenceOutcome.Missed, missed.Outcome);
    }

    private static readonly TimeOnly NineAm = new(9, 0);

    [Fact]
    public void IsOffered_WeeklyReminderOneWeek_IsNotOffered()
    {
        Assert.False(SnoozeCalculator.IsOffered(SnoozeOption.InOneWeek, RecurrenceType.Weekly));
        Assert.True(SnoozeCalculator.IsOffered(SnoozeOption.InThreeDays, RecurrenceType.Weekly));
        Assert.True(SnoozeCalculator.IsOffered(SnoozeOption.InOneWeek, RecurrenceType.Monthly));
        Assert.True(SnoozeCalculator.IsOffered(SnoozeOption.InOneWeek, RecurrenceType.None));
    }

    [Fact]
    public void UntilUtc_WeeklyOneWeek_EndsTheMorningBeforeTheNextOccurrence()
    {
        var r = Created(RecurrenceType.Weekly, 2); // due today, Tuesday 22 Dec; next is Tuesday 29 Dec

        var until = SnoozeCalculator.UntilUtc(r, SnoozeOption.InOneWeek, Today, NineAm, TimeZoneInfo.Utc);

        Assert.Equal(new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc), until);
    }

    [Fact]
    public void UntilUtc_WeeklyThreeDays_IsUnchanged()
    {
        var r = Created(RecurrenceType.Weekly, 2);

        Assert.Equal(new DateTime(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc), SnoozeCalculator.UntilUtc(r, SnoozeOption.InThreeDays, Today, NineAm, TimeZoneInfo.Utc));
    }

    [Fact]
    public void UntilUtc_MonthlyOneWeek_IsUnchanged()
    {
        var r = Created(); // monthly on the 22nd, due today

        Assert.Equal(new DateTime(2026, 12, 29, 9, 0, 0, DateTimeKind.Utc), SnoozeCalculator.UntilUtc(r, SnoozeOption.InOneWeek, Today, NineAm, TimeZoneInfo.Utc));
    }

    [Fact]
    public void UntilUtc_OverdueMonthlyNearTheNextOccurrence_IsCapped()
    {
        var r = Created(RecurrenceType.Monthly, 25);
        r.DueDate = new DateOnly(2026, 11, 25); // next occurrence 25 Dec, overdue today (not yet rolled)

        Assert.Equal(new DateTime(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc), SnoozeCalculator.UntilUtc(r, SnoozeOption.InOneWeek, Today, NineAm, TimeZoneInfo.Utc));
    }

    [Fact]
    public void UntilUtc_OneOffReminder_IsUnchanged()
    {
        var r = new PaymentReminder { DueDate = Today };

        Assert.Equal(new DateTime(2026, 12, 29, 9, 0, 0, DateTimeKind.Utc), SnoozeCalculator.UntilUtc(r, SnoozeOption.InOneWeek, Today, NineAm, TimeZoneInfo.Utc));
    }
}
