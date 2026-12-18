namespace Docket.Core.Entities;

public class NotificationHistory
{
    public Guid Id { get; set; }
    public Guid PaymentReminderId { get; set; }
    public NotificationType NotificationType { get; set; }

    /// <summary>
    /// Part of the duplicate-notification guard. For Reminder and Overdue: the local calendar date of the slot (midnight, Kind=Utc,
    /// not converted). For Snoozed: the instant (UTC) the snooze ended. See <c>PlannedNotification</c>.
    /// </summary>
    public DateTime ScheduledDate { get; set; }
    public DateTime? SentDate { get; set; }
    public NotificationStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
}
