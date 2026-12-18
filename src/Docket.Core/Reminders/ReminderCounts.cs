namespace Docket.Core.Reminders;

/// <summary>How many reminders are on the lists that show a count beside their menu entry.</summary>
public sealed record ReminderCounts(int DueToday, int Upcoming, int Overdue)
{
    public static ReminderCounts Empty { get; } = new(0, 0, 0);
}
