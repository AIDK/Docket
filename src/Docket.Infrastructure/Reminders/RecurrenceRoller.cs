using Docket.Core.Entities;
using Docket.Core.Reminders;
using Docket.Core.Import;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Docket.Infrastructure.Persistence;

namespace Docket.Infrastructure.Reminders;

/// <summary>
/// Moves unfinished repeating reminders on once their next occurrence has arrived (see <see cref="RecurrenceSchedule.Roll"/>).
/// Run by the background check and before the app reads reminders, so a missed occurrence is recorded and the new due date shows even if
/// Docket was closed on the day. One caller at a time, and each call reads fresh data, so two callers can never record the same miss twice.
/// </summary>
public sealed class RecurrenceRoller(
    IDbContextFactory<DocketDbContext> dbFactory, TimeProvider clock, ReminderChangeNotifier changes, ILogger<RecurrenceRoller> logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1); // never disposed: the roller lives as long as the app

    /// <summary>Returns how many reminders were moved on.</summary>
    public async Task<int> RollAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await RollCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Reads and notifications must not depend on this write succeeding (a locked database, say); the next call tries again.
            logger.LogError(ex, "Moving repeating reminders on failed; carrying on with the data as it is.");
            return 0;
        }
    }

    private async Task<int> RollCoreAsync(CancellationToken cancellationToken)
    {
        var nowUtc = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(nowUtc, clock.LocalTimeZone));

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
            var behind = await db.PaymentReminders
                .Where(r => r.Status == ReminderStatus.Pending && r.Recurrence != RecurrenceType.None && r.DueDate < today)
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            var rolled = new List<(PaymentReminder Reminder, int Missed)>();
            foreach (var reminder in behind)
            {
                var missed = RecurrenceSchedule.Roll(reminder, today, nowUtc);
                if (missed > 0)
                    rolled.Add((reminder, missed));
            }

            if (rolled.Count == 0)
                return 0;

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            foreach (var (reminder, missed) in rolled)
            {
                logger.LogInformation(
                    "Repeating reminder {ReminderId} missed {Missed} occurrence(s) and moved on to {DueDate}. Title {Title}.",
                    reminder.Id, missed, reminder.DueDate, SafeFileName.ForDisplay(reminder.Subject));
            }

            changes.NotifyChanged();
            return rolled.Count;
        }
        finally
        {
            _gate.Release();
        }
    }
}
