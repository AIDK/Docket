namespace Docket.Core.Reminders;

/// <summary>Which list of reminders a page shows.</summary>
public enum ReminderView
{
    DueToday,
    Upcoming,
    Overdue,

    /// <summary>Pending and paid reminders; archived ones are not listed.</summary>
    All,
    Paid,
    Archive,
}
