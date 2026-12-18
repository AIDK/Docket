using Docket.Core.Reminders;

namespace Docket.Desktop.ViewModels;

/// <summary>One entry of the Sort box.</summary>
public sealed record SortOption(ReminderSortKey Key, string Label)
{
    public override string ToString() => Label;
}
