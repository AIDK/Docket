namespace Docket.Core.Reminders;

/// <summary>The days a month calendar shows: always six weeks of seven days, Monday first, including the neighbouring months' days.</summary>
public static class MonthGrid
{
    public const int Days = 42;

    public static IReadOnlyList<DateOnly> Build(int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        var offset = ((int)first.DayOfWeek + 6) % 7; // Monday = 0
        var start = first.AddDays(-offset);
        return [.. Enumerable.Range(0, Days).Select(start.AddDays)];
    }
}
