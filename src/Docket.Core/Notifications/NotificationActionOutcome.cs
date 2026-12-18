namespace Docket.Core.Notifications;

public enum NotificationActionOutcome
{
    /// <summary>The change was made.</summary>
    Done,

    /// <summary>Nothing to do: the reminder was already paid, archived or deleted. Not an error.</summary>
    NoLongerApplies,

    /// <summary>The change could not be made (details are in the log).</summary>
    Failed,
}
