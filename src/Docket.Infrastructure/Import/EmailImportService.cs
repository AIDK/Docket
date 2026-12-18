using System.Runtime.InteropServices.ComTypes;
using System.Data.Common;
using System.Security.Cryptography;
using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Core.Reminders;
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
    /// <summary>Largest message accepted. The copy out of Outlook runs on the UI thread and attachments are held in memory while extracting, so the limit is deliberately modest. It is checked after the copy: it bounds what is kept, not how long the copy takes.</summary>
    public const long MaxMessageBytes = 256L * 1024 * 1024;

    private readonly DataPaths _paths;
    private readonly IDbContextFactory<DocketDbContext> _dbFactory;
    private readonly TimeProvider _clock;
    private readonly ReminderChangeNotifier _changes;
    private readonly ILogger<EmailImportService> _logger;
    private readonly OutlookDropReader _reader;
    private readonly MsgParser _parser = new();

    public EmailImportService(
        DataPaths paths,
        IDbContextFactory<DocketDbContext> dbFactory,
        TimeProvider clock,
        ReminderChangeNotifier changes,
        ILoggerFactory loggerFactory)
    {
        _changes = changes;
        _paths = paths;
        _dbFactory = dbFactory;
        _clock = clock;
        _logger = loggerFactory.CreateLogger<EmailImportService>();
        _reader = new OutlookDropReader(paths, loggerFactory.CreateLogger<OutlookDropReader>());
    }

    public async Task<IReadOnlyList<ImportItemResult>> PrepareAsync(DroppedData dropData, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dropData);

        if (dropData.NativeDataObject is not IDataObject com)
        {
            return [ImportItemResult.Failed("(dropped item)", new ImportFailure(ImportErrorKind.NotAnOutlookEmail,
                "This is not an email from Classic Outlook. Drag the message from the message list in Classic Outlook for Microsoft 365."))];
        }

        // Synchronous on purpose: runs on the caller's (UI) thread, before the first await.
        var dropped = _reader.CopyToStaging(com, MaxMessageBytes);

        var results = new List<ImportItemResult>(dropped.Count);
        var batch = new List<(ParsedEmail Email, string Hash)>();
        try
        {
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
        }
        catch
        {
            // Nothing is returned to the caller, so nothing else would ever delete these folders.
            foreach (var item in dropped.Where(d => d.MsgPath is not null))
                DeleteQuietly(Path.GetDirectoryName(item.MsgPath!)!);
            throw;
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
                _logger.LogInformation("Import {ImportId}: duplicate ({Reason}) of {ExistingReminderId}. Subject {Subject}, sender {Sender}, Message-ID {MessageId}.", id, duplicate.Reason, duplicate.ExistingReminderId, L(email.Subject), L(email.SenderEmail), L(email.MessageId));
                return ImportItemResult.IsDuplicate(sourceName, email, duplicate);
            }

            batch.Add((email, hash));
            _logger.LogInformation("Import {ImportId}: staged, {Bytes} bytes, {Attachments} attachment(s), {Recipients} recipient(s). Subject {Subject}, sender {Sender}, received {Received:u}, Message-ID {MessageId}.", id, size, email.Attachments.Count, email.Recipients.Count, L(email.Subject), L(email.SenderEmail), email.ReceivedUtc, L(email.MessageId));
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
            _logger.LogWarning(ex, "Import {ImportId}: failed ({Kind}). Source {SourceName}.", id, failure.Kind, L(sourceName));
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
        var committed = false;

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
            committed = true;
            _changes.NotifyChanged();

            _logger.LogInformation("Import {ImportId}: registered as reminder {ReminderId}, {Attachments} attachment(s). Subject {Subject}, sender {Sender}, Message-ID {MessageId}.", staged.Id, reminder.Id, reminder.Attachments.Count, L(reminder.Subject), L(reminder.SenderEmail), L(reminder.MessageId));
            return reminder;
        }
        catch (Exception ex)
        {
            // Once the database row is committed the files belong to it and must stay.
            if (moved && !committed)
            {
                RestoreToStaging(finalDirectory, staged.StagingDirectory);
                RemoveIfEmpty(Path.GetDirectoryName(finalDirectory)); // month folder
                RemoveIfEmpty(Path.GetDirectoryName(Path.GetDirectoryName(finalDirectory))); // year folder
            }

            if (ex is OperationCanceledException or EmailImportException)
                throw;

            ImportFailure failure;
            if (ex is DbUpdateException)
            {
                // Another import may have registered the same email between our check and our insert.
                var raced = await TryFindDuplicateAsync(staged).ConfigureAwait(false);
                failure = raced is not null
                    ? new ImportFailure(ImportErrorKind.Duplicate, DuplicateMessage(raced))
                    : new ImportFailure(ImportErrorKind.StorageFailed, "The email could not be saved to the database. Nothing was changed; please try again.");
            }
            else
            {
                failure = ImportErrors.FromException(ex);
            }

            _logger.LogError(ex, "Import {ImportId}: commit failed ({Kind}). Subject {Subject}, sender {Sender}, Message-ID {MessageId}.", staged.Id, failure.Kind, L(staged.Email.Subject), L(staged.Email.SenderEmail), L(staged.Email.MessageId));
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

    private async Task<DuplicateMatch?> TryFindDuplicateAsync(StagedEmail staged)
    {
        try
        {
            return await FindExistingAsync(staged.Email, staged.ContentHash, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException)
        {
            return null;
        }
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

    /// <summary>Values from the email go into the log; line breaks must not be able to forge log entries.</summary>
    private static string? L(string? value) => value is null ? null : SafeFileName.ForDisplay(value);

    private static string DuplicateMessage(DuplicateMatch match)
        => $"This email is already registered (\"{SafeFileName.ForDisplay(match.ExistingSubject)}\").";

    private void RestoreToStaging(string finalDirectory, string stagingDirectory)
    {
        try
        {
            if (Directory.Exists(finalDirectory) && !Directory.Exists(stagingDirectory))
                Directory.Move(finalDirectory, stagingDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing is registered, so a copy left in Emails would be an orphan nobody can see. The original is still
            // in Outlook and can be dragged in again, so remove the copy.
            _logger.LogWarning(ex, "Could not move a rolled-back import {ImportId} to staging; deleting the copy.", Path.GetFileName(finalDirectory));
            DeleteQuietly(finalDirectory);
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
