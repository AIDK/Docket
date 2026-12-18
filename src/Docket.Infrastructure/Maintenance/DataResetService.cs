using Docket.Core.Maintenance;
using Docket.Core.Reminders;
using Docket.Core.Storage;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Maintenance;

/// <summary>Empties the reminder tables and the email folders under the data directory. Everything else stays.</summary>
public sealed class DataResetService : IDataResetService
{
    private readonly IDbContextFactory<DocketDbContext> _dbFactory;
    private readonly DataPaths _paths;
    private readonly ReminderChangeNotifier _changes;
    private readonly ILogger<DataResetService> _logger;

    public DataResetService(IDbContextFactory<DocketDbContext> dbFactory, DataPaths paths, ReminderChangeNotifier changes, ILogger<DataResetService> logger)
    {
        _dbFactory = dbFactory;
        _paths = paths;
        _changes = changes;
        _logger = logger;
    }

    public async Task<DataResetResult> ResetAsync(CancellationToken cancellationToken = default)
    {
        int deleted;
        await using (var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false))
        {
            // Attachments and notification history cascade from the reminder.
            deleted = await db.PaymentReminders.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        }

        var failed = await Task.Run(() =>
            ClearContents(_paths.EmailsDirectory) + ClearContents(_paths.StagingDirectory) + ClearContents(_paths.OrphanedDirectory),
            cancellationToken).ConfigureAwait(false);

        _changes.NotifyChanged();
        _logger.LogWarning("Data reset: {Deleted} reminders deleted, {Failed} stored folders could not be removed.", deleted, failed);
        return new DataResetResult(deleted, failed);
    }

    // Removes what is inside the folder, keeps the folder itself. Returns how many entries could not be removed.
    private int ClearContents(string directory)
    {
        if (!Directory.Exists(directory))
            return 0;

        var failed = 0;
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
        {
            try
            {
                if (Directory.Exists(entry))
                    Directory.Delete(entry, recursive: true);
                else
                    File.Delete(entry);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed++;
                _logger.LogWarning(ex, "Data reset could not remove {Path}.", entry);
            }
        }

        return failed;
    }
}
