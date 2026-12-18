using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>
/// The allowed status changes. Each one checks the current state, changes the entity and stamps
/// <see cref="PaymentReminder.ModifiedDate"/>; saving is the caller's job. Throws <see cref="InvalidReminderOperationException"/>
/// when the change does not apply.
/// </summary>
public static class ReminderTransitions
{
    public static void MarkPaid(PaymentReminder reminder, DateTime nowUtc)
    {
        Require(reminder, ReminderStatus.Pending, "Only a pending reminder can be marked as paid.");
        reminder.Status = ReminderStatus.Paid;
        reminder.CompletedDate = nowUtc;
        reminder.SnoozedUntil = null;
        Touch(reminder, nowUtc);
    }

    public static void Reopen(PaymentReminder reminder, DateTime nowUtc)
    {
        Require(reminder, ReminderStatus.Paid, "Only a paid reminder can be reopened.");
        reminder.Status = ReminderStatus.Pending;
        reminder.CompletedDate = null;
        Touch(reminder, nowUtc);
    }

    /// <summary>Archives a pending or paid reminder. The completion date stays, so restoring can tell which it was.</summary>
    public static void Archive(PaymentReminder reminder, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (reminder.Status == ReminderStatus.Cancelled)
            throw new InvalidReminderOperationException("This reminder is already archived.");

        reminder.Status = ReminderStatus.Cancelled;
        reminder.ArchivedDate = nowUtc;
        reminder.SnoozedUntil = null;
        Touch(reminder, nowUtc);
    }

    /// <summary>Brings an archived reminder back: paid if it had been paid, otherwise pending.</summary>
    public static void Restore(PaymentReminder reminder, DateTime nowUtc)
    {
        Require(reminder, ReminderStatus.Cancelled, "Only an archived reminder can be restored.");
        reminder.Status = reminder.CompletedDate is null ? ReminderStatus.Pending : ReminderStatus.Paid;
        reminder.ArchivedDate = null;
        Touch(reminder, nowUtc);
    }

    public static void Snooze(PaymentReminder reminder, DateTime untilUtc, DateTime nowUtc)
    {
        Require(reminder, ReminderStatus.Pending, "Only a pending reminder can be snoozed.");
        if (untilUtc <= nowUtc)
            throw new InvalidReminderOperationException("The snooze must end in the future.");

        reminder.SnoozedUntil = untilUtc;
        Touch(reminder, nowUtc);
    }

    public static void ClearSnooze(PaymentReminder reminder, DateTime nowUtc)
    {
        Require(reminder, ReminderStatus.Pending, "Only a pending reminder can have a snooze.");
        reminder.SnoozedUntil = null;
        Touch(reminder, nowUtc);
    }

    /// <summary>"Keep" on the long-overdue prompt: hide the prompt for another <paramref name="longOverdueDays"/> days.</summary>
    public static void KeepOverdue(PaymentReminder reminder, DateOnly today, int longOverdueDays, DateTime nowUtc)
    {
        Require(reminder, ReminderStatus.Pending, "Only a pending reminder can be kept.");
        reminder.OverduePromptSnoozedUntil = today.AddDays(longOverdueDays);
        Touch(reminder, nowUtc);
    }

    /// <summary>
    /// Applies the edit form to a pending or paid reminder. Invalid input throws <see cref="InvalidReminderOperationException"/> with the validation messages.
    /// A new due date also ends any snooze and the "Keep" postponement, which belonged to the old date.
    /// </summary>
    public static void Edit(PaymentReminder reminder, ReminderInput input, DateOnly today, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        ArgumentNullException.ThrowIfNull(input);
        if (reminder.Status == ReminderStatus.Cancelled)
            throw new InvalidReminderOperationException("Restore an archived reminder before editing it.");

        var errors = ReminderValidator.Validate(input);
        if (errors.Count > 0)
            throw new InvalidReminderOperationException(string.Join(" ", errors));

        var due = input.DueDate!.Value;
        var dueChanged = due != reminder.DueDate;
        if (dueChanged)
        {
            reminder.SnoozedUntil = null;
            reminder.OverduePromptSnoozedUntil = null;
        }

        // Only work the reminder date out again when what it depends on changed. Otherwise editing the notes of a
        // reminder whose date has already passed would move that date to today and make it fire a second time.
        var dateInputsChanged = dueChanged
            || input.Preference != reminder.ReminderPreference
            || (input.Preference == ReminderPreference.Custom && input.CustomReminderDate != reminder.ReminderDate);
        if (dateInputsChanged)
            reminder.ReminderDate = ReminderRules.ResolveReminderDate(due, input.Preference, input.CustomReminderDate, today);

        reminder.DueDate = due;
        reminder.ReminderPreference = input.Preference;
        reminder.SupplierName = Clean(input.SupplierName);
        reminder.Notes = Clean(input.Notes);
        Touch(reminder, nowUtc);
    }

    /// <summary>Trims, and turns an empty string into null so "no value" has one representation.</summary>
    public static string? Clean(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static void Require(PaymentReminder reminder, ReminderStatus expected, string message)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (reminder.Status != expected)
            throw new InvalidReminderOperationException(message);
    }

    private static void Touch(PaymentReminder reminder, DateTime nowUtc) => reminder.ModifiedDate = nowUtc;
}
