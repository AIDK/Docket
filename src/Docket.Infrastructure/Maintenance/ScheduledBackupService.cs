using Docket.Core.Maintenance;
using Docket.Core.Notifications;
using Docket.Core.Settings;
using Docket.Core.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Maintenance;

/// <summary>
/// Hosted loop that makes the weekly automatic backup. It waits a few minutes after start so start-up is not slowed, then checks every
/// 30 minutes and after a wake signal (resume from sleep, clock change) whether a backup is due (<see cref="BackupSchedule"/>).
/// A failure is logged and retried later with a growing delay; it never stops the loop or Docket.
/// </summary>
public sealed class ScheduledBackupService : BackgroundService
{
    internal static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(2);

    private readonly IBackupService _backups;
    private readonly ISettingsService _settings;
    private readonly IWakeSignal _wake;
    private readonly AutomaticBackupStatus _status;
    private readonly DataPaths _paths;
    private readonly TimeProvider _clock;
    private readonly ILogger<ScheduledBackupService> _logger;
    private readonly SemaphoreSlim _signal = new(0, 1); // never disposed: a wake event may still arrive while the host shuts down

    public ScheduledBackupService(
        IBackupService backups, ISettingsService settings, IWakeSignal wake, AutomaticBackupStatus status,
        DataPaths paths, TimeProvider clock, ILogger<ScheduledBackupService> logger)
    {
        _backups = backups;
        _settings = settings;
        _wake = wake;
        _status = status;
        _paths = paths;
        _clock = clock;
        _logger = logger;
    }

    // On the thread pool, like the notification loop: StartAsync is awaited on the UI thread at start-up.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.Run(() => RunAsync(stoppingToken), CancellationToken.None);

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        _wake.Signalled += OnSignalled;
        try
        {
            _logger.LogInformation("Automatic backup service started.");
            try
            {
                await Task.Delay(StartDelay, _clock, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                var wait = await CheckOnceAsync(stoppingToken).ConfigureAwait(false);
                try
                {
                    await _signal.WaitAsync(wait, stoppingToken).ConfigureAwait(false);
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
            _logger.LogInformation("Automatic backup service stopped.");
        }
    }

    /// <summary>One check. Returns how long to wait before the next one.</summary>
    internal async Task<TimeSpan> CheckOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            var settings = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
            if (!settings.AutoBackupEnabled)
            {
                _status.RecordSuccess(); // switched off: an old failure is no longer news
                return BackupSchedule.CheckInterval;
            }

            // A restore is waiting for the next start: the data about to be replaced is not worth another copy.
            if (File.Exists(BackupLayout.PendingRestoreFile(_paths)))
                return BackupSchedule.CheckInterval;

            var existing = await _backups.ListAutomaticBackupTimesAsync(cancellationToken).ConfigureAwait(false);
            var utcNow = _clock.GetUtcNow().UtcDateTime;
            if (!BackupSchedule.IsDue(true, settings.AutoBackupDay, utcNow, existing, _clock.LocalTimeZone))
            {
                _status.RecordSuccess(); // nothing due means a backup exists for this week
                return BackupSchedule.CheckInterval;
            }

            _logger.LogInformation("Automatic backup is due ({Day}); starting.", settings.AutoBackupDay);
            await _backups.CreateAutomaticBackupAsync(cancellationToken).ConfigureAwait(false);
            _status.RecordSuccess();
            return BackupSchedule.CheckInterval;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return BackupSchedule.CheckInterval;
        }
        catch (Exception ex)
        {
            var failures = _status.RecordFailure();
            var delay = BackupSchedule.RetryDelay(failures);
            _logger.LogError(ex, "Automatic backup failed ({Failures} in a row); trying again in {Delay}.", failures, delay);
            return delay;
        }
    }

    private void OnSignalled(string reason)
    {
        _logger.LogInformation("Wake signal received: {Reason}. Checking whether a backup is due.", reason);
        try
        {
            _signal.Release();
        }
        catch (SemaphoreFullException)
        {
            // A check is already queued.
        }
    }

}
