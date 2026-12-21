namespace Docket.Desktop.Notifications;

/// <summary>Reads the notifier setting through the toast sink.</summary>
public sealed class ToastChannelProbe : INotificationChannelProbe
{
    public bool IsEnabled() => ToastNotificationSink.IsEnabled(out _);
}
