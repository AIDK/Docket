using Docket.Core.Entities;
using Docket.Desktop.Presentation;

namespace Docket.Desktop.ViewModels;

/// <summary>One entry of the "remind me" choice list.</summary>
public sealed record ReminderPreferenceOption(ReminderPreference Value, string Label)
{
    public static IReadOnlyList<ReminderPreferenceOption> All { get; } =
    [
        .. new[]
        {
            ReminderPreference.OnDueDate, ReminderPreference.OneDayBefore, ReminderPreference.ThreeDaysBefore,
            ReminderPreference.SevenDaysBefore, ReminderPreference.Custom,
        }.Select(p => new ReminderPreferenceOption(p, ReminderText.Preference(p))),
    ];

    /// <summary>The choices for a repeating reminder: a custom date makes no sense when the due date keeps moving.</summary>
    public static IReadOnlyList<ReminderPreferenceOption> Recurring { get; } = [.. All.Where(o => o.Value != ReminderPreference.Custom)];

    public static ReminderPreferenceOption For(ReminderPreference preference)
        => All.FirstOrDefault(o => o.Value == preference) ?? All[0];
}
