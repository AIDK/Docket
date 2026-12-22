namespace Docket.Core.Entities;

/// <summary>One finished occurrence of a recurring reminder, kept so the detail view can show what was done and what was missed.</summary>
public class RecurrenceOccurrence
{
    public Guid Id { get; set; }
    public Guid PaymentReminderId { get; set; }

    /// <summary>The due date of the occurrence this row is about.</summary>
    public DateOnly DueDate { get; set; }

    public OccurrenceOutcome Outcome { get; set; }

    /// <summary>When it was marked done, or when Docket recorded it as missed (UTC).</summary>
    public DateTime RecordedDate { get; set; }
}
