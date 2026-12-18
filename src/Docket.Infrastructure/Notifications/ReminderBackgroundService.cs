using Docket.Core.Notifications;
using Docket.Core.Settings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Notifications;

/// <summary>
/// Hosted loop that runs <see cref="NotificationEngine"/> at startup, every <c>CheckIntervalSeconds</c> and immediately after a
/// wake signal (resume from sleep, clock or time-zone change). An error in one pass is logged and never ends the loop.
/// </summary>
public sealed class ReminderBackgroundService : BackgroundService
{
    private const int FallbackIntervalSeconds = 60;

    private readonly NotificationEngine _engine;
    private readonly ISettingsService _settings;
    private readonly IWakeSignal _wake;
    private readonly ILogger<ReminderBackgroundService> _logger;
    private readonly SemaphoreSlim _signal = new(0, 1); // never disposed: a wake event may still arrive while the host shuts down
    private string? _pendingReason;

    public ReminderBackgroundService(
        NotificationEngine engine, ISettingsService settings, IWakeSignal wake, ILogger<ReminderBackgroundService> logger)
    {
        _engine = engine;
        _settings = settings;
        _wake = wake;
        _logger = logger;
    }

    // Started on the thread pool: StartAsync is awaited on the UI thread at startup, and the loop must never run there.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.Run(() => RunAsync(stoppingToken), CancellationToken.None);

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        _wake.Signalled += OnSignalled;
        try
        {
            _logger.LogInformation("Reminder background service started.");

            try
            {
                await _engine.RecoverInterruptedAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Recovering interrupted notifications failed; continuing.");
            }

            var reason = "startup";
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunPassAsync(reason, stoppingToken).ConfigureAwait(false);

                try
                {
                    var interval = await IntervalAsync(stoppingToken).ConfigureAwait(false);
                    reason = await _signal.WaitAsync(interval, stoppingToken).ConfigureAwait(false)
                        ? Interlocked.Exchange(ref _pendingReason, null) ?? "signal"
                        : "timer";
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
        finally
        {
            _wake.Signalled -= OnSignalled;
            _logger.LogInformation("Reminder background service stopped.");
        }
    }

    private async Task RunPassAsync(string reason, CancellationToken cancellationToken)
    {
        try
        {
            await _engine.EvaluateAsync(reason, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // shutting down
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Notification check ({Reason}) failed; trying again at the next check.", reason);
        }
    }

    private async Task<TimeSpan> IntervalAsync(CancellationToken cancellationToken)
    {
        try
        {
            var settings = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
            // The settings page enforces this range, but a hand-edited database must not stop the loop or make it spin.
            return TimeSpan.FromSeconds(Math.Clamp(
                settings.CheckIntervalSeconds, SettingsValidator.MinCheckIntervalSeconds, SettingsValidator.MaxCheckIntervalSeconds));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Reading the check interval failed; using {Seconds} seconds.", FallbackIntervalSeconds);
            return TimeSpan.FromSeconds(FallbackIntervalSeconds);
        }
    }

    private void OnSignalled(string reason)
    {
        _logger.LogInformation("Wake signal received: {Reason}. Checking now.", reason);
        Interlocked.Exchange(ref _pendingReason, reason);
        try
        {
            _signal.Release();
        }
        catch (SemaphoreFullException)
        {
            // A check is already queued; it will see the latest state.
        }
    }
}
