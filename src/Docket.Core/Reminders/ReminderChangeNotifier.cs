namespace Docket.Core.Reminders;

/// <summary>
/// Tells the rest of the application that reminders were added, changed or removed, so things that summarise them
/// (the counts in the menu) can refresh. The event is raised on whichever thread made the change.
/// </summary>
public sealed class ReminderChangeNotifier
{
    public event EventHandler? Changed;

    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
