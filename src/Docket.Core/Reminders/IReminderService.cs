using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>Reads and changes registered reminders. Every method uses the service's own clock for "today" and "now".</summary>
public interface IReminderService
{
    /// <summary>Reminders on a list, soonest due date first. Only the columns the lists show are loaded: no body, recipients or attachments.</summary>
    Task<IReadOnlyList<PaymentReminder>> ListAsync(ReminderView view, CancellationToken cancellationToken = default);

    /// <summary>The numbers shown beside Due Today, Upcoming and Overdue in the menu. Same rules as the lists, so the number always matches the list.</summary>
    Task<ReminderCounts> CountsAsync(CancellationToken cancellationToken = default);

    /// <summary>The newest things that happened, newest first: reminders registered, marked paid, and notifications sent. Built from existing timestamps; no separate log is kept.</summary>
    Task<IReadOnlyList<ActivityItem>> RecentActivityAsync(int count, CancellationToken cancellationToken = default);

    /// <summary>One reminder with its attachments, or null if it no longer exists.</summary>
    Task<PaymentReminder?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PaymentReminder> EditAsync(Guid id, ReminderInput input, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a repeating reminder by hand (no email), copying the given files into the data directory as its attachments.
    /// Nothing is kept when any step fails. Throws <see cref="InvalidReminderOperationException"/> for invalid input or an unreadable file.
    /// </summary>
    Task<PaymentReminder> CreateRecurringAsync(ReminderInput input, IReadOnlyList<string> attachmentFiles, CancellationToken cancellationToken = default);

    /// <summary>Copies more files onto an existing reminder. Same rules as <see cref="CreateRecurringAsync"/>; returns the new attachments.</summary>
    Task<IReadOnlyList<Attachment>> AddAttachmentsAsync(Guid id, IReadOnlyList<string> files, CancellationToken cancellationToken = default);

    /// <summary>"Done" on a repeating reminder: this occurrence is finished and the reminder moves to the next one.</summary>
    /// <param name="expectedDueDate">The due date the caller's screen shows; when the reminder has since moved on, nothing is marked and an error is thrown.</param>
    Task<PaymentReminder> MarkDoneAsync(Guid id, DateOnly? expectedDueDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves a VAT reminder forward to Received, Captured or VAT Captured. Never backwards. VAT Captured archives it at once.
    /// Throws <see cref="InvalidReminderOperationException"/> for a reminder that is not a VAT reminder, is archived, or would move backwards.
    /// </summary>
    Task<PaymentReminder> SetVatStatusAsync(Guid id, VatStatus status, CancellationToken cancellationToken = default);

    /// <summary>Marks a reminder paid, or done when it repeats (what the notification button does, since it cannot know which one it is).</summary>
    /// <param name="expectedDueDate">For a repeating reminder only (see <see cref="MarkDoneAsync"/>); ignored otherwise.</param>
    Task<PaymentReminder> MarkPaidAsync(Guid id, DateOnly? expectedDueDate = null, CancellationToken cancellationToken = default);
    Task<PaymentReminder> ReopenAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PaymentReminder> SnoozeAsync(Guid id, SnoozeOption option, CancellationToken cancellationToken = default);
    Task<PaymentReminder> ClearSnoozeAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PaymentReminder> KeepOverdueAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PaymentReminder> RestoreAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Archives several reminders at once. Ones that are missing or already archived are skipped; returns how many were archived.</summary>
    Task<int> ArchiveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Permanently deletes an archived reminder: the database record and the stored copy of the email and attachments.
    /// The original email in Outlook is never touched. Throws <see cref="InvalidReminderOperationException"/> unless it is archived.
    /// Returns false when the record was deleted but the stored files could not be removed (for example, one is open in another program).
    /// </summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves stored email folders (Emails/yyyy/MM/id) that no reminder owns, such as one left behind when a delete could not
    /// remove its files, into the Orphaned folder. They are moved, not deleted: the .msg files are the source of truth, and a
    /// replaced or restored database would otherwise make every email look orphaned. Folders changed in the last
    /// <see cref="OrphanGracePeriod"/> are left alone, so an import running in another process is never touched.
    /// Returns how many folders were moved.
    /// </summary>
    Task<int> QuarantineOrphanedFoldersAsync(CancellationToken cancellationToken = default);

    /// <summary>How recently a folder must have changed to be left alone by the orphan sweep.</summary>
    static readonly TimeSpan OrphanGracePeriod = TimeSpan.FromHours(1);
}
