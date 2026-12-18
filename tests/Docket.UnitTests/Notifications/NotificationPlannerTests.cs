using Docket.Core.Entities;
using Docket.Core.Notifications;

namespace Docket.UnitTests.Notifications;

public class NotificationPlannerTests
{
    private static readonly TimeOnly NineAm = new(9, 0);
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    private static DateTime At(int month, int day, int hour = 0, int minute = 0)
        => new(2026, month, day, hour, minute, 0, DateTimeKind.Utc);

    private static DateTime Key(int month, int day) => At(month, day);

    private static PaymentReminder Reminder(DateOnly due, DateOnly? reminderDate = null) => new()
    {
        Id = Guid.NewGuid(),
        Subject = "Test",
        Status = ReminderStatus.Pending,
        DueDate = due,
        ReminderDate = reminderDate ?? due,
    };

    private static PlannedNotification? Latest(PaymentReminder r, DateTime now, TimeZoneInfo? zone = null, TimeOnly? notify = null, int longOverdue = 30)
        => NotificationPlanner.LatestDue(r, now, zone ?? Utc, notify ?? NineAm, longOverdue);

    [Theory]
    [InlineData(ReminderStatus.Paid)]
    [InlineData(ReminderStatus.Cancelled)]
    public void LatestDue_NotPending_ReturnsNull(ReminderStatus status)
    {
        var r = Reminder(new DateOnly(2026, 12, 10));
        r.Status = status;

        Assert.Null(Latest(r, At(12, 20, 12)));
    }

    [Fact]
    public void LatestDue_BeforeNotifyTimeOnReminderDate_ReturnsNull()
        => Assert.Null(Latest(Reminder(new DateOnly(2026, 12, 10)), At(12, 10, 8, 59)));

    [Fact]
    public void LatestDue_AtNotifyTimeOnReminderDate_ReturnsReminderKeyedByDate()
    {
        var r = Reminder(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 8));

        var result = Latest(r, At(12, 8, 9, 0));

        Assert.NotNull(result);
        Assert.Equal(NotificationType.Reminder, result.Type);
        Assert.Equal(Key(12, 8), result.ScheduledDate);
        Assert.Equal(DateTimeKind.Utc, result.ScheduledDate.Kind);
        Assert.Equal(r.Id, result.ReminderId);
    }

    [Fact]
    public void LatestDue_ReminderDateInFuture_ReturnsNull()
        => Assert.Null(Latest(Reminder(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 18)), At(12, 17, 12)));

    [Fact]
    public void LatestDue_DueDateAfterReminderDate_ReturnsDueTodayOnTheDueDate()
    {
        var r = Reminder(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 7));

        var onReminderDay = Latest(r, At(12, 7, 10));
        var beforeDueTime = Latest(r, At(12, 10, 8));
        var onDueDay = Latest(r, At(12, 10, 9));

        Assert.Equal(NotificationType.Reminder, onReminderDay!.Type);
        Assert.Equal(Key(12, 7), Latest(r, At(12, 9, 12))!.ScheduledDate); // still the reminder slot of the 7th
        Assert.Equal(NotificationType.Reminder, beforeDueTime!.Type);
        Assert.Equal(NotificationType.DueToday, onDueDay!.Type);
        Assert.Equal(Key(12, 10), onDueDay.ScheduledDate);
    }

    [Fact]
    public void LatestDue_ReminderDateIsDueDate_NotifiesOnceAsReminder()
        => Assert.Equal(NotificationType.Reminder, Latest(Reminder(new DateOnly(2026, 12, 10)), At(12, 10, 12))!.Type);

    [Fact]
    public void LatestDue_DayAfterDueBeforeNotifyTime_StillReturnsTheDueDateSlot()
    {
        var result = Latest(Reminder(new DateOnly(2026, 12, 10)), At(12, 11, 8, 0));

        Assert.Equal(NotificationType.Reminder, result!.Type);
        Assert.Equal(Key(12, 10), result.ScheduledDate);
    }

    [Fact]
    public void LatestDue_DayAfterDueAtNotifyTime_ReturnsOverdue()
    {
        var result = Latest(Reminder(new DateOnly(2026, 12, 10)), At(12, 11, 9, 0));

        Assert.Equal(NotificationType.Overdue, result!.Type);
        Assert.Equal(Key(12, 11), result.ScheduledDate);
    }

    [Fact]
    public void LatestDue_OffForAWeek_ReturnsOnlyTheNewestOverdueSlot()
    {
        var result = Latest(Reminder(new DateOnly(2026, 12, 10)), At(12, 17, 14, 0));

        Assert.Equal(NotificationType.Overdue, result!.Type);
        Assert.Equal(Key(12, 17), result.ScheduledDate);
    }

    [Fact]
    public void LatestDue_OverdueBeforeTodaysTime_ReturnsYesterdaysSlot()
    {
        var result = Latest(Reminder(new DateOnly(2026, 12, 10)), At(12, 17, 7, 0));

        Assert.Equal(Key(12, 16), result!.ScheduledDate);
    }

    [Fact]
    public void LatestDue_LastDayBeforeLongOverdue_StillNotifies()
    {
        // 30 days: the slots are due+1 .. due+29.
        var r = Reminder(new DateOnly(2026, 12, 1));

        var result = Latest(r, At(12, 30, 10), longOverdue: 30);

        Assert.Equal(Key(12, 30), result!.ScheduledDate);
    }

    [Fact]
    public void LatestDue_LongOverdue_StopsNotifying()
    {
        var r = Reminder(new DateOnly(2026, 12, 1));

        Assert.Null(Latest(r, At(12, 31, 10), longOverdue: 30));
        Assert.Null(Latest(r, At(12, 31, 9), longOverdue: 30));
        // Before 09:00 on the 31st, yesterday's slot (the last allowed one) is still the latest due.
        Assert.Equal(Key(12, 30), Latest(r, At(12, 31, 8), longOverdue: 30)!.ScheduledDate);
    }

    [Fact]
    public void LatestDue_LongOverdueAfterWeeksOff_DoesNotSendAStaleSlot()
        => Assert.Null(Latest(Reminder(new DateOnly(2026, 10, 1)), At(12, 18, 10), longOverdue: 30));

    [Fact]
    public void LatestDue_KeepActive_ResumesDailyNotifications()
    {
        var r = Reminder(new DateOnly(2026, 12, 1));
        r.OverduePromptSnoozedUntil = new DateOnly(2027, 1, 30);

        var result = Latest(r, At(12, 31, 10), longOverdue: 30);

        Assert.Equal(NotificationType.Overdue, result!.Type);
        Assert.Equal(Key(12, 31), result.ScheduledDate);
    }

    [Fact]
    public void LatestDue_KeepEnded_StopsAgain()
    {
        var r = Reminder(new DateOnly(2026, 12, 1));
        r.OverduePromptSnoozedUntil = new DateOnly(2026, 12, 31);

        Assert.Null(Latest(r, At(12, 31, 10), longOverdue: 30));
        Assert.NotNull(Latest(r, At(12, 30, 10), longOverdue: 30));
    }

    [Fact]
    public void LatestDue_SnoozedIntoTheFuture_ReturnsNull()
    {
        var r = Reminder(new DateOnly(2026, 12, 10));
        r.SnoozedUntil = At(12, 15, 9);

        Assert.Null(Latest(r, At(12, 14, 12)));
    }

    [Fact]
    public void LatestDue_SnoozeEndedAfterTheSlot_ReturnsSnoozedKeyedByItsEnd()
    {
        var r = Reminder(new DateOnly(2026, 12, 10));
        r.SnoozedUntil = At(12, 11, 9); // snoozed from the reminder on the 10th

        var result = Latest(r, At(12, 11, 9, 0));

        // The overdue slot at 9:00 on the 11th is not before the snooze end, so it takes over; the snooze did not swallow it.
        Assert.Equal(NotificationType.Overdue, result!.Type);
    }

    [Fact]
    public void LatestDue_SnoozeEndedBetweenSlots_ReturnsSnoozed()
    {
        var r = Reminder(new DateOnly(2026, 12, 10));
        r.SnoozedUntil = At(12, 10, 15); // snoozed for a few hours on the due date

        var result = Latest(r, At(12, 10, 15, 30));

        Assert.Equal(NotificationType.Snoozed, result!.Type);
        Assert.Equal(At(12, 10, 15), result.ScheduledDate);
        Assert.Equal(DateTimeKind.Utc, result.ScheduledDate.Kind);
    }

    [Fact]
    public void LatestDue_SlotDeliveredBeforeTheSnooze_DoesNotProduceASnoozedNotification()
    {
        var r = Reminder(new DateOnly(2026, 12, 10));
        r.SnoozedUntil = At(12, 10, 15);

        var result = NotificationPlanner.LatestDue(
            r, At(12, 10, 15, 30), Utc, NineAm, 30,
            (type, key) => type == NotificationType.Reminder && key == Key(12, 10)); // 09:00 slot was delivered before the snooze

        Assert.Null(result);
    }

    [Fact]
    public void LatestDue_SnoozedBeforeReminderDate_DoesNotInventASnoozedNotification()
    {
        var r = Reminder(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 18));
        r.SnoozedUntil = At(12, 15, 9);

        Assert.Null(Latest(r, At(12, 16, 12)));
        Assert.Equal(NotificationType.Reminder, Latest(r, At(12, 18, 9))!.Type);
    }

    [Fact]
    public void LatestDue_NotifyTimeChanged_KeepsTheSameKey()
    {
        var r = Reminder(new DateOnly(2026, 12, 10));

        var morning = Latest(r, At(12, 10, 10), notify: new TimeOnly(9, 0));
        var evening = Latest(r, At(12, 10, 18), notify: new TimeOnly(17, 0));

        Assert.Equal(morning!.ScheduledDate, evening!.ScheduledDate);
    }

    [Fact]
    public void LatestDue_UsesTheLocalDateOfTheZone()
    {
        var plusTwo = TimeZoneInfo.CreateCustomTimeZone("plus2", TimeSpan.FromHours(2), "plus2", "plus2");
        var r = Reminder(new DateOnly(2026, 12, 10));

        // 22:30 UTC on the 9th is 00:30 on the 10th locally: before 09:00 local, so nothing yet.
        Assert.Null(Latest(r, At(12, 9, 22, 30), plusTwo));

        // 07:00 UTC on the 10th is 09:00 local.
        Assert.Equal(Key(12, 10), Latest(r, At(12, 10, 7, 0), plusTwo)!.ScheduledDate);
    }

    [Fact]
    public void SlotInstant_TimeSkippedByDaylightSaving_MovesToTheFirstRealMoment()
    {
        var london = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

        // 01:30 on 2026-03-29 does not exist in London (clocks go 01:00 -> 02:00).
        var instant = NotificationPlanner.SlotInstant(new DateOnly(2026, 3, 29), new TimeOnly(1, 30), london);

        Assert.Equal(new DateTime(2026, 3, 29, 1, 0, 0, DateTimeKind.Utc), instant); // 02:00 BST
    }
}
