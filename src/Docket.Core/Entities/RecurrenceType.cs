namespace Docket.Core.Entities;

/// <summary>How a manually created reminder repeats. Stored as an integer; <see cref="None"/> is an ordinary one-off reminder.</summary>
public enum RecurrenceType
{
    None = 0,

    /// <summary>Every week on one weekday (<see cref="PaymentReminder.RecurrenceDay"/> is 1 = Monday to 7 = Sunday).</summary>
    Weekly = 1,

    /// <summary>Every month on one day of the month (1 to 31; 29 to 31 fall on the last day of shorter months).</summary>
    Monthly = 2,
}
