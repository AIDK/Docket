using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Core.Storage;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Reminders;

/// <summary>
/// Loads, changes and deletes reminders. The rules live in Core (<see cref="ReminderRules"/>, <see cref="ReminderTransitions"/>);
/// this class only fetches, applies and saves. Logs ids, subject and sender; never the body or attachment contents.
/// </summary>
public sealed class ReminderService : IReminderService
{
    private readonly IDbContextFactory<DocketDbContext> _dbFactory;
    private readonly ISettingsService _settings;
    private readonly DataPaths _paths;
    private readonly TimeProvider _clock;
    private readonly ReminderChangeNotifier _changes;
    private readonly RecurrenceRoller _roller;
    private readonly ILogger<ReminderService> _logger;

    public ReminderService(
        IDbContextFactory<DocketDbContext> dbFactory,
        ISettingsService settings,
        DataPaths paths,
        TimeProvider clock,
        ReminderChangeNotifier changes,
        RecurrenceRoller roller,
        ILogger<ReminderService> logger)
    {
        _changes = changes;
        _roller = roller;
        _dbFactory = dbFactory;
        _settings = settings;
        _paths = paths;
        _clock = clock;
        _logger = logger;
    }

    public async Task<IReadOnlyList<PaymentReminder>> ListAsync(ReminderView view, CancellationToken cancellationToken = default)
    {
        await _roller.RollAsync(cancellationToken).ConfigureAwait(false);
        var today = Today();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        IQueryable<PaymentReminder> query = db.PaymentReminders.AsNoTracking();

        // Same rules as ReminderRules.IsInView, expressed so SQLite does the filtering.
        query = view switch
        {
            ReminderView.DueToday => query.Where(r => r.Status == ReminderStatus.Pending && r.DueDate == today),
            ReminderView.Upcoming => query.Where(r => r.Status == ReminderStatus.Pending && r.DueDate > today),
            ReminderView.Overdue => query.Where(r => r.Status == ReminderStatus.Pending && r.DueDate < today),
            ReminderView.All => query.Where(r => r.Status != ReminderStatus.Cancelled),
            ReminderView.Paid => query.Where(r => r.Status == ReminderStatus.Paid),
            ReminderView.Archive => query.Where(r => r.Status == ReminderStatus.Cancelled),
            _ => throw new ArgumentOutOfRangeException(nameof(view), view, null),
        };

        query = view switch
        {
            ReminderView.Paid => query.OrderByDescending(r => r.CompletedDate).ThenBy(r => r.Id),
            ReminderView.Archive => query.OrderByDescending(r => r.ArchivedDate).ThenBy(r => r.Id),
            _ => query.OrderBy(r => r.DueDate).ThenBy(r => r.Subject).ThenBy(r => r.Id),
        };

        // The lists only show a few columns, so leave out the email body and recipients (the body can be large).
        return await query.Select(r => new PaymentReminder
        {
            Id = r.Id,
            Subject = r.Subject,
            SenderName = r.SenderName,
            SenderEmail = r.SenderEmail,
            EmailReceivedDate = r.EmailReceivedDate,
            SupplierName = r.SupplierName,
            DueDate = r.DueDate,
            ReminderDate = r.ReminderDate,
            ReminderPreference = r.ReminderPreference,
            Status = r.Status,
            SnoozedUntil = r.SnoozedUntil,
            CompletedDate = r.CompletedDate,
            ArchivedDate = r.ArchivedDate,
            OverduePromptSnoozedUntil = r.OverduePromptSnoozedUntil,
            Recurrence = r.Recurrence,
            RecurrenceDay = r.RecurrenceDay,
            MissedCount = r.MissedCount,
            VatCustomerCode = r.VatCustomerCode,
            VatCustomerName = r.VatCustomerName,
            VatPeriod = r.VatPeriod,
            VatStatus = r.VatStatus,
        }).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<ReminderCounts> CountsAsync(CancellationToken cancellationToken = default)
    {
        await _roller.RollAsync(cancellationToken).ConfigureAwait(false);
        var today = Today();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var pending = db.PaymentReminders.AsNoTracking().Where(r => r.Status == ReminderStatus.Pending);

        // Same rules as ListAsync (and ReminderRules.IsInView).
        var dueToday = await pending.CountAsync(r => r.DueDate == today, cancellationToken).ConfigureAwait(false);
        var upcoming = await pending.CountAsync(r => r.DueDate > today, cancellationToken).ConfigureAwait(false);
        var overdue = await pending.CountAsync(r => r.DueDate < today, cancellationToken).ConfigureAwait(false);
        return new ReminderCounts(dueToday, upcoming, overdue);
    }

    public async Task<IReadOnlyList<ActivityItem>> RecentActivityAsync(int count, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var reminders = db.PaymentReminders.AsNoTracking();

        // Each source is cut to `count` newest first, so the merge below never holds more than 3 x count rows.
        var registered = await reminders.OrderByDescending(r => r.ImportedDate).Take(count)
            .Select(r => new { r.Id, SupplierName = (r.Recurrence != RecurrenceType.None || r.VatPeriod != null) ? r.Subject : r.SupplierName, r.SenderName, r.SenderEmail, At = r.ImportedDate }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var paid = await reminders.Where(r => r.Status == ReminderStatus.Paid && r.CompletedDate != null).OrderByDescending(r => r.CompletedDate).Take(count)
            .Select(r => new { r.Id, SupplierName = (r.Recurrence != RecurrenceType.None || r.VatPeriod != null) ? r.Subject : r.SupplierName, r.SenderName, r.SenderEmail, At = r.CompletedDate!.Value }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var sent = await (from n in db.NotificationHistory.AsNoTracking()
                          where n.Status == NotificationStatus.Sent && n.SentDate != null
                          join r in reminders on n.PaymentReminderId equals r.Id
                          orderby n.SentDate descending
                          select new { n.PaymentReminderId, SupplierName = (r.Recurrence != RecurrenceType.None || r.VatPeriod != null) ? r.Subject : r.SupplierName, r.SenderName, r.SenderEmail, At = n.SentDate!.Value })
            .Take(count).ToListAsync(cancellationToken).ConfigureAwait(false);

        static string Who(string? supplier, string? name, string? email)
            => new[] { supplier, name, email }.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "Unknown sender";

        return [.. registered.Select(r => new ActivityItem(r.Id, ActivityKind.Registered, Who(r.SupplierName, r.SenderName, r.SenderEmail), r.At))
            .Concat(paid.Select(r => new ActivityItem(r.Id, ActivityKind.MarkedPaid, Who(r.SupplierName, r.SenderName, r.SenderEmail), r.At)))
            .Concat(sent.Select(n => new ActivityItem(n.PaymentReminderId, ActivityKind.ReminderSent, Who(n.SupplierName, n.SenderName, n.SenderEmail), n.At)))
            .OrderByDescending(a => a.OccurredUtc).ThenBy(a => a.ReminderId).Take(count)];
    }

    public async Task<PaymentReminder?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _roller.RollAsync(cancellationToken).ConfigureAwait(false);
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.PaymentReminders.AsNoTracking()
            .Include(r => r.Attachments.OrderBy(a => a.StoredFileName))
            .Include(r => r.Occurrences.OrderByDescending(o => o.DueDate))
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false);
    }

    public Task<PaymentReminder> EditAsync(Guid id, ReminderInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        return ChangeAsync(id, "edited", (r, now, today) => ReminderTransitions.Edit(r, input, today, now), cancellationToken);
    }

    public Task<PaymentReminder> MarkPaidAsync(Guid id, DateOnly? expectedDueDate = null, CancellationToken cancellationToken = default)
        => ChangeAsync(id, "marked paid or done", (r, now, today) =>
        {
            if (r.IsVat)
                throw new InvalidReminderOperationException("A VAT reminder is finished by setting its VAT status, not by marking it paid.");
            if (r.IsRecurring)
            {
                if (expectedDueDate is { } expected && r.DueDate != expected)
                    throw new InvalidReminderOperationException("This reminder has already moved on to its next date.");
                ReminderTransitions.MarkDone(r, today, now);
            }
            else
                ReminderTransitions.MarkPaid(r, now);
        }, cancellationToken);

    public Task<PaymentReminder> MarkDoneAsync(Guid id, DateOnly? expectedDueDate = null, CancellationToken cancellationToken = default)
        => ChangeAsync(id, "marked done", (r, now, today) =>
        {
            // The screen may be older than the data: the next occurrence can have arrived and moved the reminder on since it was drawn.
            if (expectedDueDate is { } expected && r.DueDate != expected)
                throw new InvalidReminderOperationException("This reminder has moved on to its next date. Go back to the list and open it again.");
            ReminderTransitions.MarkDone(r, today, now);
        }, cancellationToken);

    public async Task<PaymentReminder> CreateRecurringAsync(ReminderInput input, IReadOnlyList<string> attachmentFiles, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(attachmentFiles);
        var now = _clock.GetUtcNow().UtcDateTime;
        var reminder = ReminderTransitions.CreateRecurring(input, Today(), now);

        var folder = StorageFolderOf(reminder);
        try
        {
            reminder.Attachments = await CopyAttachmentsAsync(reminder, folder, attachmentFiles, [], now, cancellationToken).ConfigureAwait(false);
            await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            db.PaymentReminders.Add(reminder);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            DeleteFolder(reminder.Id, folder);
            throw;
        }

        _changes.NotifyChanged();
        _logger.LogInformation("Repeating reminder {ReminderId} created ({Recurrence}, day {Day}), first due {DueDate}, {Attachments} attachment(s). Title {Title}.",
            reminder.Id, reminder.Recurrence, reminder.RecurrenceDay, reminder.DueDate, reminder.Attachments.Count, L(reminder.Subject));
        return reminder;
    }

    public async Task<IReadOnlyList<Attachment>> AddAttachmentsAsync(Guid id, IReadOnlyList<string> files, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        var now = _clock.GetUtcNow().UtcDateTime;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var reminder = await db.PaymentReminders.Include(r => r.Attachments).FirstOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidReminderOperationException("This reminder no longer exists.");
        if (reminder.OriginalEmailPath is not null)
            throw new InvalidReminderOperationException("Files can only be added to a reminder created by hand.");
        if (reminder.Status == ReminderStatus.Cancelled)
            throw new InvalidReminderOperationException("Restore an archived reminder before adding files.");

        var folder = StorageFolderOf(reminder);
        var used = reminder.Attachments.Select(a => a.StoredFileName.ToUpperInvariant()).ToHashSet();
        var added = await CopyAttachmentsAsync(reminder, folder, files, used, now, cancellationToken).ConfigureAwait(false);
        try
        {
            db.Attachments.AddRange(added);
            reminder.ModifiedDate = now;
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            foreach (var attachment in added)
                TryDeleteFile(attachment.FilePath);
            throw;
        }

        _changes.NotifyChanged();
        _logger.LogInformation("Reminder {ReminderId}: {Count} file(s) added. Title {Title}.", id, added.Count, L(reminder.Subject));
        return added;
    }

    public Task<PaymentReminder> SetVatStatusAsync(Guid id, VatStatus status, CancellationToken cancellationToken = default)
        => ChangeAsync(id, $"VAT status set to {status}", (r, now, _) => ReminderTransitions.AdvanceVat(r, status, now), cancellationToken);

    public Task<PaymentReminder> ReopenAsync(Guid id, CancellationToken cancellationToken = default)
        => ChangeAsync(id, "reopened", (r, now, _) => ReminderTransitions.Reopen(r, now), cancellationToken);

    public Task<PaymentReminder> RestoreAsync(Guid id, CancellationToken cancellationToken = default)
        => ChangeAsync(id, "restored", (r, now, today) => ReminderTransitions.Restore(r, now, today), cancellationToken);

    public Task<PaymentReminder> ClearSnoozeAsync(Guid id, CancellationToken cancellationToken = default)
        => ChangeAsync(id, "snooze cleared", (r, now, _) => ReminderTransitions.ClearSnooze(r, now), cancellationToken);

    public async Task<PaymentReminder> SnoozeAsync(Guid id, SnoozeOption option, CancellationToken cancellationToken = default)
    {
        var settings = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
        return await ChangeAsync(id, $"snoozed ({option})", (r, now, today) =>
        {
            var until = SnoozeCalculator.UntilUtc(r, option, today, settings.NotifyTime, _clock.LocalTimeZone);
            if (r.IsRecurring && until <= now)
                throw new InvalidReminderOperationException("The next occurrence is too close to snooze this further. Mark it done instead, or leave it.", refusedByRule: true);
            ReminderTransitions.Snooze(r, until, now);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<PaymentReminder> KeepOverdueAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var settings = await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
        return await ChangeAsync(id, "kept after the long-overdue prompt",
            (r, now, today) => ReminderTransitions.KeepOverdue(r, today, settings.LongOverdueDays, now), cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> ArchiveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
            return 0;

        var now = _clock.GetUtcNow().UtcDateTime;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var reminders = await db.PaymentReminders
            .Where(r => ids.Contains(r.Id) && r.Status != ReminderStatus.Cancelled)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (var reminder in reminders)
            ReminderTransitions.Archive(reminder, now);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (reminders.Count > 0)
            _changes.NotifyChanged();
        foreach (var reminder in reminders)
            _logger.LogInformation("Reminder {ReminderId} archived. Subject {Subject}, sender {Sender}.", reminder.Id, L(reminder.Subject), L(reminder.SenderEmail));
        return reminders.Count;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var reminder = await db.PaymentReminders.FirstOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidReminderOperationException("This reminder no longer exists.");
        if (reminder.Status != ReminderStatus.Cancelled)
            throw new InvalidReminderOperationException("Only an archived reminder can be deleted. Archive it first.");

        // The folder is derived from the stored path and must stay under the data directory.
        // A reminder created by hand has no email; its files live in the folder named after its id.
        var storedPath = reminder.OriginalEmailPath ?? $"{ManualFolderRelative(reminder)}/files";
        var emailDirectory = FolderOf(storedPath);
        if (emailDirectory is null)
            _logger.LogWarning("Reminder {ReminderId} has stored path {Path}, which is not Emails/yyyy/MM/id; its files will be left in place.", id, storedPath);
        var subject = reminder.Subject;
        var sender = reminder.SenderEmail;

        db.PaymentReminders.Remove(reminder); // attachments and notification history cascade
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _changes.NotifyChanged();
        _logger.LogInformation("Reminder {ReminderId} deleted from the database. Subject {Subject}, sender {Sender}.", id, L(subject), L(sender));

        // A stored path that is not under Emails/yyyy/MM/id is deliberately not deleted; report that the files remain.
        return emailDirectory is not null && DeleteFolder(id, emailDirectory);
    }

    public async Task<int> QuarantineOrphanedFoldersAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_paths.EmailsDirectory))
            return 0;

        HashSet<Guid> owned;
        await using (var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false))
        {
            owned = [.. await db.PaymentReminders.AsNoTracking().Select(r => r.Id).ToListAsync(cancellationToken).ConfigureAwait(false)];
        }

        var cutoff = _clock.GetUtcNow().UtcDateTime - IReminderService.OrphanGracePeriod;
        return await Task.Run(() =>
        {
            var moved = 0;
            foreach (var year in SubDirectories(_paths.EmailsDirectory))
            {
                foreach (var month in SubDirectories(year))
                {
                    foreach (var folder in SubDirectories(month))
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        // Only folders named exactly like an import's id; anything else in there is not ours to touch.
                        if (!Guid.TryParseExact(Path.GetFileName(folder), "N", out var id) || owned.Contains(id))
                            continue;
                        if (Directory.GetLastWriteTimeUtc(folder) > cutoff)
                            continue;

                        if (Quarantine(id, folder))
                            moved++;
                    }

                    RemoveIfEmpty(month);
                }

                RemoveIfEmpty(year);
            }

            return moved;
        }, cancellationToken).ConfigureAwait(false);
    }

    private bool Quarantine(Guid id, string folder)
    {
        try
        {
            Directory.CreateDirectory(_paths.OrphanedDirectory);
            var target = Path.Combine(_paths.OrphanedDirectory, id.ToString("N"));
            for (var n = 2; Directory.Exists(target); n++)
                target = Path.Combine(_paths.OrphanedDirectory, $"{id:N}-{n}");

            Directory.Move(folder, target); // same volume: a rename
            _logger.LogWarning("No reminder owns email folder {Folder}; moved it to {Target}. Delete it from there if it is not needed.", folder, target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "No reminder owns email folder {Folder}, and it could not be moved to the Orphaned folder.", folder);
            return false;
        }
    }

    /// <summary>Real directories only (a link is never followed, so the sweep cannot reach outside the data directory). A folder that cannot be read is skipped.</summary>
    private static List<string> SubDirectories(string directory)
    {
        var result = new List<string>();
        try
        {
            foreach (var path in Directory.EnumerateDirectories(directory))
            {
                try
                {
                    if (!new DirectoryInfo(path).Attributes.HasFlag(FileAttributes.ReparsePoint))
                        result.Add(path);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Vanished or unreadable while walking: leave it.
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Unreadable folder: leave it.
        }

        return result;
    }

    private static void RemoveIfEmpty(string directory)
    {
        try
        {
            if (!Directory.EnumerateFileSystemEntries(directory).Any())
                Directory.Delete(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An empty folder left behind is harmless.
        }
    }

    private async Task<PaymentReminder> ChangeAsync(
        Guid id, string what, Action<PaymentReminder, DateTime, DateOnly> apply, CancellationToken cancellationToken)
    {
        await _roller.RollAsync(cancellationToken).ConfigureAwait(false); // a repeating reminder is brought up to today before it is changed
        var now = _clock.GetUtcNow().UtcDateTime;
        var today = Today();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var reminder = await db.PaymentReminders
            .Include(r => r.Attachments)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidReminderOperationException("This reminder no longer exists.");

        apply(reminder, now, today);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _changes.NotifyChanged();
        _logger.LogInformation("Reminder {ReminderId} {Change}. Subject {Subject}, sender {Sender}.", id, what, L(reminder.Subject), L(reminder.SenderEmail));
        return reminder;
    }

    private DateOnly Today()
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_clock.GetUtcNow(), _clock.LocalTimeZone).DateTime);

    /// <summary>The "Emails/yyyy/MM/id" folder that holds original.msg, or null if the stored path is not under the data directory.</summary>
    private string? FolderOf(string relativeMsgPath)
    {
        try
        {
            var msg = SafeFileName.CombineUnder(_paths.Root, relativeMsgPath);
            var folder = Path.GetDirectoryName(msg);
            if (folder is null)
                return null;

            // Exactly Emails/yyyy/MM/id. A shorter path (say Emails/2026) would make the recursive delete take other reminders' emails with it.
            var relative = Path.GetRelativePath(_paths.EmailsDirectory, folder);
            var segments = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return segments.Length == 3 && segments.All(s => s.Length > 0 && s != "..") ? folder : null;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Stored email path {Path} is not under the data directory; no files will be deleted.", relativeMsgPath);
            return null;
        }
    }

    private static string ManualFolderRelative(PaymentReminder reminder)
        => $"Emails/{reminder.CreatedDate:yyyy}/{reminder.CreatedDate:MM}/{reminder.Id:N}";

    private string StorageFolderOf(PaymentReminder reminder)
        => SafeFileName.CombineUnder(_paths.Root, ManualFolderRelative(reminder));

    /// <summary>Copies the files into <c>attachments</c> under the reminder's folder and describes them. Removes what it copied if any file fails.</summary>
    private async Task<List<Attachment>> CopyAttachmentsAsync(
        PaymentReminder reminder, string folder, IReadOnlyList<string> files, HashSet<string> usedNames, DateTime now, CancellationToken cancellationToken)
    {
        var copied = new List<Attachment>();
        var attachmentsDirectory = Path.Combine(folder, "attachments");
        try
        {
            foreach (var source in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var info = new FileInfo(source);
                if (!info.Exists)
                    throw new InvalidReminderOperationException($"The file \"{SafeFileName.ForDisplay(info.Name)}\" could not be found.");

                var stored = SafeFileName.MakeUnique(SafeFileName.Sanitize(info.Name, "attachment"), usedNames);
                var target = SafeFileName.CombineUnder(attachmentsDirectory, stored);
                Directory.CreateDirectory(attachmentsDirectory);
                try
                {
                    await using var from = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920, useAsync: true);
                    await using var to = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                    await from.CopyToAsync(to, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    TryDeleteFile($"{ManualFolderRelative(reminder)}/attachments/{stored}"); // a half-written copy
                    _logger.LogWarning(ex, "Reminder {ReminderId}: could not copy attachment {FileName}.", reminder.Id, L(info.Name));
                    throw new InvalidReminderOperationException($"The file \"{SafeFileName.ForDisplay(info.Name)}\" could not be copied. Is it open in another program?");
                }

                copied.Add(new Attachment
                {
                    Id = Guid.NewGuid(),
                    PaymentReminderId = reminder.Id,
                    FileName = info.Name,
                    StoredFileName = stored,
                    FilePath = $"{ManualFolderRelative(reminder)}/attachments/{stored}",
                    ContentType = null,
                    FileSize = info.Length,
                    CreatedDate = now,
                });
            }

            return copied;
        }
        catch
        {
            foreach (var attachment in copied)
                TryDeleteFile(attachment.FilePath);
            throw;
        }
    }

    private void TryDeleteFile(string relativePath)
    {
        try
        {
            File.Delete(SafeFileName.CombineUnder(_paths.Root, relativePath));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "Could not remove copied file {Path}.", relativePath);
        }
    }

    private bool DeleteFolder(Guid id, string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The record is gone, so the folder is an orphan the person cannot see. Say so in the log; do not fail the delete.
            _logger.LogWarning(ex, "Reminder {ReminderId} was deleted but its folder {Folder} could not be removed.", id, folder);
            return false;
        }
    }

    /// <summary>Values from the email go into the log; line breaks must not be able to forge log entries.</summary>
    private static string? L(string? value) => value is null ? null : SafeFileName.ForDisplay(value);
}
