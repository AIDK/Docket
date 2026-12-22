namespace Docket.Desktop.ViewModels;

/// <summary>One entry of the weekday or day-of-month choice list.</summary>
public sealed record DayOption(int Value, string Label)
{
    public static IReadOnlyList<DayOption> Weekdays { get; } =
    [
        .. Enumerable.Range(1, 7).Select(d => new DayOption(d, Docket.Core.Reminders.RecurrenceSchedule.DayName(d))),
    ];

    public static IReadOnlyList<DayOption> DaysOfMonth { get; } =
    [
        .. Enumerable.Range(1, 31).Select(d => new DayOption(d, d >= 29 ? $"{Docket.Core.Reminders.RecurrenceSchedule.Ordinal(d)} (last day in shorter months)" : Docket.Core.Reminders.RecurrenceSchedule.Ordinal(d))),
    ];
}
