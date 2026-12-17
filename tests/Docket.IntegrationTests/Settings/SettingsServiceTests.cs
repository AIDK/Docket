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
        });
        var loaded = await service.GetAsync();

        Assert.Equal(new TimeOnly(7, 45), loaded.NotifyTime);
        Assert.Equal(60, loaded.LongOverdueDays);
        Assert.Equal(ReminderPreference.SevenDaysBefore, loaded.DefaultReminderPreference);
        Assert.True(loaded.StartMinimised);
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
}
