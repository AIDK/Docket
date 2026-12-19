namespace Docket.Core.Maintenance;

/// <summary>Backs up the database and the stored emails, and prepares a restore that is applied the next time Docket starts.</summary>
public interface IBackupService
{
    /// <summary>Writes a consistent copy of the database and a copy of the stored emails to a new folder under Backups. Older backups beyond the retention count are removed.</summary>
    Task<BackupInfo> CreateBackupAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The same complete backup as <see cref="CreateBackupAsync"/>, marked as made by the schedule. Automatic and manual backups are
    /// pruned separately, so a scheduled one never pushes out a backup the person made by hand.
    /// </summary>
    Task<BackupInfo> CreateAutomaticBackupAsync(CancellationToken cancellationToken = default);

    /// <summary>Creation times (UTC) of the complete automatic backups. Reads folder names only, so it is cheap enough for the scheduler to call often.</summary>
    Task<IReadOnlyList<DateTime>> ListAutomaticBackupTimesAsync(CancellationToken cancellationToken = default);

    /// <summary>Backups made by <see cref="CreateBackupAsync"/>, newest first. Incomplete ones are not listed.</summary>
    Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks a backup to be restored at the next start. Nothing is replaced yet, because the database is open now.
    /// Returns false when the backup does not exist or is incomplete.
    /// </summary>
    bool StageRestore(string backupName);
}
