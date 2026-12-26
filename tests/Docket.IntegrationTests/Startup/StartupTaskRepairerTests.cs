using Docket.Core.Settings;
using Docket.Core.Startup;
using Docket.Infrastructure.Startup;
using Docket.IntegrationTests.Support;

namespace Docket.IntegrationTests.Startup;

public sealed class StartupTaskRepairerTests : IAsyncLifetime
{
    private readonly TestEnvironment _env = new();
    private readonly CapturingLoggerProvider _logs = new();
    private readonly FakeRegistration _registration = new();

    public async Task InitializeAsync()
    {
        Docket.Infrastructure.Storage.DataDirectoryInitializer.EnsureCreated(_env.Paths);
        await _env.InitializeDatabaseAsync();
    }

    public async Task DisposeAsync() => await _env.DisposeAsync();

    private StartupTaskRepairer Create()
        => new(_registration, _env.Get<ISettingsService>(), new CapturingLogger<StartupTaskRepairer>(_logs));

    [Fact]
    public async Task RunAsync_SettingsOn_PassesTheSavedChoicesToTheCheck()
    {
        var settings = _env.Get<ISettingsService>();
        var saved = await settings.GetAsync();
        saved.StartWithWindows = true;
        saved.StartMinimised = true;
        await settings.SaveAsync(saved);

        await Create().RunAsync();

        Assert.Equal((true, true), _registration.Seen);
        Assert.Contains(_logs.Lines, l => l.Contains("Repaired"));
    }

    [Fact]
    public async Task RunAsync_CheckFails_LogsAWarningAndDoesNotThrow()
    {
        _registration.Throw = new StartupException("Windows would not create the start-up task (Access is denied).");

        await Create().RunAsync();

        Assert.Contains(_logs.Lines, l => l.Contains("Checking the start-up task failed"));
    }

    [Fact]
    public async Task RunAsync_Cancelled_DoesNotThrowOrWarn()
    {
        _registration.Throw = new OperationCanceledException();

        await Create().RunAsync();

        Assert.DoesNotContain(_logs.Lines, l => l.Contains("failed"));
    }

    private sealed class FakeRegistration : IStartupRegistration
    {
        public (bool Enabled, bool Minimised)? Seen { get; private set; }
        public Exception? Throw { get; set; }

        public Task EnableAsync(bool startMinimised, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task DisableAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<StartupRepairOutcome> EnsureCurrentAsync(bool enabledInSettings, bool startMinimised, CancellationToken cancellationToken = default)
        {
            if (Throw is not null)
                throw Throw;
            Seen = (enabledInSettings, startMinimised);
            return Task.FromResult(StartupRepairOutcome.Repaired);
        }
    }
}
