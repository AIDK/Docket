using Docket.Core.Entities;

namespace Docket.Core.Notifications;

/// <summary>
/// Pure rules for which notification is due for a reminder right now. Takes the clock, zone and settings as parameters,
/// so it needs no clock of its own and is evaluated afresh every time (DST and time-zone changes are handled by that).
/// </summary>
public static class NotificationPlanner
{
    /// <summary>
    /// The most recent slot that has come due, or null. Only the latest is returned: after the computer was off for a week,
    /// one notification covers it instead of seven. A missed reminder-date or due-date slot is still sent late (once) while the due date has not passed; once the reminder is overdue, the daily overdue notification replaces them, and an overdue slot older than yesterday is dropped. The caller checks the history to see whether it was already delivered.
    /// <list type="bullet">
    /// <item>Reminder: on the reminder date, at the notification time.</item>
    /// <item>DueToday: on the due date, when that is a different day from the reminder date.</item>
    /// <item>Overdue: every day after the due date at the notification time, until the reminder is <paramref name="longOverdueDays"/>
    /// overdue (then the in-app prompt takes over); "Keep" brings the daily notifications back until the postponement ends.</item>
    /// <item>Snoozed: when a snooze ends, replacing the slots that fell inside it.</item>
    /// </list>
    /// <paramref name="alreadyRecorded"/> says whether a slot (type and key) is already in the history; it stops a slot that was delivered before a
    /// snooze from producing a "snooze ended" notification. Archived, paid and currently snoozed reminders never notify.
    /// </summary>
    public static PlannedNotification? LatestDue(
        PaymentReminder reminder, DateTime nowUtc, TimeZoneInfo zone, TimeOnly notifyTime, int longOverdueDays,
        Func<NotificationType, DateTime, bool>? alreadyRecorded = null)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        ArgumentNullException.ThrowIfNull(zone);

        if (reminder.Status != ReminderStatus.Pending)
            return null;
        if (reminder.IsVat && reminder.VatStatus != VatStatus.NotStarted)
            return null; // once the person has started on it (Received, Captured), the notices stop
        if (reminder.SnoozedUntil is { } snoozedUntil && snoozedUntil > nowUtc)
            return null;

        var snoozeEnd = reminder.SnoozedUntil; // set and already past here
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone));

        var snoozeSwallowedASlot = false;
        bool Counts(DateOnly slotDate, NotificationType type)
        {
            var at = SlotInstant(slotDate, notifyTime, zone);
            if (snoozeEnd is { } end && at < end)
            {
                // A slot already delivered before the snooze began was not swallowed by it; only a missed one is replaced.
                if (alreadyRecorded is null || !alreadyRecorded(type, DateKey(slotDate)))
                    snoozeSwallowedASlot = true;
                return false;
            }

            return at <= nowUtc;
        }

        // Once the first overdue slot has passed, only overdue slots count: today's, or yesterday's if today's time has not come yet.
        // Older ones are never sent late, which also keeps a long-overdue reminder quiet after the computer was off for weeks.
        var firstOverdue = reminder.DueDate.AddDays(1);
        var inOverdueRegion = SlotInstant(firstOverdue, notifyTime, zone) <= nowUtc;
        if (inOverdueRegion)
        {
            var day = SlotInstant(today, notifyTime, zone) <= nowUtc ? today : today.AddDays(-1);
            if (OverdueSlotAllowed(reminder, day, longOverdueDays) && Counts(day, NotificationType.Overdue))
                return new PlannedNotification(reminder.Id, NotificationType.Overdue, DateKey(day));
        }
        else
        {
            // On the due date itself (when it is not also the reminder date, which would notify twice), then the reminder date.
            if (reminder.DueDate != reminder.ReminderDate && reminder.DueDate <= today && Counts(reminder.DueDate, NotificationType.DueToday))
                return new PlannedNotification(reminder.Id, NotificationType.DueToday, DateKey(reminder.DueDate));

            if (reminder.ReminderDate <= today && Counts(reminder.ReminderDate, NotificationType.Reminder))
                return new PlannedNotification(reminder.Id, NotificationType.Reminder, DateKey(reminder.ReminderDate));
        }

        // Anything that was due during the snooze is replaced by one notification at its end.
        if (snoozeEnd is { } ended && snoozeSwallowedASlot)
            return new PlannedNotification(reminder.Id, NotificationType.Snoozed, EnsureUtc(ended));

        return null;
    }

    /// <summary>The UTC instant a slot on a local date fires. A time skipped by the start of daylight saving moves to the first moment that exists.</summary>
    public static DateTime SlotInstant(DateOnly localDate, TimeOnly notifyTime, TimeZoneInfo zone)
    {
        var local = localDate.ToDateTime(notifyTime, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);

        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(local, zone), DateTimeKind.Utc);
    }

    private static bool OverdueSlotAllowed(PaymentReminder reminder, DateOnly day, int longOverdueDays)
    {
        if (reminder.IsRecurring || reminder.IsVat || day.DayNumber - reminder.DueDate.DayNumber < longOverdueDays)
            return true; // a repeating reminder keeps its daily overdue notices until the next occurrence replaces it; a VAT reminder keeps them until its VAT status is set or it is archived

        // Long overdue: quiet, unless the person chose Keep and that postponement is still running on that day.
        return reminder.OverduePromptSnoozedUntil is { } keepUntil && day < keepUntil;
    }

    private static DateTime DateKey(DateOnly date) => DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

    private static DateTime EnsureUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
