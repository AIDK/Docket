using Docket.Core.Maintenance;

namespace Docket.UnitTests.Maintenance;

public class BackupScheduleTests
{
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;
    // 2026-12-21 is a Monday, 2026-12-25 a Friday.
    private static DateTime At(int day, int hour = 12) => new(2026, 12, day, hour, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void IsDue_Disabled_False()
        => Assert.False(BackupSchedule.IsDue(false, DayOfWeek.Monday, At(21), [], Utc));

    [Fact]
    public void IsDue_NoBackupYet_TrueOnAnyDay()
        => Assert.True(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(23), [], Utc)); // a Wednesday

    [Fact]
    public void IsDue_BackupMadeOnTheScheduledDay_False()
        => Assert.False(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(21, 18), [At(21, 8)], Utc));

    [Fact]
    public void IsDue_ScheduledDayHasComeAndLastBackupIsFromTheWeekBefore_True()
        => Assert.True(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(21, 0), [At(14, 9)], Utc));

    [Fact]
    public void IsDue_ComputerWasOffOnMonday_TrueOnTuesdayAndAfterwards()
    {
        Assert.True(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(22), [At(14)], Utc));
        Assert.True(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(26), [At(14)], Utc));
    }

    [Fact]
    public void IsDue_MidweekBackupAfterAFirstStart_NotDueUntilNextScheduledDay()
    {
        // First start on a Wednesday made a backup; Thursday to Sunday nothing is due, the next Monday it is.
        var backups = new[] { At(23) };
        Assert.False(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(27), backups, Utc));
        Assert.False(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(27, 23), backups, Utc));
        Assert.True(BackupSchedule.IsDue(true, DayOfWeek.Monday, new DateTime(2026, 12, 28, 0, 0, 1, DateTimeKind.Utc), backups, Utc));
    }

    [Fact]
    public void IsDue_Friday_DueFromFridayNotBefore()
    {
        var last = new[] { At(18, 10) }; // previous Friday
        Assert.False(BackupSchedule.IsDue(true, DayOfWeek.Friday, At(24), last, Utc)); // Thursday
        Assert.True(BackupSchedule.IsDue(true, DayOfWeek.Friday, At(25), last, Utc)); // Friday
    }

    [Fact]
    public void IsDue_NewestBackupOnlyCountsByItsNewest()
        => Assert.False(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(22), [At(1), At(21), At(7)], Utc));

    [Fact]
    public void IsDue_ClockWentBackwards_BackupFromTheFutureCountsAsDone()
        => Assert.False(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(22), [At(30)], Utc));

    [Fact]
    public void IsDue_UsesLocalDates_NotUtcDates()
    {
        // UTC+2: Monday 2026-12-21 at 23:30 UTC is already Tuesday locally; a backup made at 00:30 local Monday = 22:30 UTC Sunday.
        var zone = TimeZoneInfo.CreateCustomTimeZone("test+2", TimeSpan.FromHours(2), "test", "test");
        var sundayEvening = new DateTime(2026, 12, 20, 22, 30, 0, DateTimeKind.Utc); // Monday 00:30 local
        Assert.False(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(21, 5), [sundayEvening], zone)); // done on local Monday
        Assert.True(BackupSchedule.IsDue(true, DayOfWeek.Monday, At(21, 5), [sundayEvening], Utc)); // in UTC that backup was on Sunday
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, 21, 21)]
    [InlineData(DayOfWeek.Monday, 27, 21)]
    [InlineData(DayOfWeek.Monday, 28, 28)]
    [InlineData(DayOfWeek.Friday, 25, 25)]
    [InlineData(DayOfWeek.Friday, 24, 18)]
    public void MostRecent_ReturnsLatestMatchingDayUpToToday(DayOfWeek day, int today, int expected)
        => Assert.Equal(new DateOnly(2026, 12, expected), BackupSchedule.MostRecent(day, new DateOnly(2026, 12, today)));

    [Theory]
    [InlineData(DayOfWeek.Monday, true)]
    [InlineData(DayOfWeek.Friday, true)]
    [InlineData(DayOfWeek.Sunday, false)]
    [InlineData(DayOfWeek.Wednesday, false)]
    public void IsAllowedDay_OnlyMondayAndFriday(DayOfWeek day, bool allowed)
        => Assert.Equal(allowed, BackupSchedule.IsAllowedDay(day));

    [Theory]
    [InlineData(0, 30)]
    [InlineData(1, 30)]
    [InlineData(2, 60)]
    [InlineData(3, 120)]
    [InlineData(6, 720)]
    [InlineData(50, 720)]
    public void RetryDelay_DoublesFromThirtyMinutesUpToTwelveHours(int failures, int minutes)
        => Assert.Equal(TimeSpan.FromMinutes(minutes), BackupSchedule.RetryDelay(failures));
}
