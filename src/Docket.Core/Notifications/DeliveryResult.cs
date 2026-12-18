using Docket.Core.Entities;

namespace Docket.Core.Notifications;

/// <summary>How a notification channel handled a batch. Anything it throws is recorded as Failed by the engine.</summary>
public sealed record DeliveryResult(NotificationStatus Status, string? Detail = null)
{
    public static DeliveryResult Sent() => new(NotificationStatus.Sent);

    /// <summary>The channel chose not to show it (for example, it does not exist yet). Recorded so it is not retried every minute.</summary>
    public static DeliveryResult Skipped(string reason) => new(NotificationStatus.Skipped, reason);
}
