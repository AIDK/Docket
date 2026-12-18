using Docket.Core.Import;
using Docket.Core.Reminders;
using Docket.Desktop.Presentation;

namespace Docket.Desktop.ViewModels;

/// <summary>One line of the Recent Activity card.</summary>
public sealed class ActivityRowViewModel
{
    public ActivityRowViewModel(ActivityItem item, DateTime nowLocal)
    {
        Kind = item.Kind;
        Title = ActivityText.Title(item.Kind);
        Detail = $"{SafeFileName.ForDisplay(item.Who)} \u2022 {ActivityText.When(item.OccurredUtc, nowLocal)}";
    }

    public ActivityKind Kind { get; }
    public string Title { get; }
    public string Detail { get; }
}
