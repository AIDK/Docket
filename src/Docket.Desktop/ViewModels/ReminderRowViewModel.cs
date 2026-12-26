using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Core.Reminders;
using Docket.Desktop.Presentation;

namespace Docket.Desktop.ViewModels;

/// <summary>One line of a reminder list. Text only; never shows invoice amounts or numbers (the app does not read them).</summary>
public sealed class ReminderRowViewModel
{
    public ReminderRowViewModel(PaymentReminder reminder, DateOnly today)
    {
        Id = reminder.Id;
        IsRecurring = reminder.IsRecurring;
        IsVat = reminder.IsVat;
        // A VAT or recurring reminder has no supplier: its title goes in the first column and its tag in the second.
        Tag = IsRecurring ? ReminderText.RecurringTag : IsVat ? ReminderText.VatTag : null;
        Supplier = HasTag ? SafeFileName.ForDisplay(reminder.Subject) : SafeFileName.ForDisplay(ReminderText.Supplier(reminder));
        Subject = HasTag ? string.Empty : SafeFileName.ForDisplay(reminder.Subject);
        // A repeating reminder has no email: the column that shows the received date says how it repeats instead.
        // A VAT reminder has no email either: the column shows its period and VAT status.
        Received = IsRecurring ? ReminderText.RepeatShort(reminder) : IsVat ? ReminderText.VatLine(reminder) : ReminderText.ReceivedDate(reminder.EmailReceivedDate);
        Due = ReminderText.Date(reminder.DueDate);
        Reminder = IsRecurring && reminder.MissedCount > 0
            ? ReminderText.Missed(reminder.MissedCount)
            : reminder.ReminderPreference == ReminderPreference.Custom
                ? ReminderText.Date(reminder.ReminderDate)
                : ReminderText.PreferenceShort(reminder.ReminderPreference);
        VatStatus = reminder.VatStatus;
        VatActionText = IsVat ? Core.Vat.VatTitle.ActionText(reminder.VatStatus) : null;
        StatusKind = ReminderRules.StatusOf(reminder, today);
        Status = ReminderText.Status(StatusKind);
    }

    public Guid Id { get; }

    /// <summary>Everything the row displays, to tell whether a refreshed row differs from the one shown.</summary>
    public string Signature => $"{Supplier}|{Subject}|{Received}|{Due}|{Reminder}|{Status}|{VatStatus}";
    public bool IsRecurring { get; }
    public bool IsVat { get; }
    public bool IsOneOff => !IsRecurring && !IsVat;

    /// <summary>True when the supplier column shows a tag (Recurring, VAT) instead of a supplier name.</summary>
    public bool HasTag => IsRecurring || IsVat;

    /// <summary>"VAT" or "↻ Recurring"; null for an email reminder.</summary>
    public string? Tag { get; }

    public VatStatus VatStatus { get; }

    /// <summary>The dashboard button's label ("Mark as Received" ...); null for non-VAT rows.</summary>
    public string? VatActionText { get; }
    public bool HasVatAction => VatActionText is not null;

    /// <summary>Text of the coloured VAT status pill ("Not started", "Received", ...).</summary>
    public string VatStatusText => IsVat ? Core.Vat.VatTitle.StatusText(VatStatus) : string.Empty;
    public string Supplier { get; }
    public string Subject { get; }
    public string Received { get; }
    public string Due { get; }
    public string Reminder { get; }
    public EffectiveStatus StatusKind { get; }
    public string Status { get; }
}
