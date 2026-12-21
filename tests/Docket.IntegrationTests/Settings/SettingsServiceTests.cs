using Docket.Core.Entities;
using Docket.Core.Settings;
using Docket.IntegrationTests.Support;
using Microsoft.EntityFrameworkCore;

namespace Docket.IntegrationTests.Settings;

public class SettingsServiceTests
{
    [Fact]
    public async Task GetAsync_FirstUse_ReturnsDefaults()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();

        var settings = await env.Get<ISettingsService>().GetAsync();

        Assert.Equal(new TimeOnly(9, 0), settings.NotifyTime);
        Assert.Equal(30, settings.LongOverdueDays);
    }

    [Fact]
    public async Task SaveAsync_ThenGet_RoundTrips()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();

        await service.SaveAsync(new AppSettings
        {
            NotifyTime = new TimeOnly(7, 45),
            LongOverdueDays = 60,
            DefaultReminderPreference = ReminderPreference.SevenDaysBefore,
            StartMinimised = true,
            KeepNoticesOnScreen = true,
        });
        var loaded = await service.GetAsync();

        Assert.Equal(new TimeOnly(7, 45), loaded.NotifyTime);
        Assert.Equal(60, loaded.LongOverdueDays);
        Assert.Equal(ReminderPreference.SevenDaysBefore, loaded.DefaultReminderPreference);
        Assert.True(loaded.StartMinimised);
        Assert.True(loaded.KeepNoticesOnScreen);
    }

    [Fact]
    public async Task GetAsync_FirstUse_KeepNoticesOnScreenIsOff()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();

        var loaded = await env.Get<ISettingsService>().GetAsync();

        Assert.False(loaded.KeepNoticesOnScreen);
    }

    [Fact]
    public async Task SaveAsync_CalledTwice_UpdatesTheSingleRow()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();

        await service.SaveAsync(new AppSettings { LongOverdueDays = 10 });
        await service.SaveAsync(new AppSettings { LongOverdueDays = 20 });

        await using var context = await env.CreateContextAsync();
        Assert.Equal(1, await context.ApplicationSettings.CountAsync());
        Assert.Equal(20, (await service.GetAsync()).LongOverdueDays);
    }

    [Fact]
    public async Task SaveAsync_InvalidSettings_ThrowsAndStoresNothing()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();

        await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync(new AppSettings { LongOverdueDays = 0 }));

        await using var context = await env.CreateContextAsync();
        Assert.Equal(0, await context.ApplicationSettings.CountAsync());
    }

    [Fact]
    public async Task SaveAsync_IdIgnoredFromCaller_StillStoresSingletonRow()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();

        await service.SaveAsync(new AppSettings { Id = 42, LongOverdueDays = 15 });

        Assert.Equal(15, (await service.GetAsync()).LongOverdueDays);
    }

    [Fact]
    public async Task GetAsync_ReturnsCopy_ChangesDoNotLeakWithoutSave()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();
        await service.SaveAsync(new AppSettings { LongOverdueDays = 15 });

        var first = await service.GetAsync();
        first.LongOverdueDays = 99;

        Assert.Equal(15, (await service.GetAsync()).LongOverdueDays);
    }

    [Fact]
    public async Task GetAsync_FirstUse_AccentIsTeal()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();

        Assert.Equal("teal", (await env.Get<ISettingsService>().GetAsync()).AccentId);
    }

    [Fact]
    public async Task SaveAsync_AccentChoice_RoundTrips()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();

        await service.SaveAsync(new AppSettings { AccentId = "lavender" });

        Assert.Equal("lavender", (await service.GetAsync()).AccentId);
    }

    [Fact]
    public async Task SaveAsync_UnknownAccent_ThrowsAndStoresNothing()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => env.Get<ISettingsService>().SaveAsync(new AppSettings { AccentId = "magenta" }));

        await using var context = await env.CreateContextAsync();
        Assert.Equal(0, await context.ApplicationSettings.CountAsync());
    }

    [Fact]
    public async Task GetAsync_UnknownAccentInDatabase_ReturnsDefaultSoLaterSavesStillWork()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();
        await service.SaveAsync(new AppSettings());
        await using (var context = await env.CreateContextAsync())
            await context.Database.ExecuteSqlRawAsync("UPDATE ApplicationSettings SET AccentId = 'from-a-newer-version'");

        var loaded = await service.GetAsync();
        await service.SaveAsync(loaded); // must not throw

        Assert.Equal("teal", loaded.AccentId);
    }

    [Fact]
    public async Task Backup_ContainsTheAccentChoice()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        await env.Get<ISettingsService>().SaveAsync(new AppSettings { AccentId = "sage" });

        var info = await env.Get<Docket.Core.Maintenance.IBackupService>().CreateBackupAsync();

        await using var backupDb = new Microsoft.Data.Sqlite.SqliteConnection(
            $"Data Source={Path.Combine(env.Paths.BackupsDirectory, info.Name, "reminders.db")};Mode=ReadOnly;Pooling=False");
        await backupDb.OpenAsync();
        await using var cmd = backupDb.CreateCommand();
        cmd.CommandText = "SELECT AccentId FROM ApplicationSettings";
        Assert.Equal("sage", (string?)await cmd.ExecuteScalarAsync());
    }

    [Fact]
    public async Task SetAccentAsync_ChangesOnlyTheAccent()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();
        await service.SaveAsync(new AppSettings { NotifyTime = new TimeOnly(7, 45), LongOverdueDays = 60, StartMinimised = true });

        await service.SetAccentAsync("rose");

        var loaded = await service.GetAsync();
        Assert.Equal("rose", loaded.AccentId);
        Assert.Equal(new TimeOnly(7, 45), loaded.NotifyTime);
        Assert.Equal(60, loaded.LongOverdueDays);
        Assert.True(loaded.StartMinimised);
    }

    [Fact]
    public async Task SetAccentAsync_NoSettingsRowYet_CreatesItWithDefaults()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();

        await service.SetAccentAsync("blue");

        var loaded = await service.GetAsync();
        Assert.Equal("blue", loaded.AccentId);
        Assert.Equal(30, loaded.LongOverdueDays);
        await using var context = await env.CreateContextAsync();
        Assert.Equal(1, await context.ApplicationSettings.CountAsync());
    }

    [Fact]
    public async Task SetAccentAsync_UnknownId_ThrowsAndChangesNothing()
    {
        await using var env = new TestEnvironment();
        await env.InitializeDatabaseAsync();
        var service = env.Get<ISettingsService>();
        await service.SetAccentAsync("sage");

        await Assert.ThrowsAsync<ArgumentException>(() => service.SetAccentAsync("magenta"));

        Assert.Equal("sage", (await service.GetAsync()).AccentId);
    }
}
