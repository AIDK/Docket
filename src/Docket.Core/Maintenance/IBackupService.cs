namespace Docket.Core.Maintenance;

/// <summary>Backs up the database and the stored emails, and prepares a restore that is applied the next time Docket starts.</summary>
public interface IBackupService
{
    /// <summary>Writes a consistent copy of the database and a copy of the stored emails to a new folder under Backups. Older backups beyond the retention count are removed.</summary>
    Task<BackupInfo> CreateBackupAsync(CancellationToken cancellationToken = default);

    /// <summary>Backups made by <see cref="CreateBackupAsync"/>, newest first. Incomplete ones are not listed.</summary>
    Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks a backup to be restored at the next start. Nothing is replaced yet, because the database is open now.
    /// Returns false when the backup does not exist or is incomplete.
    /// </summary>
    bool StageRestore(string backupName);
}
