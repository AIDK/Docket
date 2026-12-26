using System.Windows;
using Docket.Desktop.Navigation;
using Docket.Desktop.Presentation;
using Docket.Desktop.ViewModels;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.Notifications;

/// <summary>
/// Brings Docket forward and shows one reminder's detail: what a click on a single-reminder notice, or its Open Docket button, does.
/// The reminder is opened from All Reminders, which lists every pending reminder. Navigation touches the UI, so it runs on the UI thread.
/// If the page that is open holds work the person has not saved (an open reminder or form, the settings, the VAT review), they are asked first.
/// </summary>
public sealed class ReminderOpener(INavigationService navigation, IAppLifecycle lifecycle, IConfirmationService confirmation, ILogger<ReminderOpener> logger)
{
    public async Task OpenAsync(Guid reminderId)
    {
        try
        {
            lifecycle.ShowMainWindow();
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.HasShutdownStarted)
                return;

            await dispatcher.InvokeAsync(() => OpenOnUiThreadAsync(reminderId)).Task.Unwrap().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The window is already forward; the person can find the reminder in the list.
            logger.LogError(ex, "Opening reminder {ReminderId} from a notification failed.", reminderId);
        }
    }

    private async Task OpenOnUiThreadAsync(Guid reminderId)
    {
        var current = navigation.Current;
        if (current is ReminderListViewModel shown && shown.IsShowing(reminderId))
            return; // already on screen

        if (current is ReminderListViewModel { IsBusy: true })
        {
            // Loading or saving: swapping the screen now could lose that save. The window is forward; clicking the notice again works.
            logger.LogInformation("Notification click for reminder {ReminderId} ignored: the list is busy.", reminderId);
            return;
        }

        if (current is { HasUnsavedWork: true })
        {
            // Docket cannot tell an edited screen from one that is only being read, so it asks whenever something is open.
            if (!confirmation.Confirm(
                    "Open reminder",
                    "You opened this from a notification. Docket will leave the screen you have open and show that reminder instead. Anything you changed there and have not saved will be lost.",
                    "open the reminder"))
            {
                return;
            }

            // The dialog was modal: the page may have changed while it was open.
            current = navigation.Current;
            if (current is ReminderListViewModel { IsBusy: true })
            {
                logger.LogInformation("Notification click for reminder {ReminderId} ignored: the list became busy.", reminderId);
                return;
            }
        }

        if (navigation.CurrentId != PageId.AllReminders || navigation.Current is null)
            await navigation.NavigateToAsync(PageId.AllReminders);

        if (navigation.Current is ReminderListViewModel list)
        {
            // A list that has just opened may still be finishing a load; give it a moment rather than dropping the click.
            for (var wait = 0; wait < 20 && list.IsBusy; wait++)
                await Task.Delay(100);

            if (!await list.ReplaceWithReminderAsync(reminderId))
                logger.LogInformation("Notification click for reminder {ReminderId} did not open it (busy or no longer there).", reminderId);
        }
    }
}
