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
        Supplier = SafeFileName.ForDisplay(ReminderText.Supplier(reminder));
        Subject = SafeFileName.ForDisplay(reminder.Subject);
        Received = ReminderText.ReceivedDate(reminder.EmailReceivedDate);
        Due = ReminderText.Date(reminder.DueDate);
        Reminder = reminder.ReminderPreference == ReminderPreference.Custom
            ? ReminderText.Date(reminder.ReminderDate)
            : ReminderText.PreferenceShort(reminder.ReminderPreference);
        StatusKind = ReminderRules.StatusOf(reminder, today);
        Status = ReminderText.Status(StatusKind);
    }

    public Guid Id { get; }
    public string Supplier { get; }
    public string Subject { get; }
    public string Received { get; }
    public string Due { get; }
    public string Reminder { get; }
    public EffectiveStatus StatusKind { get; }
    public string Status { get; }
}
