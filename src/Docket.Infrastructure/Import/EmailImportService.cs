using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Core.Storage;
using Docket.Infrastructure.Import.Ole;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Import;

/// <summary>
/// Stages dragged emails, parses them, detects duplicates, and registers them in one unit of file move + database
/// transaction. Logs ids, counts and sizes only; never subjects, bodies, addresses or attachment names.
/// </summary>
public sealed class EmailImportService : IEmailImportService
{
    /// <summary>Largest message accepted. Attachments are held in memory while extracting, so this is a safety limit.</summary>
    public const long MaxMessageBytes = 1024L * 1024 * 1024;

    private readonly DataPaths _paths;
    private readonly IDbContextFactory<DocketDbContext> _dbFactory;
    private readonly TimeProvider _clock;
    private readonly ILogger<EmailImportService> _logger;
    private readonly OutlookDropReader _reader;
    private readonly MsgParser _parser = new();

    public EmailImportService(
        DataPaths paths,
        IDbContextFactory<DocketDbContext> dbFactory,
        TimeProvider clock,
        ILoggerFactory loggerFactory)
    {
        _paths = paths;
        _dbFactory = dbFactory;
        _clock = clock;
        _logger = loggerFactory.CreateLogger<EmailImportService>();
        _reader = new OutlookDropReader(paths, loggerFactory.CreateLogger<OutlookDropReader>());
    }

    public async Task<IReadOnlyList<ImportItemResult>> PrepareAsync(IDataObject dropData, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dropData);

        // Synchronous on purpose: runs on the caller's (UI) thread, before the first await.
        var dropped = _reader.CopyToStaging(dropData, MaxMessageBytes);

        var results = new List<ImportItemResult>(dropped.Count);
        var batch = new List<(ParsedEmail Email, string Hash)>();
        foreach (var item in dropped)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item.Failure is not null || item.MsgPath is null)
            {
                results.Add(ImportItemResult.Failed(item.SourceName, item.Failure!));
                continue;
            }

            results.Add(await PrepareFileAsync(item.Id, item.SourceName, item.MsgPath, batch, cancellationToken).ConfigureAwait(false));
        }

        return results;
    }

    /// <summary>Parses a .msg that is already inside the staging folder of <paramref name="id"/> (also the seam used by tests).</summary>
    internal async Task<ImportItemResult> PrepareFileAsync(
        Guid id, string sourceName, string msgPath, List<(ParsedEmail Email, string Hash)> batch, CancellationToken cancellationToken)
    {
        var stagingDirectory = Path.GetDirectoryName(msgPath)!;
        try
        {
            var (email, hash, size) = await Task.Run(async () =>
            {
                var parsed = _parser.Parse(msgPath, Path.Combine(stagingDirectory, "attachments"), cancellationToken);
                await using var stream = File.OpenRead(msgPath);
                var hashBytes = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
                return (parsed, Convert.ToHexString(hashBytes).ToLowerInvariant(), stream.Length);
            }, cancellationToken).ConfigureAwait(false);

            var duplicate = FindInBatch(batch, email, hash)
                ?? await FindExistingAsync(email, hash, cancellationToken).ConfigureAwait(false);
            if (duplicate is not null)
            {
                DeleteQuietly(stagingDirectory);
                _logger.LogInformation("Import {ImportId}: duplicate ({Reason}).", id, duplicate.Reason);
                return ImportItemResult.IsDuplicate(sourceName, email, duplicate);
            }

            batch.Add((email, hash));
            _logger.LogInformation("Import {ImportId}: staged, {Bytes} bytes, {Attachments} attachment(s).", id, size, email.Attachments.Count);
            return ImportItemResult.Ready(sourceName, new StagedEmail(id, email, hash, stagingDirectory, size));
        }
        catch (OperationCanceledException)
        {
            DeleteQuietly(stagingDirectory);
            throw;
        }
        catch (Exception ex)
        {
            DeleteQuietly(stagingDirectory);
            var failure = ImportErrors.FromException(ex);
            _logger.LogWarning("Import {ImportId}: failed ({Kind}, {ExceptionType}).", id, failure.Kind, ex.GetType().Name);
            return ImportItemResult.Failed(sourceName, failure);
        }
    }

    public async Task<PaymentReminder> CommitAsync(
        StagedEmail staged, ReminderRegistration registration, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(staged);
        ArgumentNullException.ThrowIfNull(registration);
        if (registration.DueDate == default)
            throw new ArgumentException("A due date is required.", nameof(registration));

        var stagedMsg = Path.Combine(staged.StagingDirectory, "original.msg");
        if (!File.Exists(stagedMsg))
            throw new EmailImportException(ImportErrorKind.StorageFailed, "The staged email is no longer available. Please drag it in again.");

        var now = _clock.GetUtcNow().UtcDateTime;
        var relativeDirectory = $"Emails/{now:yyyy}/{now:MM}/{staged.Id:N}";
        var finalDirectory = SafeFileName.CombineUnder(_paths.Root, relativeDirectory);
        var moved = false;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

            var duplicate = await FindExistingAsync(db, staged.Email, staged.ContentHash, cancellationToken).ConfigureAwait(false);
            if (duplicate is not null)
                throw new EmailImportException(ImportErrorKind.Duplicate, DuplicateMessage(duplicate));

            var reminder = BuildReminder(staged, registration, relativeDirectory, now);

            // Same volume as Staging, so this is a rename and cannot leave a half-copied folder behind.
            Directory.CreateDirectory(Path.GetDirectoryName(finalDirectory)!);
            Directory.Move(staged.StagingDirectory, finalDirectory);
            moved = true;

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            db.PaymentReminders.Add(reminder);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            _logger.LogInformation("Import {ImportId}: registered, {Attachments} attachment(s).", staged.Id, reminder.Attachments.Count);
            return reminder;
        }
        catch (Exception ex)
        {
            if (moved)
            {
                RestoreToStaging(finalDirectory, staged.StagingDirectory);
                RemoveIfEmpty(Path.GetDirectoryName(finalDirectory)); // month folder
                RemoveIfEmpty(Path.GetDirectoryName(Path.GetDirectoryName(finalDirectory))); // year folder
            }

            if (ex is OperationCanceledException or EmailImportException)
                throw;

            var failure = ex is DbUpdateException
                ? new ImportFailure(ImportErrorKind.StorageFailed, "The email could not be saved to the database. Nothing was changed; please try again.")
                : ImportErrors.FromException(ex);
            _logger.LogError("Import {ImportId}: commit failed ({Kind}, {ExceptionType}).", staged.Id, failure.Kind, ex.GetType().Name);
            throw new EmailImportException(failure.Kind, failure.Message, ex);
        }
    }

    public Task DiscardAsync(StagedEmail staged, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(staged);
        return Task.Run(() => DeleteQuietly(staged.StagingDirectory), cancellationToken);
    }

    public Task CleanStagingAsync(CancellationToken cancellationToken = default)
        => Task.Run(() =>
        {
            if (!Directory.Exists(_paths.StagingDirectory))
                return;
            var removed = 0;
            foreach (var directory in Directory.EnumerateDirectories(_paths.StagingDirectory))
            {
                DeleteQuietly(directory);
                removed++;
            }

            if (removed > 0)
                _logger.LogInformation("Removed {Count} leftover staging folder(s).", removed);
        }, cancellationToken);

    private static PaymentReminder BuildReminder(StagedEmail staged, ReminderRegistration registration, string relativeDirectory, DateTime now)
    {
        var email = staged.Email;
        return new PaymentReminder
        {
            Id = staged.Id,
            Subject = email.Subject,
            SenderName = email.SenderName,
            SenderEmail = email.SenderEmail,
            Recipients = [.. email.Recipients],
            EmailReceivedDate = email.ReceivedUtc,
            EmailBody = email.Body,
            OriginalEmailPath = $"{relativeDirectory}/original.msg",
            ContentHash = staged.ContentHash,
            MessageId = email.MessageId,
            SupplierName = registration.SupplierName,
            DueDate = registration.DueDate,
            ReminderDate = registration.ReminderDate,
            ReminderPreference = registration.ReminderPreference,
            Status = ReminderStatus.Pending,
            Notes = registration.Notes,
            ImportedDate = now,
            CreatedDate = now,
            ModifiedDate = now,
            Attachments = [.. email.Attachments.Select(a => new Attachment
            {
                Id = Guid.NewGuid(),
                PaymentReminderId = staged.Id,
                FileName = a.FileName,
                StoredFileName = a.StoredFileName,
                FilePath = $"{relativeDirectory}/attachments/{a.StoredFileName}",
                ContentType = a.ContentType,
                FileSize = a.Size,
                IsInline = a.IsInline,
                ContentId = a.ContentId,
                CreatedDate = now,
            })],
        };
    }

    private static DuplicateMatch? FindInBatch(List<(ParsedEmail Email, string Hash)> batch, ParsedEmail email, string hash)
    {
        foreach (var (other, otherHash) in batch)
        {
            var reason = MatchReason(email, hash, other.MessageId, otherHash, other.SenderEmail, other.ReceivedUtc, other.Subject);
            if (reason is not null)
                return new DuplicateMatch(reason.Value, null, other.Subject);
        }

        return null;
    }

    private async Task<DuplicateMatch?> FindExistingAsync(ParsedEmail email, string hash, CancellationToken cancellationToken)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await FindExistingAsync(db, email, hash, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Tier 1: identical bytes. Tier 2: Message-ID. Tier 3: normalised subject + sender + received time.</summary>
    private static async Task<DuplicateMatch?> FindExistingAsync(DocketDbContext db, ParsedEmail email, string hash, CancellationToken cancellationToken)
    {
        var byHash = await db.PaymentReminders.AsNoTracking()
            .Where(r => r.ContentHash == hash)
            .Select(r => new { r.Id, r.Subject })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (byHash is not null)
            return new DuplicateMatch(DuplicateReason.SameContent, byHash.Id, byHash.Subject);

        if (email.MessageId is not null)
        {
            var byMessageId = await db.PaymentReminders.AsNoTracking()
                .Where(r => r.MessageId == email.MessageId)
                .Select(r => new { r.Id, r.Subject })
                .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
            if (byMessageId is not null)
                return new DuplicateMatch(DuplicateReason.SameMessageId, byMessageId.Id, byMessageId.Subject);
        }

        if (email.SenderEmail is not null && email.ReceivedUtc is not null)
        {
            var candidates = await db.PaymentReminders.AsNoTracking()
                .Where(r => r.SenderEmail == email.SenderEmail && r.EmailReceivedDate == email.ReceivedUtc)
                .Select(r => new { r.Id, r.Subject })
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            var wanted = DuplicateKeys.NormalizeSubject(email.Subject);
            var match = candidates.FirstOrDefault(c => DuplicateKeys.NormalizeSubject(c.Subject) == wanted);
            if (match is not null)
                return new DuplicateMatch(DuplicateReason.SameSubjectSenderAndDate, match.Id, match.Subject);
        }

        return null;
    }

    private static DuplicateReason? MatchReason(
        ParsedEmail email, string hash, string? otherMessageId, string otherHash, string? otherSender, DateTime? otherReceived, string otherSubject)
    {
        if (hash == otherHash)
            return DuplicateReason.SameContent;
        if (email.MessageId is not null && email.MessageId == otherMessageId)
            return DuplicateReason.SameMessageId;
        if (email.SenderEmail is not null && email.SenderEmail == otherSender
            && email.ReceivedUtc is not null && email.ReceivedUtc == otherReceived
            && DuplicateKeys.NormalizeSubject(email.Subject) == DuplicateKeys.NormalizeSubject(otherSubject))
            return DuplicateReason.SameSubjectSenderAndDate;
        return null;
    }

    private static string DuplicateMessage(DuplicateMatch match)
        => $"This email is already registered (\"{match.ExistingSubject}\").";

    private static void RestoreToStaging(string finalDirectory, string stagingDirectory)
    {
        try
        {
            if (Directory.Exists(finalDirectory) && !Directory.Exists(stagingDirectory))
                Directory.Move(finalDirectory, stagingDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The files stay in the Emails folder; the person can drag the email in again. Nothing is registered.
        }
    }

    private static void RemoveIfEmpty(string? directory)
    {
        try
        {
            if (directory is not null && Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                Directory.Delete(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An empty folder left behind is harmless.
        }
    }

    private static void DeleteQuietly(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Leftovers are removed by the startup staging cleanup.
        }
    }
}
