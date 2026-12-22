using Docket.Core.Entities;

namespace Docket.Desktop.ViewModels;

/// <summary>"Every week" or "Every month" in the repeat choice list.</summary>
public sealed record RecurrenceOption(RecurrenceType Value, string Label)
{
    public static IReadOnlyList<RecurrenceOption> All { get; } =
    [
        new(RecurrenceType.Weekly, "Every week"),
        new(RecurrenceType.Monthly, "Every month"),
    ];

    public static RecurrenceOption For(RecurrenceType type) => All.FirstOrDefault(o => o.Value == type) ?? All[0];
}
