namespace Docket.Core.Reminders;

/// <summary>What a list can be ordered by. <see cref="Default"/> keeps the order the list page was loaded in.</summary>
public enum ReminderSortKey
{
    Default,
    DueDate,
    ReceivedDate,
    Supplier,
    Subject,
}
