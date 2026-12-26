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

    /// <summary>Path of the original .msg, relative to the data directory. Null for a recurring reminder, which is created by hand.</summary>
    public string? OriginalEmailPath { get; set; }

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

    /// <summary>How this reminder repeats. <see cref="RecurrenceType.None"/> for a reminder registered from an email.</summary>
    public RecurrenceType Recurrence { get; set; }

    /// <summary>Weekday (1 = Monday to 7 = Sunday) when weekly; day of the month (1 to 31) when monthly.</summary>
    public int? RecurrenceDay { get; set; }

    /// <summary>How many occurrences were missed since this reminder was last marked done. Reset by "Done".</summary>
    public int MissedCount { get; set; }

    /// <summary>Customer code of a VAT reminder (for example "A101"); null for every other reminder.</summary>
    public string? VatCustomerCode { get; set; }

    public string? VatCustomerName { get; set; }

    /// <summary>VAT period of a VAT reminder as the workbook writes it (for example "202611"). Set exactly when this is a VAT reminder.</summary>
    public string? VatPeriod { get; set; }

    /// <summary>Progress of a VAT reminder. Always <see cref="Entities.VatStatus.NotStarted"/> for other reminders.</summary>
    public VatStatus VatStatus { get; set; }

    public string? Notes { get; set; }

    public DateTime ImportedDate { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime ModifiedDate { get; set; }
    public DateTime? CompletedDate { get; set; }

    /// <summary>True for a reminder that repeats. Computed; not stored.</summary>
    public bool IsRecurring => Recurrence != RecurrenceType.None;

    /// <summary>True for a reminder created from the VAT workbook. Computed; not stored.</summary>
    public bool IsVat => VatPeriod is not null;

    public List<Attachment> Attachments { get; set; } = [];
    public List<RecurrenceOccurrence> Occurrences { get; set; } = [];
    public List<NotificationHistory> Notifications { get; set; } = [];
}
