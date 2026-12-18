using Docket.Core.Reminders;

namespace Docket.Desktop.ViewModels;

/// <summary>One day cell of the dashboard calendar. <see cref="Marker"/> is the most urgent open reminder due that day, or null.</summary>
public sealed record CalendarDayViewModel(DateOnly Date, bool InMonth, bool IsToday, bool IsSelected, EffectiveStatus? Marker, int DueCount)
{
    public string Number => Date.Day.ToString(System.Globalization.CultureInfo.CurrentCulture);

    public string AutomationName => DueCount switch
    {
        0 => Date.ToString("d MMMM yyyy", System.Globalization.CultureInfo.CurrentCulture),
        1 => $"{Date.ToString("d MMMM yyyy", System.Globalization.CultureInfo.CurrentCulture)}, 1 payment due",
        _ => $"{Date.ToString("d MMMM yyyy", System.Globalization.CultureInfo.CurrentCulture)}, {DueCount} payments due",
    };
}
