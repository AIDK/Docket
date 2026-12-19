using System.Globalization;
using Docket.Core.Maintenance;
using Docket.Core.Settings;
using Docket.Core.Storage;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Maintenance;

public sealed class BackupService : IBackupService
{
    private readonly IDbContextFactory<DocketDbContext> _dbFactory;
    private readonly DataPaths _paths;
    private readonly TimeProvider _clock;
    private readonly ISettingsService _settings;
    private readonly ILogger<BackupService> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public BackupService(IDbContextFactory<DocketDbContext> dbFactory, DataPaths paths, TimeProvider clock, ISettingsService settings, ILogger<BackupService> logger)
    {
        _dbFactory = dbFactory;
        _paths = paths;
        _clock = clock;
        _settings = settings;
        _logger = logger;
    }

    public Task<BackupInfo> CreateBackupAsync(CancellationToken cancellationToken = default)
        => CreateAsync(automatic: false, cancellationToken);

    public Task<BackupInfo> CreateAutomaticBackupAsync(CancellationToken cancellationToken = default)
        => CreateAsync(automatic: true, cancellationToken);

    // Every backup is complete: the whole database and the whole Emails folder, whoever asked for it.
    private async Task<BackupInfo> CreateAsync(bool automatic, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(_paths.BackupsDirectory);
            SweepLeftovers();
            var now = _clock.GetUtcNow().UtcDateTime;
            var name = BackupLayout.NameFor(automatic, now);
            var final = Path.Combine(_paths.BackupsDirectory, name);
            if (Directory.Exists(final))
                throw new IOException($"A backup named {name} already exists. Wait a second and try again.");

            EnsureRoom();

            // Built under a temporary name and renamed at the end, so a half-written backup never looks complete.
            var temp = Path.Combine(_paths.BackupsDirectory, BackupLayout.TemporaryPrefix + name);
            try
            {
                if (Directory.Exists(temp))
                    Directory.Delete(temp, recursive: true);
                Directory.CreateDirectory(temp);

                // VACUUM INTO is SQLite's consistent online copy; copying a WAL database file by hand is not safe.
                var dbTarget = Path.Combine(temp, BackupLayout.DatabaseFileName);
                await using (var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false))
                    await db.Database.ExecuteSqlAsync($"VACUUM INTO {dbTarget}", cancellationToken).ConfigureAwait(false);

                await Task.Run(() =>
                {
                    if (Directory.Exists(_paths.EmailsDirectory))
                        BackupLayout.CopyDirectory(_paths.EmailsDirectory, Path.Combine(temp, BackupLayout.EmailsFolderName), cancellationToken, skipVanished: true);
                    else
                        Directory.CreateDirectory(Path.Combine(temp, BackupLayout.EmailsFolderName));
                }, cancellationToken).ConfigureAwait(false);

                Directory.Move(temp, final);
            }
            catch
            {
                TryDelete(temp);
                throw;
            }

            var info = new BackupInfo(name, now, BackupLayout.FolderSize(final), automatic);
            _logger.LogInformation("Backup created: {Name}, {Size} bytes, automatic {Automatic}.", name, info.SizeBytes, automatic);
            await PruneAsync(cancellationToken).ConfigureAwait(false);
            return info;
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(CancellationToken cancellationToken = default)
        => Task.Run(() => ListBackups(withSizes: true), cancellationToken);

    public Task<IReadOnlyList<DateTime>> ListAutomaticBackupTimesAsync(CancellationToken cancellationToken = default)
        => Task.Run<IReadOnlyList<DateTime>>(() => ListBackups(withSizes: false).Where(b => b.IsAutomatic).Select(b => b.CreatedUtc).ToList(), cancellationToken);

    // Walks every backup folder for its size, so it runs on a pool thread.
    private IReadOnlyList<BackupInfo> ListBackups(bool withSizes)
    {
        if (!Directory.Exists(_paths.BackupsDirectory))
            return [];

        var result = new List<BackupInfo>();
        foreach (var directory in Directory.EnumerateDirectories(_paths.BackupsDirectory))
        {
            var name = Path.GetFileName(directory);
            if (!BackupLayout.TryParseName(name, out var created, out var automatic) || !IsComplete(directory))
                continue;
            try
            {
                result.Add(new BackupInfo(name, created, withSizes ? BackupLayout.FolderSize(directory) : 0, automatic));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Could not read the size of backup {Name}; skipping it.", name);
            }
        }

        return result.OrderByDescending(b => b.CreatedUtc).ToList();
    }

    public bool StageRestore(string backupName)
    {
        if (!BackupLayout.TryParseName(backupName, out _))
            return false;
        var folder = Path.Combine(_paths.BackupsDirectory, backupName);
        if (!IsComplete(folder))
            return false;

        try
        {
            File.WriteAllText(BackupLayout.PendingRestoreFile(_paths), backupName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Staging the restore of {Name} failed.", backupName);
            return false;
        }

        _logger.LogWarning("Restore of backup {Name} staged; it is applied at the next start.", backupName);
        return true;
    }

    private static bool IsComplete(string folder) =>
        File.Exists(Path.Combine(folder, BackupLayout.DatabaseFileName))
        && Directory.Exists(Path.Combine(folder, BackupLayout.EmailsFolderName));

    // Unfinished backups from a crash are removed. before-restore-* folders are never removed automatically: they can hold the only
    // copy of the data from before a restore.
    private void SweepLeftovers()
    {
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(_paths.BackupsDirectory, BackupLayout.TemporaryPrefix + "*"))
                Directory.Delete(dir, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Cleaning up unfinished backups failed.");
        }
    }

    // Automatic and manual backups are counted separately: a scheduled one never pushes out one the person made by hand.
    private async Task PruneAsync(CancellationToken cancellationToken)
    {
        var keep = BackupLayout.DefaultKeepCount;
        try
        {
            keep = (await _settings.GetAsync(cancellationToken).ConfigureAwait(false)).BackupRetentionCount;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Reading the number of backups to keep failed; using {Keep}.", keep);
        }

        keep = Math.Clamp(keep, SettingsValidator.MinBackupRetention, SettingsValidator.MaxBackupRetention);

        try
        {
            // Only folders that ListBackups recognises (complete, exactly named) are ever removed; before-restore folders never are.
            foreach (var group in ListBackups(withSizes: false).GroupBy(b => b.IsAutomatic))
            {
                foreach (var old in group.OrderByDescending(b => b.CreatedUtc).Skip(keep))
                {
                    Directory.Delete(Path.Combine(_paths.BackupsDirectory, old.Name), recursive: true);
                    _logger.LogInformation("Old backup removed: {Name}.", old.Name);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Removing old backups failed; the new backup is kept.");
        }
    }

    // A full disk would leave a half-written copy and fail again and again, so the free space is checked first.
    private void EnsureRoom()
    {
        long data = 0;
        long available;
        try
        {
            if (File.Exists(_paths.DatabaseFile))
                data += new FileInfo(_paths.DatabaseFile).Length;
            if (Directory.Exists(_paths.EmailsDirectory))
                data += BackupLayout.FolderSize(_paths.EmailsDirectory);

            available = new DriveInfo(Path.GetFullPath(_paths.BackupsDirectory)).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            // Also a mail file that vanished while its size was being added up (an import or delete at the same moment).
            _logger.LogWarning(ex, "Could not work out the free disk space; backing up anyway.");
            return;
        }

        if (!BackupLayout.HasRoomFor(available, data))
            throw new IOException($"Not enough free disk space for a backup ({available} bytes free, about {data} bytes of data).");
    }

    private void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not remove the unfinished backup folder {Path}.", directory);
        }
    }
}
