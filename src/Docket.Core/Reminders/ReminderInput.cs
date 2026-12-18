using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>
/// What the person types on the registration and edit forms. <see cref="CustomReminderDate"/> is read only when
/// <see cref="Preference"/> is <see cref="ReminderPreference.Custom"/>.
/// </summary>
public sealed record ReminderInput(
    DateOnly? DueDate,
    ReminderPreference Preference,
    DateOnly? CustomReminderDate,
    string? SupplierName,
    string? Notes);
