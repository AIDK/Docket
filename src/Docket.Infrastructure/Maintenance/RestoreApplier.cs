using Docket.Core.Storage;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Maintenance;

/// <summary>
/// Applies a restore staged by <see cref="BackupService.StageRestore"/>. Runs at startup, before the database is opened.
/// The current database and emails are moved (not deleted) to Backups\before-restore-… first, and moved back if the restore fails.
/// </summary>
public sealed class RestoreApplier
{
    private readonly DataPaths _paths;
    private readonly TimeProvider _clock;
    private readonly ILogger<RestoreApplier> _logger;

    public RestoreApplier(DataPaths paths, TimeProvider clock, ILogger<RestoreApplier> logger)
    {
        _paths = paths;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>
    /// Returns null when nothing was staged, otherwise a sentence for the person: what happened. Never throws (except for
    /// cancellation): a restore that cannot be applied must not stop Docket from starting.
    /// </summary>
    public string? ApplyIfStaged(CancellationToken cancellationToken = default)
    {
        var marker = BackupLayout.PendingRestoreFile(_paths);
        var inProgress = BackupLayout.RestoreInProgressFile(_paths);
        try
        {
            if (File.Exists(inProgress))
            {
                var where = File.ReadAllText(inProgress).Trim();
                if (where == DoneText)
                {
                    TryDeleteFile(inProgress); // a finished restore whose marker could not be deleted at the time
                }
                else
                {
                    // A previous start was killed between moving the data aside and finishing the copy: put the previous data back.
                    var undone = UndoInterruptedRestore(where);
                    TryDeleteFile(inProgress);
                    return undone
                        ? "A restore was interrupted earlier. Docket put your previous data back, so nothing was lost. The backup was not restored."
                        : $"A restore was interrupted earlier and Docket could not put your previous data back automatically. It is in Backups\\{where}. Close Docket and copy reminders.db back to Database\\ and the Emails folder back to the data folder.";
                }
            }

            if (!File.Exists(marker))
                return null;

            var name = File.ReadAllText(marker).Trim();
            // Whatever happens next, the marker must not be applied twice (and an unreadable one must not block every start).
            TryDeleteFile(marker);
            return Apply(name, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Applying a staged restore failed unexpectedly.");
            TryDeleteFile(marker);
            return "A restore was requested but could not be applied. Details are in the log. Docket started with the data it had.";
        }
    }

    private string Apply(string name, CancellationToken cancellationToken)
    {
        var source = Path.Combine(_paths.BackupsDirectory, name);
        if (!BackupLayout.TryParseName(name, out _)
            || !File.Exists(Path.Combine(source, BackupLayout.DatabaseFileName))
            || !Directory.Exists(Path.Combine(source, BackupLayout.EmailsFolderName)))
        {
            _logger.LogError("Staged restore {Name} is not a complete backup; nothing was changed.", name);
            return $"The backup {name} was not found or is incomplete, so nothing was restored.";
        }

        if (!IsHealthyDatabase(Path.Combine(source, BackupLayout.DatabaseFileName)))
            return $"The database in the backup {name} is damaged, so nothing was restored.";

        var stamp = _clock.GetUtcNow().UtcDateTime.ToString(BackupLayout.TimeFormat, System.Globalization.CultureInfo.InvariantCulture);
        var safety = Path.Combine(_paths.BackupsDirectory, BackupLayout.BeforeRestorePrefix + stamp);
        for (var n = 2; Directory.Exists(safety); n++) // never reuse a folder: it may hold data from an earlier restore
            safety = Path.Combine(_paths.BackupsDirectory, $"{BackupLayout.BeforeRestorePrefix}{stamp}-{n}");
        var moved = new List<(string From, string To)>();
        var currentDataMovedAside = false;
        try
        {
            Directory.CreateDirectory(safety);
            File.WriteAllText(BackupLayout.RestoreInProgressFile(_paths), Path.GetFileName(safety));
            foreach (var file in DatabaseFiles())
                if (File.Exists(file))
                    Move(file, Path.Combine(safety, Path.GetFileName(file)), isDirectory: false, moved);
            if (Directory.Exists(_paths.EmailsDirectory))
                Move(_paths.EmailsDirectory, Path.Combine(safety, BackupLayout.EmailsFolderName), isDirectory: true, moved);

            currentDataMovedAside = true; // from here on, anything at the live paths was written by this restore
            Directory.CreateDirectory(_paths.DatabaseDirectory);
            File.Copy(Path.Combine(source, BackupLayout.DatabaseFileName), _paths.DatabaseFile);
            BackupLayout.CopyDirectory(Path.Combine(source, BackupLayout.EmailsFolderName), _paths.EmailsDirectory, CancellationToken.None);

            MarkRestoreDone();
            _logger.LogWarning("Restored backup {Name}. The previous data is in {Safety}.", name, Path.GetFileName(safety));
            return $"Restored the backup {name}. The data from before is kept in Backups\\{Path.GetFileName(safety)}.";
        }
        catch (Exception ex)
        {
            // Includes cancellation: once data has been moved aside it must be put back whatever stopped the restore.
            _logger.LogError(ex, "Restoring backup {Name} failed; putting the previous data back.", name);
            var allBack = Rollback(moved, currentDataMovedAside);
            if (allBack)
                TryDeleteFile(BackupLayout.RestoreInProgressFile(_paths)); // otherwise it stays, and the next start says where the data is
            return allBack
                ? $"The backup {name} could not be restored, so your data was left as it was. Details are in the log."
                : $"The backup {name} could not be restored, and putting your previous data back also failed. Your previous data is safe in Backups\\{Path.GetFileName(safety)}; see the log.";
        }
    }

    // A quick structural check of the backup's database before anything is replaced.
    private bool IsHealthyDatabase(string file)
    {
        try
        {
            var cs = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = file, Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection(cs);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA quick_check;";
            var result = command.ExecuteScalar() as string;
            if (result == "ok")
                return true;
            _logger.LogError("Backup database {File} failed the integrity check: {Result}", file, result);
            return false;
        }
        catch (Exception ex) when (ex is Microsoft.Data.Sqlite.SqliteException or IOException)
        {
            _logger.LogError(ex, "Backup database {File} could not be opened.", file);
            return false;
        }
    }

    private const string DoneText = "done";

    // Overwrites the marker with "done" first: if deleting it then fails, the next start does not mistake a good restore for an interrupted one.
    private void MarkRestoreDone()
    {
        var file = BackupLayout.RestoreInProgressFile(_paths);
        try
        {
            File.WriteAllText(file, DoneText);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not mark the restore as finished.");
        }

        TryDeleteFile(file);
    }

    private bool UndoInterruptedRestore(string safetyName)
    {
        try
        {
            var safety = Path.Combine(_paths.BackupsDirectory, safetyName);
            if (!BackupLayout.TryParseSafetyName(safetyName) || !Directory.Exists(safety))
                return false;

            foreach (var file in DatabaseFiles())
                TryDeleteFile(file);
            TryDeleteDirectory(_paths.EmailsDirectory);
            var moved = new List<(string, string)>();
            foreach (var file in DatabaseFiles())
            {
                var kept = Path.Combine(safety, Path.GetFileName(file));
                if (File.Exists(kept))
                    Move(kept, file, isDirectory: false, moved);
            }

            var emails = Path.Combine(safety, BackupLayout.EmailsFolderName);
            if (Directory.Exists(emails))
                Move(emails, _paths.EmailsDirectory, isDirectory: true, moved);
            _logger.LogWarning("Interrupted restore undone: previous data moved back from {Safety}.", safetyName);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Undoing an interrupted restore failed.");
            return false;
        }
    }

    private IEnumerable<string> DatabaseFiles() =>
        [_paths.DatabaseFile, _paths.DatabaseFile + "-wal", _paths.DatabaseFile + "-shm"];

    private static void Move(string from, string to, bool isDirectory, List<(string, string)> moved)
    {
        if (isDirectory)
            Directory.Move(from, to);
        else
            File.Move(from, to);
        moved.Add((from, to));
    }

    /// <summary>Returns true when everything that was moved aside is back in place.</summary>
    private bool Rollback(List<(string From, string To)> moved, bool removeHalfWritten)
    {
        var allBack = true;
        // Remove what the failed restore half-wrote (only if the real data was moved away first, else it IS the real data),
        // then move the originals back in reverse order.
        if (removeHalfWritten)
        {
            TryDeleteFile(_paths.DatabaseFile);
            TryDeleteDirectory(_paths.EmailsDirectory);
        }

        for (var i = moved.Count - 1; i >= 0; i--)
        {
            var (from, to) = moved[i];
            try
            {
                if (Directory.Exists(to))
                    Directory.Move(to, from);
                else if (File.Exists(to))
                    File.Move(to, from);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                allBack = false;
                _logger.LogError(ex, "Could not move {To} back to {From}. The data is still in the before-restore folder.", to, from);
            }
        }

        return allBack;
    }

    private void TryDeleteFile(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _logger.LogWarning(ex, "Could not delete {Path}.", path); }
    }

    private void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _logger.LogWarning(ex, "Could not delete {Path}.", path); }
    }
}
