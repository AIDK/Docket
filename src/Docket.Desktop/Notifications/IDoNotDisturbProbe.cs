using Docket.Core.Notifications;

namespace Docket.Desktop.Notifications;

/// <summary>Best-effort check for Do Not Disturb / Focus (undocumented in Windows). Kept apart from <see cref="INotificationChannelProbe"/>, which is the reliable setting.</summary>
public interface IDoNotDisturbProbe
{
    DoNotDisturbState Read();
}
