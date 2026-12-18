using Docket.Core.Entities;
using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class ReminderRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);

    private static PaymentReminder Reminder(DateOnly due, ReminderStatus status = ReminderStatus.Pending) => new()
    {
        DueDate = due,
        Status = status,
    };

    [Theory]
    [InlineData(2026, 12, 19, EffectiveStatus.Pending)]
    [InlineData(2026, 12, 18, EffectiveStatus.DueToday)]
    [InlineData(2026, 12, 17, EffectiveStatus.Overdue)]
    [InlineData(2025, 1, 1, EffectiveStatus.Overdue)]
    public void StatusOf_PendingReminder_IsComputedFromDueDate(int y, int m, int d, EffectiveStatus expected)
        => Assert.Equal(expected, ReminderRules.StatusOf(Reminder(new DateOnly(y, m, d)), Today));

    [Fact]
    public void StatusOf_PaidAndOverdue_StaysPaid()
        => Assert.Equal(EffectiveStatus.Paid, ReminderRules.StatusOf(Reminder(Today.AddDays(-5), ReminderStatus.Paid), Today));

    [Fact]
    public void StatusOf_Cancelled_IsArchived()
        => Assert.Equal(EffectiveStatus.Archived, ReminderRules.StatusOf(Reminder(Today.AddDays(-5), ReminderStatus.Cancelled), Today));

    [Fact]
    public void StatusOf_SameReminderOnNextDay_BecomesOverdueWithoutAnyStoredChange()
    {
        var reminder = Reminder(Today);
        Assert.Equal(EffectiveStatus.DueToday, ReminderRules.StatusOf(reminder, Today));
        Assert.Equal(EffectiveStatus.Overdue, ReminderRules.StatusOf(reminder, Today.AddDays(1)));
    }

    [Theory]
    [InlineData(ReminderPreference.OnDueDate, 31)]
    [InlineData(ReminderPreference.OneDayBefore, 30)]
    [InlineData(ReminderPreference.ThreeDaysBefore, 28)]
    [InlineData(ReminderPreference.SevenDaysBefore, 24)]
    public void ResolveReminderDate_Offset_CountsBackFromDueDate(ReminderPreference preference, int expectedDay)
        => Assert.Equal(new DateOnly(2026, 12, expectedDay), ReminderRules.ResolveReminderDate(new DateOnly(2026, 12, 31), preference, null, Today));

    [Fact]
    public void ResolveReminderDate_OffsetInThePast_BecomesToday()
        => Assert.Equal(Today, ReminderRules.ResolveReminderDate(Today.AddDays(3), ReminderPreference.SevenDaysBefore, null, Today));

    [Fact]
    public void ResolveReminderDate_DueDateAlreadyPassed_BecomesToday()
        => Assert.Equal(Today, ReminderRules.ResolveReminderDate(Today.AddDays(-10), ReminderPreference.OnDueDate, null, Today));

    [Fact]
    public void ResolveReminderDate_OffsetCrossesYearEnd_Works()
        => Assert.Equal(new DateOnly(2026, 12, 29), ReminderRules.ResolveReminderDate(new DateOnly(2027, 1, 5), ReminderPreference.SevenDaysBefore, null, Today));

    [Fact]
    public void ResolveReminderDate_Custom_IsUsedAsEntered()
        => Assert.Equal(new DateOnly(2026, 12, 20), ReminderRules.ResolveReminderDate(new DateOnly(2026, 12, 31), ReminderPreference.Custom, new DateOnly(2026, 12, 20), Today));

    [Fact]
    public void ResolveReminderDate_CustomWithoutDate_Throws()
        => Assert.Throws<ArgumentException>(() => ReminderRules.ResolveReminderDate(Today, ReminderPreference.Custom, null, Today));

    [Fact]
    public void ResolveReminderDate_UnknownPreference_Throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => ReminderRules.ResolveReminderDate(Today, (ReminderPreference)42, null, Today));

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    public void IsLongOverdue_PendingReminder_TriggersAtTheConfiguredDays(int daysOverdue, bool expected)
        => Assert.Equal(expected, ReminderRules.IsLongOverdue(Reminder(Today.AddDays(-daysOverdue)), Today, 30));

    [Fact]
    public void IsLongOverdue_PaidOrArchived_IsFalse()
    {
        Assert.False(ReminderRules.IsLongOverdue(Reminder(Today.AddDays(-90), ReminderStatus.Paid), Today, 30));
        Assert.False(ReminderRules.IsLongOverdue(Reminder(Today.AddDays(-90), ReminderStatus.Cancelled), Today, 30));
    }

    [Fact]
    public void IsLongOverdue_AfterKeep_StaysHiddenUntilThePostponedDate()
    {
        var reminder = Reminder(Today.AddDays(-60));
        reminder.OverduePromptSnoozedUntil = Today.AddDays(5);

        Assert.False(ReminderRules.IsLongOverdue(reminder, Today, 30));
        Assert.False(ReminderRules.IsLongOverdue(reminder, Today.AddDays(4), 30));
        Assert.True(ReminderRules.IsLongOverdue(reminder, Today.AddDays(5), 30));
    }

    [Fact]
    public void DaysOverdue_NotYetDue_IsZero()
        => Assert.Equal(0, ReminderRules.DaysOverdue(Reminder(Today.AddDays(4)), Today));

    [Fact]
    public void DaysOverdue_Overdue_CountsWholeDays()
        => Assert.Equal(12, ReminderRules.DaysOverdue(Reminder(Today.AddDays(-12)), Today));

    [Theory]
    [InlineData(ReminderView.DueToday, 0, ReminderStatus.Pending, true)]
    [InlineData(ReminderView.DueToday, 1, ReminderStatus.Pending, false)]
    [InlineData(ReminderView.Upcoming, 1, ReminderStatus.Pending, true)]
    [InlineData(ReminderView.Upcoming, 0, ReminderStatus.Pending, false)]
    [InlineData(ReminderView.Overdue, -1, ReminderStatus.Pending, true)]
    [InlineData(ReminderView.Overdue, -1, ReminderStatus.Paid, false)]
    [InlineData(ReminderView.All, -1, ReminderStatus.Paid, true)]
    [InlineData(ReminderView.All, 3, ReminderStatus.Cancelled, false)]
    [InlineData(ReminderView.Paid, -1, ReminderStatus.Paid, true)]
    [InlineData(ReminderView.Archive, -1, ReminderStatus.Cancelled, true)]
    [InlineData(ReminderView.Archive, -1, ReminderStatus.Pending, false)]
    public void IsInView_MatchesTheListRules(ReminderView view, int dueOffsetDays, ReminderStatus status, bool expected)
        => Assert.Equal(expected, ReminderRules.IsInView(Reminder(Today.AddDays(dueOffsetDays), status), view, Today));
}
