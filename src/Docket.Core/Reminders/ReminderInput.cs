using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>
/// What the person types on the registration and edit forms. <see cref="CustomReminderDate"/> is read only when
/// <see cref="Preference"/> is <see cref="ReminderPreference.Custom"/>. For a recurring reminder <see cref="DueDate"/> is not used (the due date follows
/// from <see cref="Recurrence"/> and <see cref="RecurrenceDay"/>) and <see cref="Title"/> is required.
/// </summary>
public sealed record ReminderInput(
    DateOnly? DueDate,
    ReminderPreference Preference,
    DateOnly? CustomReminderDate,
    string? SupplierName,
    string? Notes,
    RecurrenceType Recurrence = RecurrenceType.None,
    int? RecurrenceDay = null,
    string? Title = null);
