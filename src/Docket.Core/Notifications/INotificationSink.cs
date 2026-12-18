namespace Docket.Core.Notifications;

/// <summary>Shows notifications to the person. Implemented by the toast channel (M6); M5 ships a logging stand-in.</summary>
public interface INotificationSink
{
    /// <summary>
    /// Delivers a batch. <paramref name="asDigest"/> means the items should be shown as one summary instead of one by one.
    /// Throwing means failure: the engine records it and does not retry that slot.
    /// </summary>
    Task<DeliveryResult> DeliverAsync(IReadOnlyList<NotificationItem> items, bool asDigest, CancellationToken cancellationToken);
}
