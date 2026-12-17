namespace Docket.Core.Entities;

/// <summary>One registered email plus its manually entered due date and reminder settings.</summary>
public class PaymentReminder
{
    public Guid Id { get; set; }

    public string Subject { get; set; } = string.Empty;
    public string? SenderName { get; set; }
    public string? SenderEmail { get; set; }

    /// <summary>Recipient addresses (stored as a JSON array).</summary>
    public List<string> Recipients { get; set; } = [];

    public DateTime? EmailReceivedDate { get; set; }

    /// <summary>Plain-text body for display and search only. The .msg file is the source of truth.</summary>
    public string? EmailBody { get; set; }

    /// <summary>Path of the original .msg, relative to the data directory.</summary>
    public string OriginalEmailPath { get; set; } = string.Empty;

    public string? ContentHash { get; set; }
    public string? MessageId { get; set; }
    public string? SupplierName { get; set; }

    /// <summary>Local calendar date; no time zone.</summary>
    public DateOnly DueDate { get; set; }
    public DateOnly ReminderDate { get; set; }
    public ReminderPreference ReminderPreference { get; set; } = ReminderPreference.OnDueDate;

    public DateTime? SnoozedUntil { get; set; }
    public ReminderStatus Status { get; set; } = ReminderStatus.Pending;
    public DateTime? ArchivedDate { get; set; }

    /// <summary>Set by "Keep" on the long-overdue prompt; the prompt stays hidden until this date.</summary>
    public DateOnly? OverduePromptSnoozedUntil { get; set; }

    public string? Notes { get; set; }

    public DateTime ImportedDate { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime ModifiedDate { get; set; }
    public DateTime? CompletedDate { get; set; }

    public List<Attachment> Attachments { get; set; } = [];
    public List<NotificationHistory> Notifications { get; set; } = [];
}
