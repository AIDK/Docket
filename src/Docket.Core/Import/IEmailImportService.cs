using Docket.Core.Entities;

namespace Docket.Core.Import;

/// <summary>
/// Two-step import. <see cref="PrepareAsync"/> copies, parses and checks the dragged emails without touching the database.
/// <see cref="CommitAsync"/> (called by the registration screen once a due date is known) moves the files into the
/// data folder and writes the database in one unit.
/// </summary>
public interface IEmailImportService
{
    /// <summary>
    /// Reads the dragged Outlook items. Must be called on the thread that received the drop (the UI thread): the
    /// OLE data object belongs to Outlook and the bytes are copied before the first await. Parsing, hashing and
    /// duplicate checks then run off the UI thread.
    /// </summary>
    Task<IReadOnlyList<ImportItemResult>> PrepareAsync(DroppedData dropData, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads .msg files chosen on disk with the Import Email button. The files are copied, never changed or moved. Same results
    /// and same staging as <see cref="PrepareAsync"/>; anything that is not a .msg is reported per file.
    /// </summary>
    Task<IReadOnlyList<ImportItemResult>> PrepareFilesAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken = default);

    /// <summary>Moves a staged email into permanent storage and registers it. Throws <see cref="EmailImportException"/>.</summary>
    Task<PaymentReminder> CommitAsync(StagedEmail staged, ReminderRegistration registration, CancellationToken cancellationToken = default);

    /// <summary>Deletes a staged email that will not be registered.</summary>
    Task DiscardAsync(StagedEmail staged, CancellationToken cancellationToken = default);

    /// <summary>Deletes everything left in the staging folder. Call once at startup, when nothing can be in flight.</summary>
    Task CleanStagingAsync(CancellationToken cancellationToken = default);
}
