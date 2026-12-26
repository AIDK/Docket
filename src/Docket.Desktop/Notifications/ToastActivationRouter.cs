using CommunityToolkit.WinUI.Notifications;
using Docket.Core.Notifications;
using Docket.Desktop.Presentation;
using Docket.Infrastructure.Notifications;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.Notifications;

/// <summary>
/// Receives a click on a toast or one of its buttons. Windows delivers it to the running Docket, or starts Docket first
/// (hidden in the tray) when it was closed. Mark as paid, Mark as Received and Snooze are done without showing the window; Open Docket and a
/// click on the toast itself bring the window forward and, for a notice about one reminder, open that reminder.
/// </summary>
public sealed class ToastActivationRouter(
    NotificationActionHandler handler,
    ToastNotificationSink toasts,
    IAppLifecycle lifecycle,
    ReminderOpener opener,
    AppShutdown shutdown,
    ILogger<ToastActivationRouter> logger)
{
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Subscribes to Windows' toast activation. Must run early in startup: this also registers Docket with Windows so a toast can start it.</summary>
    public void Start() => ToastNotificationManagerCompat.OnActivated += OnActivated;

    /// <summary>Called when the database and services are ready. A button pressed earlier (Docket was starting) waits until then.</summary>
    public void MarkReady() => _ready.TrySetResult();

    public void Stop() => ToastNotificationManagerCompat.OnActivated -= OnActivated;

    private async void OnActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        try
        {
            // The argument holds ids and choices only (see NotificationAction), never email content.
            var arguments = ToastArguments.Parse(e.Argument);
            arguments.TryGetValue(NotificationAction.ActionKey, out var kind);
            arguments.TryGetValue(NotificationAction.ReminderKey, out var reminder);
            arguments.TryGetValue(NotificationAction.DueKey, out var due);
            string? choice = null;
            if (e.UserInput.TryGetValue(NotificationAction.SnoozeInputKey, out var selected))
                choice = selected as string;

            if (!NotificationAction.TryParse(kind, reminder, choice, out var action, due) || action is null)
            {
                // An old toast from before an update, or one with no arguments: the person did click it, so show the window rather than nothing.
                logger.LogWarning("Toast activation not understood (action '{Action}', reminder '{Reminder}', choice '{Choice}'); showing the window.", kind, reminder, choice);
                await _ready.Task.WaitAsync(shutdown.Token).ConfigureAwait(false);
                lifecycle.ShowMainWindow();
                return;
            }

            logger.LogInformation("Toast activated: {Kind} for reminder {ReminderId}.", action.Kind, action.ReminderId);
            await _ready.Task.WaitAsync(shutdown.Token).ConfigureAwait(false);

            if (action.Kind == NotificationActionKind.Open)
            {
                // A notice about one reminder opens that reminder; the summary notice (no reminder) just brings the window forward.
                if (action.ReminderId is { } id)
                    await opener.OpenAsync(id).ConfigureAwait(false);
                else
                    lifecycle.ShowMainWindow();
                return;
            }

            var result = await handler.HandleAsync(action, shutdown.Token).ConfigureAwait(false);
            if (result.Outcome == NotificationActionOutcome.Failed)
                toasts.ShowMessage("Docket", result.Message);
        }
        catch (OperationCanceledException)
        {
            // Docket is closing.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Handling a toast activation failed.");
        }
    }
}
