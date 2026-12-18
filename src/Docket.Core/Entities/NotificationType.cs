namespace Docket.Core.Entities;

public enum NotificationType
{
    Reminder = 0,
    Overdue = 1,
    Snoozed = 2,

    /// <summary>On the due date itself, when that differs from the reminder date.</summary>
    DueToday = 3,
}
