using Docket.Core.Reminders;
using Docket.Core.Entities;
using Docket.Core.Notifications;
using Docket.Core.Settings;
using Docket.Infrastructure.Notifications;
using Docket.Infrastructure.Persistence;
using Docket.IntegrationTests.Support;
using static Docket.IntegrationTests.Support.RollerFactory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Docket.IntegrationTests.Notifications;

public sealed class ReminderBackgroundServiceTests : IAsyncLifetime
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero));
    private readonly TestEnvironment _env = new();
    private readonly CountingSink _sink = new();
    private readonly TestWakeSignal _wake = new();

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    private ReminderBackgroundService CreateService()
    {
        var settings = _env.Get<ISettingsService>();
        var engine = new NotificationEngine(
            _env.Get<IDbContextFactory<DocketDbContext>>(), settings, _sink, RollerFor(_env, _clock, new ReminderChangeNotifier()), _clock, NullLogger<NotificationEngine>.Instance);
        return new ReminderBackgroundService(engine, settings, _wake, NullLogger<ReminderBackgroundService>.Instance);
    }

    private async Task AddDueReminderAsync()
    {
        var reminder = ReminderFactory.Create();
        reminder.DueDate = new DateOnly(2026, 12, 18);
        reminder.ReminderDate = new DateOnly(2026, 12, 18);
        await using var db = await _env.CreateContextAsync();
        db.PaymentReminders.Add(reminder);
        await db.SaveChangesAsync();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for the background service.");
            await Task.Delay(20);
        }
    }

    [Fact]
    public async Task Service_OnStart_ChecksImmediately()
    {
        await AddDueReminderAsync();
        using var service = CreateService();

        await service.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _sink.Calls == 1);
        await service.StopAsync(CancellationToken.None);

        Assert.Equal(1, _sink.Calls);
    }

    [Fact]
    public async Task Service_WakeSignal_ChecksWithoutWaitingForTheInterval()
    {
        using var service = CreateService();
        await service.StartAsync(CancellationToken.None);
        await Task.Delay(200); // let the first (empty) pass finish; the next scheduled one is a minute away

        await AddDueReminderAsync();
        _wake.Raise("resume from sleep");
        await WaitUntilAsync(() => _sink.Calls == 1);
        await service.StopAsync(CancellationToken.None);

        Assert.Equal(1, _sink.Calls);
        Assert.Equal(0, _wake.Subscribers); // unsubscribed on stop
    }

    [Fact]
    public async Task Service_DeliveryFails_KeepsRunning()
    {
        await AddDueReminderAsync();
        _sink.FailNext = true;
        using var service = CreateService();
        await service.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _sink.Calls == 1); // failed delivery is recorded, not rethrown

        // The loop must survive a failed delivery and work on the next signal.
        await using (var db = await _env.CreateContextAsync())
        {
            var reminder = ReminderFactory.Create();
            reminder.DueDate = new DateOnly(2026, 12, 18);
            reminder.ReminderDate = new DateOnly(2026, 12, 18);
            db.PaymentReminders.Add(reminder);
            await db.SaveChangesAsync();
        }

        _wake.Raise("test");
        await WaitUntilAsync(() => _sink.Calls == 2);
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Service_StopWhileIdle_StopsPromptly()
    {
        using var service = CreateService();
        await service.StartAsync(CancellationToken.None);
        await Task.Delay(200);

        var stop = service.StopAsync(CancellationToken.None);

        Assert.Same(stop, await Task.WhenAny(stop, Task.Delay(TimeSpan.FromSeconds(5))));
    }

    private sealed class CountingSink : INotificationSink
    {
        private int _calls;
        public int Calls => Volatile.Read(ref _calls);
        public bool FailNext { get; set; }

        public Task<DeliveryResult> DeliverAsync(IReadOnlyList<NotificationItem> items, bool asDigest, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            if (FailNext)
            {
                FailNext = false;
                throw new InvalidOperationException("sink failed");
            }

            return Task.FromResult(DeliveryResult.Sent());
        }
    }

    private sealed class TestWakeSignal : IWakeSignal
    {
        private Action<string>? _signalled;
        public int Subscribers => _signalled?.GetInvocationList().Length ?? 0;

        public event Action<string>? Signalled
        {
            add => _signalled += value;
            remove => _signalled -= value;
        }

        public void Raise(string reason) => _signalled?.Invoke(reason);
    }
}
