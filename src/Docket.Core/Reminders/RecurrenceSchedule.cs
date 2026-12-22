using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>
/// Pure date rules for recurring reminders. A weekly reminder falls on one weekday; a monthly one on one day of the month, where 29 to 31
/// mean "the last day" in months that are shorter. Everything takes dates as parameters, so tests need no clock.
/// </summary>
public static class RecurrenceSchedule
{
    public static bool IsValidDay(RecurrenceType type, int? day) => type switch
    {
        RecurrenceType.Weekly => day is >= 1 and <= 7,
        RecurrenceType.Monthly => day is >= 1 and <= 31,
        _ => false,
    };

    /// <summary>The first occurrence on or after <paramref name="from"/>.</summary>
    public static DateOnly FirstOnOrAfter(RecurrenceType type, int day, DateOnly from)
    {
        Require(type, day);
        return type == RecurrenceType.Weekly
            ? from.AddDays((day - IsoDayOfWeek(from) + 7) % 7)
            : MonthlyOnOrAfter(day, from);
    }

    /// <summary>The first occurrence strictly after <paramref name="date"/>.</summary>
    public static DateOnly NextAfter(RecurrenceType type, int day, DateOnly date) => FirstOnOrAfter(type, day, date.AddDays(1));

    /// <summary>
    /// Brings an unfinished recurring reminder up to <paramref name="today"/>. While the next occurrence has arrived, the current one is recorded
    /// as missed and the reminder moves on to it, so occurrences never stack up. Returns how many were missed (zero when nothing changed). The
    /// reminder keeps showing as overdue until the next occurrence arrives, because its due date is still in the past until then.
    /// </summary>
    public static int Roll(PaymentReminder reminder, DateOnly today, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (!reminder.IsRecurring || reminder.Status != ReminderStatus.Pending || reminder.RecurrenceDay is not { } day)
            return 0;

        var missed = 0;
        for (var next = NextAfter(reminder.Recurrence, day, reminder.DueDate); next <= today; next = NextAfter(reminder.Recurrence, day, next))
        {
            reminder.Occurrences.Add(new RecurrenceOccurrence
            {
                Id = Guid.NewGuid(),
                PaymentReminderId = reminder.Id,
                DueDate = reminder.DueDate,
                Outcome = OccurrenceOutcome.Missed,
                RecordedDate = nowUtc,
            });
            reminder.DueDate = next;
            missed++;
        }

        if (missed == 0)
            return 0;

        reminder.MissedCount += missed;
        reminder.SnoozedUntil = null;
        reminder.OverduePromptSnoozedUntil = null;
        reminder.ReminderDate = ReminderRules.ResolveReminderDate(reminder.DueDate, OffsetPreference(reminder.ReminderPreference), null, today);
        reminder.ModifiedDate = nowUtc;
        return missed;
    }

    /// <summary>"Every Monday", "Every month on the 22nd", "Every month on the last day".</summary>
    public static string Describe(RecurrenceType type, int? day)
    {
        if (day is null)
            return string.Empty;
        return type switch
        {
            RecurrenceType.Weekly => $"Every {DayName(day.Value)}",
            RecurrenceType.Monthly => day.Value >= 29 ? $"Every month on the {Ordinal(day.Value)} (last day in shorter months)" : $"Every month on the {Ordinal(day.Value)}",
            _ => string.Empty,
        };
    }

    public static string DayName(int isoDay) => isoDay switch
    {
        1 => "Monday",
        2 => "Tuesday",
        3 => "Wednesday",
        4 => "Thursday",
        5 => "Friday",
        6 => "Saturday",
        7 => "Sunday",
        _ => throw new ArgumentOutOfRangeException(nameof(isoDay), isoDay, "A weekday is 1 (Monday) to 7 (Sunday)."),
    };

    public static string Ordinal(int n)
    {
        var suffix = (n % 100) is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return $"{n}{suffix}";
    }

    /// <summary>A recurring reminder has no custom date (it would be wrong after the first occurrence), so a stray one counts as "on the due date".</summary>
    public static ReminderPreference OffsetPreference(ReminderPreference preference)
        => preference == ReminderPreference.Custom ? ReminderPreference.OnDueDate : preference;

    private static DateOnly MonthlyOnOrAfter(int day, DateOnly from)
    {
        var thisMonth = OnDay(from.Year, from.Month, day);
        if (thisMonth >= from)
            return thisMonth;
        var next = from.AddMonths(1);
        return OnDay(next.Year, next.Month, day);
    }

    private static DateOnly OnDay(int year, int month, int day) => new(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));

    private static int IsoDayOfWeek(DateOnly date) => date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;

    private static void Require(RecurrenceType type, int day)
    {
        if (!IsValidDay(type, day))
            throw new ArgumentOutOfRangeException(nameof(day), day, $"{day} is not a valid day for a {type} reminder.");
    }
}
