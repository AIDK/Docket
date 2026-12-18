namespace Docket.Core.Reminders;

/// <summary>One line of recent activity. <paramref name="Who"/> is the supplier, or the sender if no supplier was entered.</summary>
public sealed record ActivityItem(Guid ReminderId, ActivityKind Kind, string Who, DateTime OccurredUtc);
