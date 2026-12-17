using Docket.Core.Entities;

namespace Docket.Core.Import;

/// <summary>What the person enters on the registration screen (M4). Offsets are already resolved into <see cref="ReminderDate"/>.</summary>
public sealed record ReminderRegistration(
    DateOnly DueDate,
    DateOnly ReminderDate,
    ReminderPreference ReminderPreference,
    string? SupplierName = null,
    string? Notes = null);
