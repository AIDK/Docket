namespace Docket.Core.Notifications;

/// <summary>
/// Raised when something happened that can make notifications due earlier than the next scheduled check:
/// the computer resumed from sleep, or the system clock or time zone changed. May be raised on any thread.
/// </summary>
public interface IWakeSignal
{
    /// <summary>The argument is a short reason for the log, for example "resume".</summary>
    event Action<string>? Signalled;
}
