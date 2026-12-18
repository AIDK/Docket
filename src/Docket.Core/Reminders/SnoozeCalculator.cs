namespace Docket.Core.Reminders;

/// <summary>Works out the UTC moment a snooze ends: a number of local days ahead, at the person's notification time.</summary>
public static class SnoozeCalculator
{
    public static DateTime UntilUtc(SnoozeOption option, DateOnly today, TimeOnly notifyTime, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var days = option switch
        {
            SnoozeOption.Tomorrow => 1,
            SnoozeOption.InThreeDays => 3,
            SnoozeOption.InOneWeek => 7,
            _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
        };

        var local = today.AddDays(days).ToDateTime(notifyTime, DateTimeKind.Unspecified);
        // A time skipped by the start of daylight saving does not exist; move to the first moment that does.
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }
}
