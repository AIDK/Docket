using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class SnoozeCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 18);
    private static readonly TimeOnly Nine = new(9, 0);

    [Theory]
    [InlineData(SnoozeOption.Tomorrow, 19)]
    [InlineData(SnoozeOption.InThreeDays, 21)]
    [InlineData(SnoozeOption.InOneWeek, 25)]
    public void UntilUtc_Utc_IsTheNotifyTimeOnThatDay(SnoozeOption option, int expectedDay)
        => Assert.Equal(new DateTime(2026, 12, expectedDay, 9, 0, 0, DateTimeKind.Unspecified),
            SnoozeCalculator.UntilUtc(option, Today, Nine, TimeZoneInfo.Utc));

    [Fact]
    public void UntilUtc_ZoneAheadOfUtc_ConvertsToUtc()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("test+2", TimeSpan.FromHours(2), "test", "test");
        Assert.Equal(new DateTime(2026, 12, 19, 7, 0, 0), SnoozeCalculator.UntilUtc(SnoozeOption.Tomorrow, Today, Nine, zone));
    }

    [Fact]
    public void UntilUtc_TimeSkippedByDaylightSaving_MovesToTheNextValidMoment()
    {
        // Clocks jump from 02:00 to 03:00 on 2026-03-08 in US Eastern time, so 02:30 does not exist.
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        }
        catch (TimeZoneNotFoundException)
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        }

        var utc = SnoozeCalculator.UntilUtc(SnoozeOption.Tomorrow, new DateOnly(2026, 3, 7), new TimeOnly(2, 30), zone);

        // 03:00 EDT is 07:00 UTC.
        Assert.Equal(new DateTime(2026, 3, 8, 7, 0, 0), utc);
    }
}
