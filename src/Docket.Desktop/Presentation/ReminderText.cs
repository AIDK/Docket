using System.Globalization;
using Docket.Core.Entities;
using Docket.Core.Reminders;

namespace Docket.Desktop.Presentation;

/// <summary>Wording and date formats for reminders, in one place so every screen says the same thing.</summary>
public static class ReminderText
{
    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.CurrentCulture);

    public static string LongDate(DateOnly date) => date.ToString("dddd d MMMM yyyy", CultureInfo.CurrentCulture);

    public static string Received(DateTime? utc)
        => utc is { } value ? value.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture) : "Unknown";

    /// <summary>Date only, for list columns.</summary>
    public static string ReceivedDate(DateTime? utc)
        => utc is { } value ? value.ToLocalTime().ToString("d MMM yyyy", CultureInfo.CurrentCulture) : "Unknown";

    public static string Preference(ReminderPreference preference) => preference switch
    {
        ReminderPreference.OnDueDate => "On the due date",
        ReminderPreference.OneDayBefore => "One day before",
        ReminderPreference.ThreeDaysBefore => "Three days before",
        ReminderPreference.SevenDaysBefore => "Seven days before",
        ReminderPreference.Custom => "Custom date",
        _ => preference.ToString(),
    };

    /// <summary>Short wording for the list column, where space is tight.</summary>
    public static string PreferenceShort(ReminderPreference preference) => preference switch
    {
        ReminderPreference.OnDueDate => "On due date",
        ReminderPreference.OneDayBefore => "1 day before",
        ReminderPreference.ThreeDaysBefore => "3 days before",
        ReminderPreference.SevenDaysBefore => "7 days before",
        _ => Preference(preference),
    };

    public const string RecurringTag = "↻ Recurring";
    public const string VatTag = "VAT";

    // The confirmation for the last VAT step, shared by the detail screen and the dashboard button.
    public const string VatCapturedTitle = "VAT Captured";
    public const string VatCapturedMessage = "This finishes the reminder and moves it to the Archive straight away. The status cannot be taken back. Is the VAT captured?";
    public const string VatCapturedConfirmLabel = "mark it VAT Captured";

    /// <summary>"202611 · Received": the period and how far the VAT work has got, for the list column.</summary>
    public static string VatLine(PaymentReminder reminder)
        => $"{reminder.VatPeriod} · {Core.Vat.VatTitle.StatusText(reminder.VatStatus)}";

    /// <summary>"Every Monday" or "Monthly, 22nd": how a repeating reminder repeats, short enough for a list column.</summary>
    public static string RepeatShort(PaymentReminder reminder) => reminder.Recurrence switch
    {
        RecurrenceType.Weekly when reminder.RecurrenceDay is { } d => $"Every {RecurrenceSchedule.DayName(d)}",
        RecurrenceType.Monthly when reminder.RecurrenceDay is { } d => $"Monthly, {RecurrenceSchedule.Ordinal(d)}",
        _ => string.Empty,
    };

    /// <summary>"Missed 1 time", "Missed 3 times".</summary>
    public static string Missed(int count) => count == 1 ? "Missed 1 time" : $"Missed {count} times";

    public static string Status(EffectiveStatus status) => status switch
    {
        EffectiveStatus.Pending => "Upcoming",
        EffectiveStatus.DueToday => "Due today",
        EffectiveStatus.Overdue => "Overdue",
        EffectiveStatus.Paid => "Paid",
        EffectiveStatus.Archived => "Archived",
        _ => status.ToString(),
    };

    /// <summary>"Acme" if the person entered a supplier, otherwise who the email came from.</summary>
    public static string Supplier(PaymentReminder reminder)
        => FirstNonEmpty(reminder.SupplierName, reminder.SenderName, reminder.SenderEmail) ?? "Unknown sender";

    public static string Sender(PaymentReminder reminder)
        => FirstNonEmpty(reminder.SenderName, reminder.SenderEmail) ?? "Unknown sender";

    private static string? FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
