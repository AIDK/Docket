using Docket.Core.Reminders;

namespace Docket.Desktop.ViewModels;

/// <summary>
/// Remembers the dashboard's VAT / Recurring / Standard filter while the app runs. The dashboard page is created afresh each time it is
/// opened, so the choice lives here (one instance for the whole session) and the page reads it back. Not saved across restarts.
/// </summary>
public sealed class DashboardFilterState
{
    public ReminderKindFilter Kind { get; set; }
}
