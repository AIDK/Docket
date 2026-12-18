namespace Docket.Core.Maintenance;

/// <summary>Testing aid: removes everything Docket has registered so emails can be added again from scratch.</summary>
public interface IDataResetService
{
    /// <summary>
    /// Deletes every reminder (with its attachment records and notification history) and the stored email folders,
    /// including Staging and Orphaned. Settings, logs and backups are kept. Originals in Outlook are never touched.
    /// </summary>
    Task<DataResetResult> ResetAsync(CancellationToken cancellationToken = default);
}
