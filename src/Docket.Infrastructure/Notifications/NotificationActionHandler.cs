using Docket.Core.Entities;
using Docket.Core.Notifications;
using Docket.Core.Reminders;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Notifications;

/// <summary>
/// Carries out "Mark as paid" and "Snooze" pressed on a notification, without showing the window. Opening Docket is a window
/// concern and is handled by the application, not here. Logs ids and outcomes only.
/// </summary>
public sealed class NotificationActionHandler(IReminderService reminders, ILogger<NotificationActionHandler> logger)
{
    public async Task<NotificationActionResult> HandleAsync(NotificationAction action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (action.ReminderId is not { } id || action.Kind == NotificationActionKind.Open)
            throw new ArgumentException("Only Mark as paid, Mark as Received and Snooze on a single reminder are handled here.", nameof(action));

        try
        {
            if (action.Kind == NotificationActionKind.MarkPaid)
            {
                var changed = await reminders.MarkPaidAsync(id, action.ExpectedDue, cancellationToken).ConfigureAwait(false);
                logger.LogInformation("Notification action: reminder {ReminderId} marked {Result}.", id, changed.IsRecurring ? "done" : "paid");
                return new NotificationActionResult(NotificationActionOutcome.Done, changed.IsRecurring ? "Marked as done." : "Marked as paid.");
            }

            if (action.Kind == NotificationActionKind.MarkReceived)
            {
                // Strictly the first step: a stale notice (a status was already set, or the reminder was archived) is refused and changes nothing.
                await reminders.SetVatStatusAsync(id, VatStatus.Received, cancellationToken).ConfigureAwait(false);
                logger.LogInformation("Notification action: VAT reminder {ReminderId} marked Received.", id);
                return new NotificationActionResult(NotificationActionOutcome.Done, "Marked as Received.");
            }

            var option = action.Snooze ?? SnoozeOption.Tomorrow;
            await reminders.SnoozeAsync(id, option, cancellationToken).ConfigureAwait(false);
            logger.LogInformation("Notification action: reminder {ReminderId} snoozed ({Option}).", id, option);
            return new NotificationActionResult(NotificationActionOutcome.Done, "Snoozed.");
        }
        catch (InvalidReminderOperationException ex) when (ex.RefusedByRule)
        {
            logger.LogInformation("Notification action {Kind} on reminder {ReminderId} was refused: {Reason}", action.Kind, id, ex.Message);
            return new NotificationActionResult(NotificationActionOutcome.Failed, ex.Message); // shown to the person
        }
        catch (InvalidReminderOperationException ex)
        {
            // Already paid or archived since the notification was shown: the person's goal is already met.
            logger.LogInformation("Notification action {Kind} on reminder {ReminderId} no longer applies: {Reason}", action.Kind, id, ex.Message);
            return new NotificationActionResult(NotificationActionOutcome.NoLongerApplies, ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Notification action {Kind} on reminder {ReminderId} failed.", action.Kind, id);
            return new NotificationActionResult(NotificationActionOutcome.Failed, "Docket could not do that. Open Docket to try again.");
        }
    }
}
