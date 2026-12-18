namespace Docket.Core.Reminders;

/// <summary>The five states the person sees. Only Pending, Paid and Archived are stored; Due Today and Overdue are computed.</summary>
public enum EffectiveStatus
{
    Pending,
    DueToday,
    Overdue,
    Paid,
    Archived,
}
