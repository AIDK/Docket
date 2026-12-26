using System.Windows;
using Docket.Desktop.Navigation;
using Docket.Desktop.Presentation;
using Docket.Desktop.ViewModels;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.Notifications;

/// <summary>
/// Brings Docket forward and shows one reminder's detail: what a click on a single-reminder notice, or its Open Docket button, does.
/// The reminder is opened from All Reminders, which lists every pending reminder. Navigation touches the UI, so it runs on the UI thread.
/// </summary>
public sealed class ReminderOpener(INavigationService navigation, IAppLifecycle lifecycle, ILogger<ReminderOpener> logger)
{
    public async Task OpenAsync(Guid reminderId)
    {
        lifecycle.ShowMainWindow();
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted)
            return;

        try
        {
            await dispatcher.InvokeAsync(async () =>
            {
                await navigation.NavigateToAsync(PageId.AllReminders);
                if (navigation.Current is ReminderListViewModel list)
                    await list.OpenReminderAsync(reminderId);
            }).Task.Unwrap().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The window is already forward; the person can find the reminder in the list.
            logger.LogError(ex, "Opening reminder {ReminderId} from a notification failed.", reminderId);
        }
    }
}
