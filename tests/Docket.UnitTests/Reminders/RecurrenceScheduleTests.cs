using Docket.Core.Entities;
using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class RecurrenceScheduleTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc);

    private static PaymentReminder Recurring(RecurrenceType type, int day, DateOnly due, ReminderPreference pref = ReminderPreference.OnDueDate) => new()
    {
        Id = Guid.NewGuid(),
        Subject = "Rent",
        Recurrence = type,
        RecurrenceDay = day,
        DueDate = due,
        ReminderDate = due,
        ReminderPreference = pref,
        Status = ReminderStatus.Pending,
    };

    [Theory]
    [InlineData(2026, 12, 22, 1, 2026, 12, 28)] // Tuesday -> next Monday
    [InlineData(2026, 12, 21, 1, 2026, 12, 21)] // Monday itself counts
    [InlineData(2026, 12, 27, 7, 2026, 12, 27)] // Sunday is 7
    [InlineData(2026, 12, 28, 7, 2027, 1, 3)] // crosses the year
    public void FirstOnOrAfter_Weekly_FindsTheWeekday(int y, int m, int d, int weekday, int ey, int em, int ed)
        => Assert.Equal(new DateOnly(ey, em, ed), RecurrenceSchedule.FirstOnOrAfter(RecurrenceType.Weekly, weekday, new DateOnly(y, m, d)));

    [Theory]
    [InlineData(2026, 12, 22, 22, 2026, 12, 22)] // today counts
    [InlineData(2026, 12, 23, 22, 2027, 1, 22)] // already passed this month
    [InlineData(2027, 2, 1, 31, 2027, 2, 28)] // 31st in February is the last day
    [InlineData(2028, 2, 1, 30, 2028, 2, 29)] // leap year
    [InlineData(2026, 4, 5, 31, 2026, 4, 30)] // 30-day month
    [InlineData(2026, 12, 31, 31, 2026, 12, 31)]
    public void FirstOnOrAfter_Monthly_ClampsToTheLastDayOfShortMonths(int y, int m, int d, int day, int ey, int em, int ed)
        => Assert.Equal(new DateOnly(ey, em, ed), RecurrenceSchedule.FirstOnOrAfter(RecurrenceType.Monthly, day, new DateOnly(y, m, d)));

    [Fact]
    public void NextAfter_MonthlyThirtyFirstFromJanuary_IsTheLastDayOfFebruaryThenMarch31()
    {
        var feb = RecurrenceSchedule.NextAfter(RecurrenceType.Monthly, 31, new DateOnly(2027, 1, 31));
        var mar = RecurrenceSchedule.NextAfter(RecurrenceType.Monthly, 31, feb);

        Assert.Equal(new DateOnly(2027, 2, 28), feb);
        Assert.Equal(new DateOnly(2027, 3, 31), mar);
    }

    [Fact]
    public void FirstOnOrAfter_InvalidDay_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RecurrenceSchedule.FirstOnOrAfter(RecurrenceType.Weekly, 8, new DateOnly(2026, 12, 22)));
        Assert.Throws<ArgumentOutOfRangeException>(() => RecurrenceSchedule.FirstOnOrAfter(RecurrenceType.Monthly, 0, new DateOnly(2026, 12, 22)));
    }

    [Fact]
    public void Roll_NextOccurrenceNotYetArrived_ChangesNothing()
    {
        var r = Recurring(RecurrenceType.Monthly, 22, new DateOnly(2026, 12, 22));

        var missed = RecurrenceSchedule.Roll(r, new DateOnly(2027, 1, 21), Now);

        Assert.Equal(0, missed);
        Assert.Equal(new DateOnly(2026, 12, 22), r.DueDate); // still overdue, not rolled
        Assert.Empty(r.Occurrences);
    }

    [Fact]
    public void Roll_NextOccurrenceArrived_RecordsMissedAndMovesOn()
    {
        var r = Recurring(RecurrenceType.Monthly, 22, new DateOnly(2026, 12, 22));
        r.SnoozedUntil = Now.AddDays(1);

        var missed = RecurrenceSchedule.Roll(r, new DateOnly(2027, 1, 22), Now);

        Assert.Equal(1, missed);
        Assert.Equal(new DateOnly(2027, 1, 22), r.DueDate);
        Assert.Equal(new DateOnly(2027, 1, 22), r.ReminderDate);
        Assert.Equal(1, r.MissedCount);
        Assert.Null(r.SnoozedUntil);
        var occurrence = Assert.Single(r.Occurrences);
        Assert.Equal(new DateOnly(2026, 12, 22), occurrence.DueDate);
        Assert.Equal(OccurrenceOutcome.Missed, occurrence.Outcome);
    }

    [Fact]
    public void Roll_SeveralOccurrencesMissed_RecordsEachAndLandsOnTheLatest()
    {
        var r = Recurring(RecurrenceType.Weekly, 1, new DateOnly(2026, 12, 7)); // Monday

        var missed = RecurrenceSchedule.Roll(r, new DateOnly(2026, 12, 23), Now);

        Assert.Equal(2, missed); // 7th and 14th missed; 21st is current
        Assert.Equal(new DateOnly(2026, 12, 21), r.DueDate);
        Assert.Equal(2, r.MissedCount);
        Assert.Equal([new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 14)], r.Occurrences.Select(o => o.DueDate).OrderBy(d => d));
    }

    [Fact]
    public void Roll_ReminderOffset_IsAppliedToTheNewDueDate()
    {
        var r = Recurring(RecurrenceType.Monthly, 22, new DateOnly(2026, 12, 22), ReminderPreference.ThreeDaysBefore);

        RecurrenceSchedule.Roll(r, new DateOnly(2027, 1, 22), Now);

        Assert.Equal(new DateOnly(2027, 1, 22), r.DueDate);
        Assert.Equal(new DateOnly(2027, 1, 22), r.ReminderDate); // three days before is already past, so today
    }

    [Theory]
    [InlineData(ReminderStatus.Paid)]
    [InlineData(ReminderStatus.Cancelled)]
    public void Roll_NotPending_ChangesNothing(ReminderStatus status)
    {
        var r = Recurring(RecurrenceType.Weekly, 1, new DateOnly(2026, 11, 2));
        r.Status = status;

        Assert.Equal(0, RecurrenceSchedule.Roll(r, new DateOnly(2026, 12, 23), Now));
        Assert.Equal(new DateOnly(2026, 11, 2), r.DueDate);
    }

    [Fact]
    public void Roll_OneOffReminder_ChangesNothing()
    {
        var r = new PaymentReminder { DueDate = new DateOnly(2026, 11, 2), Status = ReminderStatus.Pending };

        Assert.Equal(0, RecurrenceSchedule.Roll(r, new DateOnly(2026, 12, 23), Now));
    }

    [Theory]
    [InlineData(RecurrenceType.Weekly, 1, "Every Monday")]
    [InlineData(RecurrenceType.Weekly, 7, "Every Sunday")]
    [InlineData(RecurrenceType.Monthly, 22, "Every month on the 22nd")]
    [InlineData(RecurrenceType.Monthly, 1, "Every month on the 1st")]
    [InlineData(RecurrenceType.Monthly, 11, "Every month on the 11th")]
    [InlineData(RecurrenceType.Monthly, 31, "Every month on the 31st (last day in shorter months)")]
    public void Describe_GivesPlainWording(RecurrenceType type, int day, string expected)
        => Assert.Equal(expected, RecurrenceSchedule.Describe(type, day));
}
