using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>Works out the UTC moment a snooze ends: a number of local days ahead, at the person's notification time.</summary>
public static class SnoozeCalculator
{
    /// <summary>Whether the snooze choice is offered for this reminder: a weekly reminder cannot be snoozed a week, which would skip its next occurrence.</summary>
    public static bool IsOffered(SnoozeOption option, RecurrenceType recurrence)
        => !(option == SnoozeOption.InOneWeek && recurrence == RecurrenceType.Weekly);

    /// <summary>
    /// The snooze end for a reminder. A repeating reminder is never snoozed past its next occurrence: the snooze ends the morning before it
    /// (at the notification time), so no occurrence is skipped. Returns a moment that may already have passed when the next occurrence is
    /// tomorrow; the caller then refuses the snooze.
    /// </summary>
    public static DateTime UntilUtc(PaymentReminder reminder, SnoozeOption option, DateOnly today, TimeOnly notifyTime, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        var until = UntilUtc(option, today, notifyTime, zone);
        if (!reminder.IsRecurring || reminder.RecurrenceDay is not { } day)
            return until;

        var lastDay = RecurrenceSchedule.NextAfter(reminder.Recurrence, day, reminder.DueDate).AddDays(-1);
        var latest = Instant(lastDay, notifyTime, zone);
        return until <= latest ? until : latest;
    }

    public static DateTime UntilUtc(SnoozeOption option, DateOnly today, TimeOnly notifyTime, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var days = option switch
        {
            SnoozeOption.Tomorrow => 1,
            SnoozeOption.InThreeDays => 3,
            SnoozeOption.InOneWeek => 7,
            _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
        };

        return Instant(today.AddDays(days), notifyTime, zone);
    }

    private static DateTime Instant(DateOnly date, TimeOnly notifyTime, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(notifyTime, DateTimeKind.Unspecified);
        // A time skipped by the start of daylight saving does not exist; move to the first moment that does.
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
}
