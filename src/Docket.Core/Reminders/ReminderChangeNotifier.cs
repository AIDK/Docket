namespace Docket.Core.Reminders;

/// <summary>
/// Tells the rest of the application that reminders were added, changed or removed, so things that summarise them
/// (the counts in the menu) can refresh. The event is raised on whichever thread made the change.
/// </summary>
public sealed class ReminderChangeNotifier
{
    public event EventHandler? Changed;

    /// <summary>
    /// Calls every subscriber. A subscriber that throws is skipped over: the change is already saved, so it must not make the
    /// operation that raised it look failed. Subscribers are responsible for logging their own errors.
    /// </summary>
    public void NotifyChanged()
    {
        var handlers = Changed;
        if (handlers is null)
            return;

        foreach (var handler in handlers.GetInvocationList().Cast<EventHandler>())
        {
            try
            {
                handler(this, EventArgs.Empty);
            }
            catch (Exception)
            {
                // Deliberately ignored; see the summary.
            }
        }
    }
}
