using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.Notifications;

/// <summary>Whether Windows will show Docket's notifications right now, for the line at the bottom of the menu. Read from Windows, never assumed.</summary>
public sealed partial class NotificationChannelStatus(ILogger<NotificationChannelStatus> logger) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Text), nameof(IsWarning))]
    private bool _enabled = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Text), nameof(IsWarning))]
    private bool _known = true;

    public string Text => !Known ? "Notification status unavailable" : Enabled ? "Notifications on" : "Windows notifications are off";

    public bool IsWarning => !Known || !Enabled;

    /// <summary>Asks Windows again (the person can change it in Windows Settings at any time). A failure is logged and only changes the line; it never stops the app.</summary>
    public void Refresh()
    {
        try
        {
            Enabled = ToastNotificationSink.IsEnabled(out _);
            Known = true;
        }
        catch (Exception ex)
        {
            Known = false;
            logger.LogError(ex, "Reading the Windows notification setting failed.");
        }
    }
}
