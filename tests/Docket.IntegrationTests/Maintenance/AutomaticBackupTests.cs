using Docket.Core.Maintenance;
using Docket.Core.Notifications;
using Docket.Core.Settings;
using Docket.Infrastructure.Maintenance;
using Docket.Infrastructure.Persistence;
using Docket.IntegrationTests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Docket.IntegrationTests.Maintenance;

public sealed class AutomaticBackupTests : IAsyncLifetime
{
    private readonly TestEnvironment _env = new();
    private DateTimeOffset _now = new(2026, 12, 21, 8, 0, 0, TimeSpan.Zero); // a Monday
    private BackupService _backups = null!;
    private ISettingsService _settings = null!;
    private AutomaticBackupStatus _status = null!;
    private ScheduledBackupService _scheduled = null!;

    private sealed class Clock(Func<DateTimeOffset> now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now();
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class NoWake : IWakeSignal
    {
        public event Action<string>? Signalled { add { } remove { } }
    }

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
        var clock = new Clock(() => _now);
        _settings = _env.Get<ISettingsService>();
        _backups = new BackupService(_env.Get<IDbContextFactory<DocketDbContext>>(), _env.Paths, clock, _settings, NullLogger<BackupService>.Instance);
        _status = new AutomaticBackupStatus();
        _scheduled = new ScheduledBackupService(_backups, _settings, new NoWake(), _status, _env.Paths, clock, NullLogger<ScheduledBackupService>.Instance);
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    private async Task AddRemindersAsync(int count)
    {
        await using var db = await _env.CreateContextAsync();
        for (var i = 0; i < count; i++)
            db.PaymentReminders.Add(ReminderFactory.Create());
        await db.SaveChangesAsync();
    }

    private async Task<int> CountRemindersAsync()
    {
        await using var db = await _env.CreateContextAsync();
        return await db.PaymentReminders.CountAsync();
    }

    [Fact]
    public async Task CreateAutomaticBackupAsync_IsNamedAndListedAsAutomatic()
    {
        var auto = await _backups.CreateAutomaticBackupAsync();
        _now = _now.AddSeconds(5);
        var manual = await _backups.CreateBackupAsync();

        Assert.StartsWith("backup-auto-", auto.Name);
        Assert.True(auto.IsAutomatic);
        Assert.StartsWith("backup-2", manual.Name);
        Assert.False(manual.IsAutomatic);
        var list = await _backups.ListBackupsAsync();
        Assert.Single(list, b => b.IsAutomatic);
        Assert.Single(list, b => !b.IsAutomatic);
    }

    [Fact]
    public async Task ListAutomaticBackupTimesAsync_ReturnsOnlyAutomaticOnes()
    {
        await _backups.CreateBackupAsync();
        _now = _now.AddSeconds(3);
        var auto = await _backups.CreateAutomaticBackupAsync();

        Assert.Equal([auto.CreatedUtc], await _backups.ListAutomaticBackupTimesAsync());
    }

    [Fact]
    public async Task CreateAutomaticBackupAsync_HoldsEveryReminder_NotJustTheLastTen()
    {
        await AddRemindersAsync(37);
        var info = await _backups.CreateAutomaticBackupAsync();

        await using var backupDb = new SqliteConnection($"Data Source={Path.Combine(_env.Paths.BackupsDirectory, info.Name, "reminders.db")};Mode=ReadOnly;Pooling=False");
        await backupDb.OpenAsync();
        await using var cmd = backupDb.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM PaymentReminders";
        Assert.Equal(37L, (long)(await cmd.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task Restore_OfAnAutomaticBackup_BringsBackAllReminders()
    {
        await AddRemindersAsync(25);
        var info = await _backups.CreateAutomaticBackupAsync();
        await using (var db = await _env.CreateContextAsync())
            await db.PaymentReminders.ExecuteDeleteAsync();
        _now = _now.AddHours(1);

        Assert.True(_backups.StageRestore(info.Name));
        SqliteConnection.ClearAllPools();
        var note = new RestoreApplier(_env.Paths, new Clock(() => _now), NullLogger<RestoreApplier>.Instance).ApplyIfStaged();

        Assert.NotNull(note);
        Assert.Equal(25, await CountRemindersAsync());
    }

    [Fact]
    public async Task Pruning_CountsAutomaticAndManualSeparately_AndHonoursTheSetting()
    {
        await _settings.SaveAsync(new AppSettings { BackupRetentionCount = 3 });

        var manual = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            _now = _now.AddSeconds(2);
            manual.Add((await _backups.CreateBackupAsync()).Name);
        }

        for (var i = 0; i < 6; i++)
        {
            _now = _now.AddSeconds(2);
            await _backups.CreateAutomaticBackupAsync();
        }

        var list = await _backups.ListBackupsAsync();
        Assert.Equal(3, list.Count(b => b.IsAutomatic));
        Assert.Equal(3, list.Count(b => !b.IsAutomatic));
        // The oldest manual backup went because of the manual limit, never because of the automatic ones.
        Assert.DoesNotContain(list, b => b.Name == manual[0]);
        Assert.Contains(list, b => b.Name == manual[3]);
    }

    [Fact]
    public async Task Pruning_AutomaticBackups_NeverRemoveManualOnes()
    {
        await _settings.SaveAsync(new AppSettings { BackupRetentionCount = 1 });
        var manual = await _backups.CreateBackupAsync();

        for (var i = 0; i < 4; i++)
        {
            _now = _now.AddSeconds(2);
            await _backups.CreateAutomaticBackupAsync();
        }

        Assert.Contains(await _backups.ListBackupsAsync(), b => b.Name == manual.Name);
        Assert.Single(await _backups.ListBackupsAsync(), b => b.IsAutomatic);
    }

    [Fact]
    public async Task Pruning_NeverTouchesBeforeRestoreFolders()
    {
        await _settings.SaveAsync(new AppSettings { BackupRetentionCount = 1 });
        var safety = Path.Combine(_env.Paths.BackupsDirectory, "before-restore-20261201-000000");
        Directory.CreateDirectory(safety);
        File.WriteAllText(Path.Combine(safety, "keep.txt"), "x");

        for (var i = 0; i < 3; i++)
        {
            _now = _now.AddSeconds(2);
            await _backups.CreateAutomaticBackupAsync();
        }

        Assert.True(File.Exists(Path.Combine(safety, "keep.txt")));
    }

    [Fact]
    public async Task CheckOnce_NoAutomaticBackupYet_MakesOneAndClearsFailures()
    {
        var wait = await _scheduled.CheckOnceAsync(CancellationToken.None);

        Assert.Equal(BackupSchedule.CheckInterval, wait);
        Assert.Single(await _backups.ListBackupsAsync(), b => b.IsAutomatic);
        Assert.Equal(0, _status.ConsecutiveFailures);
    }

    [Fact]
    public async Task CheckOnce_AlreadyBackedUpThisWeek_DoesNothing()
    {
        await _scheduled.CheckOnceAsync(CancellationToken.None); // Monday
        _now = _now.AddDays(3); // Thursday

        await _scheduled.CheckOnceAsync(CancellationToken.None);

        Assert.Single(await _backups.ListBackupsAsync());
    }

    [Fact]
    public async Task CheckOnce_NextMonday_MakesTheNextBackup()
    {
        await _scheduled.CheckOnceAsync(CancellationToken.None);
        _now = _now.AddDays(7).AddSeconds(5);

        await _scheduled.CheckOnceAsync(CancellationToken.None);

        Assert.Equal(2, (await _backups.ListBackupsAsync()).Count(b => b.IsAutomatic));
    }

    [Fact]
    public async Task CheckOnce_Disabled_DoesNothing()
    {
        await _settings.SaveAsync(new AppSettings { AutoBackupEnabled = false });

        await _scheduled.CheckOnceAsync(CancellationToken.None);

        Assert.Empty(await _backups.ListBackupsAsync());
    }

    [Fact]
    public async Task CheckOnce_RestoreIsStaged_DoesNothing()
    {
        var manual = await _backups.CreateBackupAsync();
        Assert.True(_backups.StageRestore(manual.Name));

        await _scheduled.CheckOnceAsync(CancellationToken.None);

        Assert.DoesNotContain(await _backups.ListBackupsAsync(), b => b.IsAutomatic);
    }

    [Fact]
    public async Task CheckOnce_BackupFails_CountsFailureAndBacksOff_ThenRecovers()
    {
        // A file where the Backups folder should be makes the backup fail without touching anything else.
        Directory.Delete(_env.Paths.BackupsDirectory, recursive: true);
        File.WriteAllText(_env.Paths.BackupsDirectory, "not a folder");

        var first = await _scheduled.CheckOnceAsync(CancellationToken.None);
        var second = await _scheduled.CheckOnceAsync(CancellationToken.None);

        Assert.Equal(2, _status.ConsecutiveFailures);
        Assert.Equal(BackupSchedule.RetryDelay(1), first);
        Assert.Equal(BackupSchedule.RetryDelay(2), second);
        Assert.True(second > first);

        File.Delete(_env.Paths.BackupsDirectory);
        Directory.CreateDirectory(_env.Paths.BackupsDirectory);
        await _scheduled.CheckOnceAsync(CancellationToken.None);

        Assert.Equal(0, _status.ConsecutiveFailures);
        Assert.Single(await _backups.ListBackupsAsync(), b => b.IsAutomatic);
    }

    [Theory]
    [InlineData("backup-20261221-080000", true, false)]
    [InlineData("backup-auto-20261221-080000", true, true)]
    [InlineData("backup-auto-", false, false)]
    [InlineData("backup-auto-20261221-0800", false, false)]
    [InlineData("backup-auto-20261221-080000-x", false, false)]
    [InlineData("before-restore-20261221-080000", false, false)]
    [InlineData("backup-..", false, false)]
    public void TryParseName_AcceptsOnlyExactBackupNames(string name, bool valid, bool automatic)
    {
        Assert.Equal(valid, BackupLayout.TryParseName(name, out _, out var isAuto));
        if (valid)
            Assert.Equal(automatic, isAuto);
    }

    [Theory]
    [InlineData(10L * 1024 * 1024 * 1024, 1L * 1024 * 1024 * 1024, true)]
    [InlineData(1L * 1024 * 1024 * 1024, 1L * 1024 * 1024 * 1024, false)] // no room for a second copy
    [InlineData(60L * 1024 * 1024, 0, true)]
    [InlineData(10L * 1024 * 1024, 0, false)]
    public void HasRoomFor_NeedsTheDataSizePlusMargin(long available, long data, bool expected)
        => Assert.Equal(expected, BackupLayout.HasRoomFor(available, data));
}
