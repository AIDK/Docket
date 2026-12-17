namespace Docket.Core.Entities;

public class NotificationHistory
{
    public Guid Id { get; set; }
    public Guid PaymentReminderId { get; set; }
    public NotificationType NotificationType { get; set; }

    /// <summary>The instant (UTC) this notification was due. Part of the duplicate-notification guard.</summary>
    public DateTime ScheduledDate { get; set; }
    public DateTime? SentDate { get; set; }
    public NotificationStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
}
