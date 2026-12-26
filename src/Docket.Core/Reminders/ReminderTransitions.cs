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
        if (reminder.IsVat)
            throw new InvalidReminderOperationException("A VAT reminder is finished by setting its VAT status, not by marking it paid.");
        if (reminder.IsRecurring)
            throw new InvalidReminderOperationException("A repeating reminder is marked as done, not paid.");
        reminder.Status = ReminderStatus.Paid;
        reminder.CompletedDate = nowUtc;
        reminder.SnoozedUntil = null;
        Touch(reminder, nowUtc);
    }

    /// <summary>
    /// "Done" on a repeating reminder: the current occurrence is finished and the reminder moves to the next one, which fires again then.
    /// The reminder stays pending; the finished occurrence is kept in its history.
    /// </summary>
    public static void MarkDone(PaymentReminder reminder, DateOnly today, DateTime nowUtc)
    {
        Require(reminder, ReminderStatus.Pending, "Only a pending reminder can be marked as done.");
        if (!reminder.IsRecurring || reminder.RecurrenceDay is not { } day)
            throw new InvalidReminderOperationException("Only a repeating reminder can be marked as done.");

        reminder.Occurrences.Add(new RecurrenceOccurrence
        {
            Id = Guid.NewGuid(),
            PaymentReminderId = reminder.Id,
            DueDate = reminder.DueDate,
            Outcome = OccurrenceOutcome.Done,
            RecordedDate = nowUtc,
        });
        reminder.DueDate = RecurrenceSchedule.NextAfter(reminder.Recurrence, day, reminder.DueDate);
        reminder.ReminderDate = ReminderRules.ResolveReminderDate(reminder.DueDate, RecurrenceSchedule.OffsetPreference(reminder.ReminderPreference), null, today);
        reminder.MissedCount = 0;
        reminder.SnoozedUntil = null;
        reminder.OverduePromptSnoozedUntil = null;
        Touch(reminder, nowUtc);
    }

    /// <summary>Builds a new repeating reminder from the manual form. The first due date is the next occurrence, today included.</summary>
    public static PaymentReminder CreateRecurring(ReminderInput input, DateOnly today, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = input.Recurrence == RecurrenceType.None ? ["Choose how often the reminder repeats."] : ReminderValidator.Validate(input);
        if (errors.Count > 0)
            throw new InvalidReminderOperationException(string.Join(" ", errors));

        var due = RecurrenceSchedule.FirstOnOrAfter(input.Recurrence, input.RecurrenceDay!.Value, today);
        return new PaymentReminder
        {
            Id = Guid.NewGuid(),
            Subject = input.Title!.Trim(),
            SupplierName = Clean(input.SupplierName),
            Recurrence = input.Recurrence,
            RecurrenceDay = input.RecurrenceDay,
            DueDate = due,
            ReminderPreference = input.Preference,
            ReminderDate = ReminderRules.ResolveReminderDate(due, input.Preference, null, today),
            Status = ReminderStatus.Pending,
            Notes = Clean(input.Notes),
            ImportedDate = nowUtc,
            CreatedDate = nowUtc,
            ModifiedDate = nowUtc,
        };
    }

    /// <summary>Builds a VAT reminder for one customer and period. Its title is "(code) name".</summary>
    public static PaymentReminder CreateVat(VatReminderInput input, DateOnly today, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = ReminderValidator.ValidateVat(input);
        if (errors.Count > 0)
            throw new InvalidReminderOperationException(string.Join(" ", errors));

        var due = input.DueDate!.Value;
        return new PaymentReminder
        {
            Id = Guid.NewGuid(),
            Subject = Vat.VatTitle.For(input.Code, input.Name),
            VatCustomerCode = input.Code.Trim(),
            VatCustomerName = input.Name.Trim(),
            VatPeriod = input.Period.Trim(),
            VatStatus = VatStatus.NotStarted,
            DueDate = due,
            ReminderPreference = input.Preference,
            ReminderDate = ReminderRules.ResolveReminderDate(due, input.Preference, null, today),
            Status = ReminderStatus.Pending,
            ImportedDate = nowUtc,
            CreatedDate = nowUtc,
            ModifiedDate = nowUtc,
        };
    }

    /// <summary>
    /// Moves a VAT reminder to the next status: Received, then Captured, then VAT Captured. Never backwards, never to the same status, and no step is skipped.
    /// A step past "not started" ends the notices (see <c>NotificationPlanner</c>); VAT Captured also archives the reminder at once.
    /// </summary>
    public static void AdvanceVat(PaymentReminder reminder, VatStatus target, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (!reminder.IsVat)
            throw new InvalidReminderOperationException("Only a VAT reminder has a VAT status.");
        Require(reminder, ReminderStatus.Pending, "Only a reminder that is not archived can change its VAT status.");
        if (!Enum.IsDefined(target) || target == VatStatus.NotStarted)
            throw new InvalidReminderOperationException("Choose Received, Captured or VAT Captured.");
        if (target <= reminder.VatStatus)
            throw new InvalidReminderOperationException("The VAT status can only move forward.");
        if (target != reminder.VatStatus + 1)
            throw new InvalidReminderOperationException($"The next step is {Vat.VatTitle.StatusText(reminder.VatStatus + 1)}.");

        reminder.VatStatus = target;
        reminder.SnoozedUntil = null;
        if (target == VatStatus.VatCaptured)
        {
            Archive(reminder, nowUtc); // CompletedDate stays empty: Restore then brings it back as pending, never as Paid
            return;
        }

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

    /// <summary>Brings an archived reminder back: paid if it had been paid, otherwise pending. A repeating reminder restarts from its next occurrence.</summary>
    public static void Restore(PaymentReminder reminder, DateTime nowUtc, DateOnly today)
    {
        Require(reminder, ReminderStatus.Cancelled, "Only an archived reminder can be restored.");
        reminder.Status = reminder.CompletedDate is null ? ReminderStatus.Pending : ReminderStatus.Paid;
        reminder.ArchivedDate = null;
        if (reminder is { IsRecurring: true, RecurrenceDay: { } day })
        {
            // It did not miss anything while archived: start again from the next occurrence, without recording misses.
            reminder.DueDate = RecurrenceSchedule.FirstOnOrAfter(reminder.Recurrence, day, today);
            reminder.ReminderDate = ReminderRules.ResolveReminderDate(reminder.DueDate, RecurrenceSchedule.OffsetPreference(reminder.ReminderPreference), null, today);
            reminder.MissedCount = 0;
            reminder.SnoozedUntil = null;
            reminder.OverduePromptSnoozedUntil = null;
        }

        Touch(reminder, nowUtc);
    }

    public static void Snooze(PaymentReminder reminder, DateTime untilUtc, DateTime nowUtc)
    {
        Require(reminder, ReminderStatus.Pending, "Only a pending reminder can be snoozed.");
        if (reminder.IsVat && reminder.VatStatus != VatStatus.NotStarted)
            throw new InvalidReminderOperationException("Notices for this VAT reminder have stopped, so there is nothing to snooze.");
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
        if (reminder.IsRecurring != (input.Recurrence != RecurrenceType.None))
            throw new InvalidReminderOperationException("A reminder cannot change between repeating and one-off.");
        if (reminder.IsRecurring)
        {
            EditRecurring(reminder, input, today, nowUtc);
            return;
        }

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
        if (!reminder.IsVat)
            reminder.SupplierName = Clean(input.SupplierName);
        reminder.Notes = Clean(input.Notes);
        Touch(reminder, nowUtc);
    }

    private static void EditRecurring(PaymentReminder reminder, ReminderInput input, DateOnly today, DateTime nowUtc)
    {
        // Changing how it repeats starts a new cycle: the next occurrence from today, with the old snooze and missed count dropped.
        var scheduleChanged = input.Recurrence != reminder.Recurrence || input.RecurrenceDay != reminder.RecurrenceDay;
        if (scheduleChanged)
        {
            if (reminder.DueDate < today)
            {
                // An overdue occurrence is not wiped by changing the schedule: it is recorded as missed.
                reminder.Occurrences.Add(new RecurrenceOccurrence
                {
                    Id = Guid.NewGuid(), PaymentReminderId = reminder.Id, DueDate = reminder.DueDate, Outcome = OccurrenceOutcome.Missed, RecordedDate = nowUtc,
                });
                reminder.MissedCount++;
            }

            reminder.Recurrence = input.Recurrence;
            reminder.RecurrenceDay = input.RecurrenceDay;
            reminder.DueDate = RecurrenceSchedule.FirstOnOrAfter(input.Recurrence, input.RecurrenceDay!.Value, today);
            reminder.SnoozedUntil = null;
            reminder.OverduePromptSnoozedUntil = null;
        }

        if (scheduleChanged || input.Preference != reminder.ReminderPreference)
            reminder.ReminderDate = ReminderRules.ResolveReminderDate(reminder.DueDate, input.Preference, null, today);

        reminder.ReminderPreference = input.Preference;
        reminder.Subject = input.Title!.Trim();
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
