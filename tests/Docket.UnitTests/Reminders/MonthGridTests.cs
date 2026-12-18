using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class MonthGridTests
{
    [Fact]
    public void Build_December2026_StartsOnMondayAndShowsSixWeeks()
    {
        var days = MonthGrid.Build(2026, 12); // 1 December 2026 is a Tuesday

        Assert.Equal(MonthGrid.Days, days.Count);
        Assert.Equal(new DateOnly(2026, 11, 30), days[0]);
        Assert.Equal(DayOfWeek.Monday, days[0].DayOfWeek);
        Assert.Equal(new DateOnly(2027, 1, 10), days[^1]);
    }

    [Fact]
    public void Build_MonthStartingOnMonday_HasNoLeadingDaysFromPreviousMonth()
        => Assert.Equal(new DateOnly(2026, 6, 1), MonthGrid.Build(2026, 6)[0]); // 1 June 2026 is a Monday

    [Fact]
    public void Build_MonthStartingOnSunday_ShowsSixLeadingDays()
        => Assert.Equal(new DateOnly(2026, 2, 23), MonthGrid.Build(2026, 3)[0]); // 1 March 2026 is a Sunday
}
