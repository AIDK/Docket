using CommunityToolkit.Mvvm.ComponentModel;
using Docket.Core.Notifications;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.Notifications;

/// <summary>
/// Whether Windows will show Docket's notifications right now, for the footer line, the dashboard warning and Settings.
/// The notifier setting is reliable; Do Not Disturb is a best-effort guess and is worded as "may", never as a fact.
/// </summary>
public sealed partial class NotificationChannelStatus(INotificationChannelProbe channel, IDoNotDisturbProbe doNotDisturb, ILogger<NotificationChannelStatus> logger) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Text), nameof(IsWarning), nameof(WarningText), nameof(HasWarning))]
    private bool _enabled = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Text), nameof(IsWarning), nameof(WarningText), nameof(HasWarning))]
    private bool _known = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WarningText), nameof(HasWarning))]
    private DoNotDisturbState _doNotDisturbState = DoNotDisturbState.Unknown;

    public string Text => !Known ? "Notification status unavailable" : Enabled ? "Notifications on" : "Windows notifications are off";

    public bool IsWarning => !Known || !Enabled;

    /// <summary>The sentence for the dashboard and Settings; empty when there is nothing to warn about (including when the status could not be read).</summary>
    public string WarningText => NotificationWarning.Describe(Known, Enabled, DoNotDisturbState);

    public bool HasWarning => WarningText.Length > 0;

    /// <summary>Asks Windows again (the person can change it in Windows Settings at any time). A failure is logged and only changes the line; it never stops the app.</summary>
    public void Refresh()
    {
        try
        {
            Enabled = channel.IsEnabled();
            Known = true;
        }
        catch (Exception ex)
        {
            Known = false;
            logger.LogError(ex, "Reading the Windows notification setting failed.");
        }

        try
        {
            DoNotDisturbState = doNotDisturb.Read();
        }
        catch (Exception ex)
        {
            DoNotDisturbState = DoNotDisturbState.Unknown;
            logger.LogWarning(ex, "Reading the Do Not Disturb state failed; it is only a best-effort check.");
        }
    }
}
