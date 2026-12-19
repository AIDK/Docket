using Docket.Core.Maintenance;
using Docket.Infrastructure.Maintenance;
using Docket.Infrastructure.Persistence;
using Docket.IntegrationTests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Docket.IntegrationTests.Maintenance;

public sealed class BackupServiceTests : IAsyncLifetime
{
    private readonly TestEnvironment _env = new();
    private DateTimeOffset _now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    private BackupService _backups = null!;
    private RestoreApplier _restore = null!;

    private sealed class Clock(Func<DateTimeOffset> now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now();
    }

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
        var clock = new Clock(() => _now);
        _backups = new BackupService(_env.Get<IDbContextFactory<DocketDbContext>>(), _env.Paths, clock, _env.Get<Docket.Core.Settings.ISettingsService>(), NullLogger<BackupService>.Instance);
        _restore = new RestoreApplier(_env.Paths, clock, NullLogger<RestoreApplier>.Instance);
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    private string WriteEmail(string name, string content)
    {
        var folder = Path.Combine(_env.Paths.EmailsDirectory, "2026", "12", "x");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, name);
        File.WriteAllText(file, content);
        return file;
    }

    private async Task AddReminderAsync()
    {
        await using var db = await _env.CreateContextAsync();
        db.PaymentReminders.Add(ReminderFactory.Create());
        await db.SaveChangesAsync();
    }

    private async Task<int> CountRemindersAsync()
    {
        await using var db = await _env.CreateContextAsync();
        return await db.PaymentReminders.CountAsync();
    }

    [Fact]
    public async Task CreateBackupAsync_WithDataAndEmails_WritesDatabaseAndEmailCopy()
    {
        await AddReminderAsync();
        WriteEmail("original.msg", "mail");

        var info = await _backups.CreateBackupAsync();

        var folder = Path.Combine(_env.Paths.BackupsDirectory, info.Name);
        Assert.True(File.Exists(Path.Combine(folder, "reminders.db")));
        Assert.Equal("mail", File.ReadAllText(Path.Combine(folder, "Emails", "2026", "12", "x", "original.msg")));
        Assert.True(info.SizeBytes > 0);
        Assert.Equal(info.Name, Assert.Single(await _backups.ListBackupsAsync()).Name);
        Assert.DoesNotContain(Directory.GetDirectories(_env.Paths.BackupsDirectory), d => Path.GetFileName(d).StartsWith(".tmp-"));
    }

    [Fact]
    public async Task CreateBackupAsync_WithMoreThanKeepCount_RemovesTheOldest()
    {
        for (var i = 0; i < BackupLayout.DefaultKeepCount + 2; i++)
        {
            _now = _now.AddMinutes(1);
            await _backups.CreateBackupAsync();
        }

        var list = await _backups.ListBackupsAsync();
        Assert.Equal(BackupLayout.DefaultKeepCount, list.Count);
        Assert.Equal(_now.UtcDateTime.ToString("yyyyMMdd-HHmmss"), list[0].Name["backup-".Length..]);
    }

    [Fact]
    public async Task CreateBackupAsync_SameSecondTwice_FailsWithoutHarmingTheFirst()
    {
        await _backups.CreateBackupAsync();

        await Assert.ThrowsAsync<IOException>(() => _backups.CreateBackupAsync());

        Assert.Single(await _backups.ListBackupsAsync());
    }

    [Fact]
    public async Task ListBackups_WithIncompleteOrForeignFolders_IgnoresThem()
    {
        Directory.CreateDirectory(Path.Combine(_env.Paths.BackupsDirectory, "backup-20261218-100000")); // no db
        Directory.CreateDirectory(Path.Combine(_env.Paths.BackupsDirectory, "notes"));
        File.WriteAllText(Path.Combine(_env.Paths.BackupsDirectory, "pre-migration-x.db"), "x");

        Assert.Empty(await _backups.ListBackupsAsync());
    }

    [Theory]
    [InlineData("..")]
    [InlineData("..\\Database")]
    [InlineData("backup-20261218-100000\\..\\..")]
    [InlineData("backup-nonsense")]
    [InlineData("")]
    public void StageRestore_WithBadName_ReturnsFalseAndStagesNothing(string name)
    {
        Assert.False(_backups.StageRestore(name));
        Assert.False(File.Exists(Path.Combine(_env.Paths.BackupsDirectory, "pending-restore.txt")));
    }

    [Fact]
    public async Task Restore_AfterDataWasLost_BringsBackRemindersAndEmailsAndKeepsThePreviousData()
    {
        await AddReminderAsync();
        var mail = WriteEmail("original.msg", "mail");
        var info = await _backups.CreateBackupAsync();

        // Later: the reminder is gone, the email changed, and a new reminder exists.
        await using (var db = await _env.CreateContextAsync())
            await db.PaymentReminders.ExecuteDeleteAsync();
        await AddReminderAsync();
        await AddReminderAsync();
        File.WriteAllText(mail, "changed");
        _now = _now.AddHours(1);

        Assert.True(_backups.StageRestore(info.Name));
        SqliteConnection.ClearAllPools(); // as at startup: nothing has the database open yet
        var note = _restore.ApplyIfStaged();

        Assert.NotNull(note);
        Assert.Equal(1, await CountRemindersAsync());
        Assert.Equal("mail", File.ReadAllText(mail));
        Assert.False(File.Exists(Path.Combine(_env.Paths.BackupsDirectory, "pending-restore.txt")));
        var safety = Assert.Single(Directory.GetDirectories(_env.Paths.BackupsDirectory, "before-restore-*"));
        Assert.Equal("changed", File.ReadAllText(Path.Combine(safety, "Emails", "2026", "12", "x", "original.msg")));
        Assert.True(File.Exists(Path.Combine(safety, "reminders.db")));
        Assert.Single(await _backups.ListBackupsAsync()); // the safety copy is not offered as a normal backup
        Assert.False(File.Exists(Path.Combine(_env.Paths.BackupsDirectory, "restore-in-progress.txt")));
    }

    [Fact]
    public void ApplyIfStaged_WithNothingStaged_ReturnsNull()
    {
        Assert.Null(_restore.ApplyIfStaged());
    }

    [Fact]
    public async Task ApplyIfStaged_WhenBackupWasDeletedAfterStaging_ChangesNothing()
    {
        await AddReminderAsync();
        var info = await _backups.CreateBackupAsync();
        Assert.True(_backups.StageRestore(info.Name));
        Directory.Delete(Path.Combine(_env.Paths.BackupsDirectory, info.Name), recursive: true);
        SqliteConnection.ClearAllPools();

        var note = _restore.ApplyIfStaged();

        Assert.Contains("incomplete", note);
        Assert.Equal(1, await CountRemindersAsync());
        Assert.False(File.Exists(Path.Combine(_env.Paths.BackupsDirectory, "pending-restore.txt")));
    }

    [Fact]
    public async Task ApplyIfStaged_WhenCopyingTheBackupFailsHalfway_PutsThePreviousDataBack()
    {
        if (OperatingSystem.IsWindows())
            return; // the failure is injected with a dangling symbolic link, which needs privileges on Windows

        await AddReminderAsync();
        var mail = WriteEmail("original.msg", "current");
        var info = await _backups.CreateBackupAsync();
        await AddReminderAsync(); // current data now differs from the backup: 2 reminders
        File.WriteAllText(mail, "newer");
        // A link to nothing inside the backup: copying it fails after the live data was already moved aside.
        File.CreateSymbolicLink(Path.Combine(_env.Paths.BackupsDirectory, info.Name, "Emails", "broken.msg"), "/nonexistent/target");
        Assert.True(_backups.StageRestore(info.Name));
        SqliteConnection.ClearAllPools();

        var note = _restore.ApplyIfStaged();

        Assert.Contains("left as it was", note);
        Assert.Equal("newer", File.ReadAllText(mail));
        Assert.Equal(2, await CountRemindersAsync());
        Assert.False(File.Exists(Path.Combine(_env.Paths.EmailsDirectory, "broken.msg")));
        Assert.False(File.Exists(Path.Combine(_env.Paths.BackupsDirectory, "restore-in-progress.txt")));
    }

    [Fact]
    public async Task ApplyIfStaged_TwiceInTheSameSecond_NeverReusesASafetyFolder()
    {
        await AddReminderAsync();
        var info = await _backups.CreateBackupAsync();
        for (var i = 0; i < 2; i++)
        {
            Assert.True(_backups.StageRestore(info.Name));
            SqliteConnection.ClearAllPools();
            Assert.StartsWith("Restored", _restore.ApplyIfStaged());
        }

        Assert.Equal(2, Directory.GetDirectories(_env.Paths.BackupsDirectory, "before-restore-*").Length);
    }

    [Fact]
    public async Task ApplyIfStaged_WhenTheBackupDatabaseIsDamaged_ChangesNothing()
    {
        await AddReminderAsync();
        var mail = WriteEmail("original.msg", "current");
        var info = await _backups.CreateBackupAsync();
        await AddReminderAsync();
        File.WriteAllText(Path.Combine(_env.Paths.BackupsDirectory, info.Name, "reminders.db"), "this is not a database, just garbage text padding padding padding padding");
        Assert.True(_backups.StageRestore(info.Name));
        SqliteConnection.ClearAllPools();

        var note = _restore.ApplyIfStaged();

        Assert.Contains("damaged", note);
        Assert.Equal(2, await CountRemindersAsync());
        Assert.Equal("current", File.ReadAllText(mail));
        Assert.Empty(Directory.GetDirectories(_env.Paths.BackupsDirectory, "before-restore-*"));
    }

    [Fact]
    public async Task CreateBackupAsync_WithOldLeftovers_RemovesUnfinishedBackupsButKeepsSafetyCopies()
    {
        Directory.CreateDirectory(Path.Combine(_env.Paths.BackupsDirectory, ".tmp-backup-20200101-000000"));
        Directory.CreateDirectory(Path.Combine(_env.Paths.BackupsDirectory, "before-restore-20200101-000001"));

        await _backups.CreateBackupAsync();

        Assert.Empty(Directory.GetDirectories(_env.Paths.BackupsDirectory, ".tmp-*"));
        Assert.Single(Directory.GetDirectories(_env.Paths.BackupsDirectory, "before-restore-*"));
    }

    [Fact]
    public async Task ApplyIfStaged_AfterAnInterruptedRestore_PutsThePreviousDataBack()
    {
        await AddReminderAsync();
        var mail = WriteEmail("original.msg", "previous");
        // Simulate a kill: the data was moved aside, the live paths hold a partial restore, the marker survived.
        var safety = Path.Combine(_env.Paths.BackupsDirectory, "before-restore-20261218-100000");
        Directory.CreateDirectory(safety);
        SqliteConnection.ClearAllPools();
        File.Move(_env.Paths.DatabaseFile, Path.Combine(safety, "reminders.db"));
        Directory.Move(_env.Paths.EmailsDirectory, Path.Combine(safety, "Emails"));
        Directory.CreateDirectory(_env.Paths.EmailsDirectory);
        File.WriteAllText(Path.Combine(_env.Paths.EmailsDirectory, "partial.tmp"), "x");
        File.WriteAllText(Path.Combine(_env.Paths.BackupsDirectory, "restore-in-progress.txt"), "before-restore-20261218-100000");

        var note = _restore.ApplyIfStaged();

        Assert.Contains("put your previous data back", note);
        Assert.Equal(1, await CountRemindersAsync());
        Assert.Equal("previous", File.ReadAllText(mail));
        Assert.False(File.Exists(Path.Combine(_env.Paths.EmailsDirectory, "partial.tmp")));
        Assert.Null(_restore.ApplyIfStaged()); // told once
    }

    [Fact]
    public void ApplyIfStaged_WithAFinishedRestoreMarker_SaysNothing()
    {
        File.WriteAllText(Path.Combine(_env.Paths.BackupsDirectory, "restore-in-progress.txt"), "done");

        Assert.Null(_restore.ApplyIfStaged());
        Assert.False(File.Exists(Path.Combine(_env.Paths.BackupsDirectory, "restore-in-progress.txt")));
    }

    [Fact]
    public void ApplyIfStaged_WithAMarkerPointingOutsideBackups_DoesNotTouchData()
    {
        File.WriteAllText(Path.Combine(_env.Paths.BackupsDirectory, "restore-in-progress.txt"), "..");

        var note = _restore.ApplyIfStaged();

        Assert.Contains("could not put your previous data back", note);
    }
}
