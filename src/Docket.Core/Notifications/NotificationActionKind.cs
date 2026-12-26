namespace Docket.Core.Notifications;

/// <summary>What the person chose on a notification.</summary>
public enum NotificationActionKind
{
    /// <summary>Show Docket (the notification itself was clicked, or its Open button).</summary>
    Open,
    MarkPaid,
    Snooze,

    /// <summary>"Mark as Received" on a VAT notification: the first VAT status, which also ends the notices.</summary>
    MarkReceived,
}
