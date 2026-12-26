using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>Pure rules about dates and status. Everything takes "today" as a parameter so tests need no clock.</summary>
public static class ReminderRules
{
    public static EffectiveStatus StatusOf(PaymentReminder reminder, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        return reminder.Status switch
        {
            ReminderStatus.Paid => EffectiveStatus.Paid,
            ReminderStatus.Cancelled => EffectiveStatus.Archived,
            _ when reminder.DueDate < today => EffectiveStatus.Overdue,
            _ when reminder.DueDate == today => EffectiveStatus.DueToday,
            _ => EffectiveStatus.Pending,
        };
    }

    /// <summary>
    /// The date on which the reminder fires. Offsets count back from the due date; one that would already be in the past
    /// (a due date three days away with "seven days before") becomes today, so it is not lost. A custom date is used as
    /// entered, because the person chose it.
    /// </summary>
    public static DateOnly ResolveReminderDate(DateOnly dueDate, ReminderPreference preference, DateOnly? customDate, DateOnly today)
    {
        if (preference == ReminderPreference.Custom)
            return customDate ?? throw new ArgumentException("A custom reminder date is required.", nameof(customDate));

        var days = preference switch
        {
            ReminderPreference.OnDueDate => 0,
            ReminderPreference.OneDayBefore => 1,
            ReminderPreference.ThreeDaysBefore => 3,
            ReminderPreference.SevenDaysBefore => 7,
            _ => throw new ArgumentOutOfRangeException(nameof(preference), preference, "Unknown reminder preference."),
        };

        var resolved = dueDate.AddDays(-days);
        return resolved < today ? today : resolved;
    }

    /// <summary>True when the "Still need to pay this?" banner should show: pending, overdue for at least <paramref name="longOverdueDays"/> days, and not postponed by "Keep".</summary>
    public static bool IsLongOverdue(PaymentReminder reminder, DateOnly today, int longOverdueDays)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (reminder.Status != ReminderStatus.Pending || reminder.IsRecurring || reminder.IsVat)
            return false; // a repeating reminder is never "long overdue": the next occurrence replaces it first; a VAT reminder is finished by its VAT status, not by paying
        if (today.DayNumber - reminder.DueDate.DayNumber < longOverdueDays)
            return false;
        return reminder.OverduePromptSnoozedUntil is not { } until || today >= until;
    }

    /// <summary>Whole days past the due date; zero when not yet due.</summary>
    public static int DaysOverdue(PaymentReminder reminder, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        return Math.Max(0, today.DayNumber - reminder.DueDate.DayNumber);
    }

    /// <summary>Whether the reminder belongs on the given list.</summary>
    public static bool IsInView(PaymentReminder reminder, ReminderView view, DateOnly today)
    {
        var status = StatusOf(reminder, today);
        return view switch
        {
            ReminderView.DueToday => status == EffectiveStatus.DueToday,
            ReminderView.Upcoming => status == EffectiveStatus.Pending,
            ReminderView.Overdue => status == EffectiveStatus.Overdue,
            ReminderView.All => status != EffectiveStatus.Archived,
            ReminderView.Paid => status == EffectiveStatus.Paid,
            ReminderView.Archive => status == EffectiveStatus.Archived,
            _ => throw new ArgumentOutOfRangeException(nameof(view), view, null),
        };
    }
}
