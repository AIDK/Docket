namespace Docket.Core.Reminders;

/// <summary>The kind of reminder the dashboard table is narrowed to. <see cref="None"/> shows every reminder.</summary>
public enum ReminderKindFilter
{
    None = 0,
    Vat,
    Recurring,

    /// <summary>The original email reminders: neither VAT nor recurring.</summary>
    Standard,
}
