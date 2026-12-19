namespace Docket.Core.Maintenance;

/// <summary>
/// When an automatic backup is due. Pure, so it is tested with plain dates. Weekly on the chosen weekday (Monday or Friday): a backup
/// is due as soon as the most recent such day has come and no automatic backup was made since the start of that day. A computer that
/// was off on that day therefore backs up at its next start instead of skipping the week.
/// </summary>
public static class BackupSchedule
{
    public static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromHours(12);

    public static bool IsAllowedDay(DayOfWeek day) => day is DayOfWeek.Monday or DayOfWeek.Friday;

    /// <param name="automaticBackupsUtc">Creation times of the existing automatic backups (any order, may be empty).</param>
    public static bool IsDue(bool enabled, DayOfWeek day, DateTime utcNow, IEnumerable<DateTime> automaticBackupsUtc, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(automaticBackupsUtc);
        ArgumentNullException.ThrowIfNull(zone);
        if (!enabled)
            return false;

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(AsUtc(utcNow), zone));
        var scheduled = MostRecent(day, today);

        var newest = DateOnly.MinValue;
        var any = false;
        foreach (var created in automaticBackupsUtc)
        {
            var local = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(AsUtc(created), zone));
            if (!any || local > newest)
                newest = local;
            any = true;
        }

        // A newest backup dated after the scheduled day (also a clock that went backwards) counts as done.
        return !any || newest < scheduled;
    }

    /// <summary>The latest date up to and including <paramref name="today"/> that falls on <paramref name="day"/>.</summary>
    public static DateOnly MostRecent(DayOfWeek day, DateOnly today)
    {
        var back = ((int)today.DayOfWeek - (int)day + 7) % 7;
        return today.AddDays(-back);
    }

    /// <summary>How long to wait after the given number of failures in a row: 30 minutes, doubling, at most 12 hours.</summary>
    public static TimeSpan RetryDelay(int consecutiveFailures)
    {
        if (consecutiveFailures <= 0)
            return CheckInterval;
        var doublings = Math.Min(consecutiveFailures - 1, 10);
        var delay = TimeSpan.FromTicks(CheckInterval.Ticks * (1L << doublings));
        return delay > MaxRetryDelay ? MaxRetryDelay : delay;
    }

    private static DateTime AsUtc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
