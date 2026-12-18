using System.Globalization;
using Docket.Core.Maintenance;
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
    private readonly ILogger<BackupService> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public BackupService(IDbContextFactory<DocketDbContext> dbFactory, DataPaths paths, TimeProvider clock, ILogger<BackupService> logger)
    {
        _dbFactory = dbFactory;
        _paths = paths;
        _clock = clock;
        _logger = logger;
    }

    public async Task<BackupInfo> CreateBackupAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(_paths.BackupsDirectory);
            SweepLeftovers();
            var now = _clock.GetUtcNow().UtcDateTime;
            var name = BackupLayout.Prefix + now.ToString(BackupLayout.TimeFormat, CultureInfo.InvariantCulture);
            var final = Path.Combine(_paths.BackupsDirectory, name);
            if (Directory.Exists(final))
                throw new IOException($"A backup named {name} already exists. Wait a second and try again.");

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

            var info = new BackupInfo(name, now, BackupLayout.FolderSize(final));
            _logger.LogInformation("Backup created: {Name}, {Size} bytes.", name, info.SizeBytes);
            Prune();
            return info;
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(CancellationToken cancellationToken = default)
        => Task.Run(ListBackups, cancellationToken);

    // Walks every backup folder for its size, so it runs on a pool thread.
    private IReadOnlyList<BackupInfo> ListBackups()
    {
        if (!Directory.Exists(_paths.BackupsDirectory))
            return [];

        var result = new List<BackupInfo>();
        foreach (var directory in Directory.EnumerateDirectories(_paths.BackupsDirectory))
        {
            var name = Path.GetFileName(directory);
            if (!BackupLayout.TryParseName(name, out var created) || !IsComplete(directory))
                continue;
            try
            {
                result.Add(new BackupInfo(name, created, BackupLayout.FolderSize(directory)));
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

    private void Prune()
    {
        try
        {
            foreach (var old in ListBackups().Skip(BackupLayout.KeepCount))
            {
                Directory.Delete(Path.Combine(_paths.BackupsDirectory, old.Name), recursive: true);
                _logger.LogInformation("Old backup removed: {Name}.", old.Name);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Removing old backups failed; the new backup is kept.");
        }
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
