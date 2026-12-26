using Docket.Core.Entities;
using Docket.Core.Notifications;
using Docket.Core.Settings;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Reminders;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Notifications;

/// <summary>
/// One evaluation pass: finds the notifications that are due, records each in <c>NotificationHistory</c> <em>before</em> delivering it
/// (the unique key makes delivery at-most-once per slot, even across restarts), hands them to the sink and records the outcome.
/// Everything is read from the database each time; nothing is scheduled in memory. Logs ids, subject and sender; never body content.
/// </summary>
public sealed class NotificationEngine(
    IDbContextFactory<DocketDbContext> dbFactory,
    ISettingsService settings,
    INotificationSink sink,
    RecurrenceRoller roller,
    TimeProvider clock,
    ILogger<NotificationEngine> logger)
{
    /// <summary>More notifications than this in one pass are shown as a single summary.</summary>
    public const int MaxIndividualNotifications = 3;

    private const int MaxErrorLength = 2000;
    private const int SqliteUniqueViolation = 2067; // SQLITE_CONSTRAINT_UNIQUE

    /// <summary>
    /// Clears history rows that must not block their slot, so those slots are planned again at the next pass. Call once at
    /// startup, before the first pass, while nothing else can be delivering. Returns how many rows were removed.
    /// <list type="bullet">
    /// <item><description><b>Pending</b>: left by a crash or exit between recording and delivering. Delivering again risks a rare
    /// duplicate; not delivering risks a missed payment notice, which is worse.</description></item>
    /// <item><description><b>Failed</b>: retried once per start of Docket, never within a run, so a notification channel that
    /// keeps failing cannot repeat every minute. The planner only ever offers the latest due slot, so an old failure is not
    /// resent late.</description></item>
    /// <item><description><b>Skipped by the stand-in sink</b> (M5, before toasts existed): nothing was shown, so the slot is
    /// owed. Only that sink's own rows are removed, identified by its reason text.</description></item>
    /// </list>
    /// </summary>
    public async Task<int> RecoverAtStartupAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var rows = await db.NotificationHistory
            .Where(h => h.Status == NotificationStatus.Pending
                || h.Status == NotificationStatus.Failed
                || (h.Status == NotificationStatus.Skipped && h.ErrorMessage == LoggingNotificationSink.SkipReason))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        foreach (var row in rows)
        {
            logger.LogWarning(
                "Notification {HistoryId} for reminder {ReminderId} ({Type}) was left {Status} ({Error}); it will be planned again.",
                row.Id, row.PaymentReminderId, row.NotificationType, row.Status, row.ErrorMessage);
        }

        if (rows.Count > 0)
        {
            db.NotificationHistory.RemoveRange(rows);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return rows.Count;
    }

    /// <summary>Runs one pass. Returns how many notifications were recorded and handed to the sink.</summary>
    public async Task<int> EvaluateAsync(string reason, CancellationToken cancellationToken)
    {
        // Repeating reminders whose next occurrence has arrived move on first, so the due date planned below is the current one.
        await roller.RollAsync(cancellationToken).ConfigureAwait(false);

        var appSettings = await settings.GetAsync(cancellationToken).ConfigureAwait(false);
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var zone = clock.LocalTimeZone;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone));

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        // Pending reminders whose reminder date has come. Everything else cannot have a slot due.
        var candidates = await db.PaymentReminders.AsNoTracking()
            .Where(r => r.Status == ReminderStatus.Pending && r.ReminderDate <= today)
            .Select(r => new PaymentReminder
            {
                Id = r.Id,
                Subject = r.Subject,
                SenderName = r.SenderName,
                SenderEmail = r.SenderEmail,
                SupplierName = r.SupplierName,
                Status = r.Status,
                DueDate = r.DueDate,
                ReminderDate = r.ReminderDate,
                SnoozedUntil = r.SnoozedUntil,
                OverduePromptSnoozedUntil = r.OverduePromptSnoozedUntil,
                Recurrence = r.Recurrence,
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        // Everything already recorded for these reminders, whatever its outcome: at most once per slot.
        var ids = candidates.Select(r => r.Id).ToList();
        var history = (await db.NotificationHistory.AsNoTracking()
            .Where(h => ids.Contains(h.PaymentReminderId))
            .Select(h => new { h.PaymentReminderId, h.NotificationType, h.ScheduledDate })
            .ToListAsync(cancellationToken).ConfigureAwait(false))
            .Select(h => (h.PaymentReminderId, h.NotificationType, h.ScheduledDate))
            .ToHashSet();

        var planned = new List<(PaymentReminder Reminder, PlannedNotification Slot)>();
        foreach (var reminder in candidates)
        {
            var slot = NotificationPlanner.LatestDue(
                reminder, nowUtc, zone, appSettings.NotifyTime, appSettings.LongOverdueDays,
                (type, key) => history.Contains((reminder.Id, type, key)));
            if (slot is not null && !history.Contains((slot.ReminderId, slot.Type, slot.ScheduledDate)))
                planned.Add((reminder, slot));
        }

        if (planned.Count == 0)
        {
            logger.LogDebug("Notification check ({Reason}): {Candidates} reminder(s) examined, nothing new is due.", reason, candidates.Count);
            return 0;
        }

        // Record first. A row that cannot be inserted (the unique key says it exists) is not delivered.
        var recorded = new List<(PaymentReminder Reminder, NotificationHistory Row)>();
        try
        {
            foreach (var (reminder, slot) in planned)
            {
                var row = new NotificationHistory
                {
                    Id = Guid.NewGuid(),
                    PaymentReminderId = reminder.Id,
                    NotificationType = slot.Type,
                    ScheduledDate = slot.ScheduledDate,
                    Status = NotificationStatus.Pending,
                };
                db.NotificationHistory.Add(row);
                try
                {
                    await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    recorded.Add((reminder, row));
                }
                catch (OperationCanceledException)
                {
                    db.Entry(row).State = EntityState.Detached; // or the clean-up save below would insert it
                    throw;
                }
                catch (DbUpdateException ex)
                {
                    db.Entry(row).State = EntityState.Detached;
                    if (ex.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteUniqueViolation })
                    {
                        logger.LogWarning(ex, "Notification for reminder {ReminderId} ({Type}) was already recorded; skipping it.", reminder.Id, slot.Type);
                    }
                    else
                    {
                        // A locked database, a full disk or a deleted reminder: not delivered this pass; the next pass tries again.
                        logger.LogError(ex, "Could not record notification for reminder {ReminderId} ({Type}); skipping it for this pass.", reminder.Id, slot.Type);
                    }
                }
            }

            if (recorded.Count == 0)
                return 0;

            logger.LogInformation("Notification check ({Reason}): {Count} notification(s) due.", reason, recorded.Count);

            var asDigest = recorded.Count > MaxIndividualNotifications;
            if (asDigest)
            {
                await DeliverAsync(db, recorded, asDigest: true, today, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                foreach (var one in recorded)
                    await DeliverAsync(db, [one], asDigest: false, today, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            // Cancelled mid-way: nothing may stay Pending, or it would look like a delivery in progress.
            var unfinished = recorded.Where(r => r.Row.Status == NotificationStatus.Pending).ToList();
            if (unfinished.Count > 0)
            {
                foreach (var (_, row) in unfinished)
                {
                    row.Status = NotificationStatus.Failed;
                    row.ErrorMessage = "Delivery was interrupted, or its outcome could not be saved.";
                }

                try
                {
                    await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Could not mark {Count} unfinished notification(s) as failed; startup recovery will.", unfinished.Count);
                }
            }
        }

        return recorded.Count;
    }

    private async Task DeliverAsync(
        DocketDbContext db,
        IReadOnlyList<(PaymentReminder Reminder, NotificationHistory Row)> batch,
        bool asDigest,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var items = batch.Select(b => new NotificationItem(
            b.Reminder.Id,
            b.Row.NotificationType,
            b.Reminder.Subject,
            FirstNonEmpty(b.Reminder.SupplierName, b.Reminder.SenderName, b.Reminder.SenderEmail),
            b.Reminder.DueDate,
            b.Reminder.DueDate.DayNumber - today.DayNumber,
            b.Reminder.IsRecurring,
            b.Reminder.Recurrence == RecurrenceType.Weekly,
            b.Reminder.IsVat)).ToList();

        NotificationStatus status;
        string? detail;
        try
        {
            var result = await sink.DeliverAsync(items, asDigest, cancellationToken).ConfigureAwait(false);
            status = result.Status;
            detail = result.Detail;
        }
        catch (OperationCanceledException)
        {
            throw; // the caller's finally block marks the rest as failed
        }
        catch (Exception ex)
        {
            status = NotificationStatus.Failed;
            detail = $"{ex.GetType().Name}: {ex.Message}";
            logger.LogError(ex, "Delivering {Count} notification(s) failed: {Ids}.", batch.Count, string.Join(", ", batch.Select(b => b.Reminder.Id)));
        }

        var sentAt = clock.GetUtcNow().UtcDateTime;
        foreach (var (reminder, row) in batch)
        {
            row.Status = status;
            row.SentDate = status == NotificationStatus.Sent ? sentAt : null;
            row.ErrorMessage = detail is null ? null : detail.Length <= MaxErrorLength ? detail : detail[..MaxErrorLength];
            logger.LogInformation(
                "Notification {HistoryId}: reminder {ReminderId} {Type} -> {Status}. Subject '{Subject}', sender '{Sender}'.",
                row.Id, reminder.Id, row.NotificationType, status, reminder.Subject, reminder.SenderEmail);
        }

        await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false); // the outcome of a delivery is always written
    }

    private static string? FirstNonEmpty(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
