using Docket.Core.Notifications;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Notifications;

/// <summary>
/// Stand-in channel until toasts exist (M6): writes what would have been shown to the log and records the notification as
/// Skipped, so the history never claims something was shown that was not. Logs subject and supplier, never body content.
/// </summary>
public sealed class LoggingNotificationSink(ILogger<LoggingNotificationSink> logger) : INotificationSink
{
    public const string SkipReason = "No notification channel is installed yet.";

    public Task<DeliveryResult> DeliverAsync(IReadOnlyList<NotificationItem> items, bool asDigest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        logger.LogInformation("Would notify ({Mode}): {Count} reminder(s).", asDigest ? "digest" : "individual", items.Count);
        foreach (var item in items)
        {
            logger.LogInformation(
                "Would notify: reminder {ReminderId} {Type}, subject '{Subject}', supplier '{Supplier}', due {DueDate}, {DaysUntilDue} day(s) until due.",
                item.ReminderId, item.Type, item.Subject, item.Supplier, item.DueDate, item.DaysUntilDue);
        }

        return Task.FromResult(DeliveryResult.Skipped(SkipReason));
    }
}
