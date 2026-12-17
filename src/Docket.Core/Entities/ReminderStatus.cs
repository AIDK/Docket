namespace Docket.Core.Entities;

/// <summary>
/// Stored status of a reminder. "Due today" and "Overdue" are deliberately absent:
/// they are computed from <see cref="PaymentReminder.DueDate"/> and the local date, never persisted.
/// <see cref="Cancelled"/> is shown as "Archived" in the UI.
/// </summary>
public enum ReminderStatus
{
    Pending = 0,
    Paid = 1,
    Cancelled = 2,
}
