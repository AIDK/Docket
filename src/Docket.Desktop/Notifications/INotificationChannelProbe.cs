namespace Docket.Desktop.Notifications;

/// <summary>Asks Windows whether it will show Docket's notifications (the documented notifier setting).</summary>
public interface INotificationChannelProbe
{
    bool IsEnabled();
}
