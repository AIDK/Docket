using Docket.Core.Notifications;
using Microsoft.Win32;

namespace Docket.Desktop.Interop;

/// <summary>
/// Turns Windows resume-from-sleep and clock / time-zone changes into <see cref="IWakeSignal"/>. The handlers only raise the
/// signal; the background service does the work on its own thread. Not verifiable off Windows.
/// </summary>
public sealed class SystemEventsWakeSignal : IWakeSignal, IDisposable
{
    public SystemEventsWakeSignal()
    {
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.TimeChanged += OnTimeChanged;
    }

    public event Action<string>? Signalled;

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.TimeChanged -= OnTimeChanged;
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            Signalled?.Invoke("resume from sleep");
    }

    private void OnTimeChanged(object? sender, EventArgs e)
    {
        // TimeZoneInfo.Local is cached for the life of the process; without this the re-check would use the old time zone.
        TimeZoneInfo.ClearCachedData();
        Signalled?.Invoke("system time or time zone changed");
    }
}
