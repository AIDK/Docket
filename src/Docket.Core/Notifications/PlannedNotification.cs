using Docket.Core.Entities;

namespace Docket.Core.Notifications;

/// <summary>
/// One notification slot that has come due. <see cref="ScheduledDate"/> is the duplicate-guard key:
/// for Reminder and Overdue it is the local calendar date of the slot (midnight, Kind=Utc, not converted), so changing the
/// notification time later does not make a slot already delivered look new (nor does a time-zone change, unless it moves the local date); for Snoozed it is the instant the snooze ended.
/// </summary>
public sealed record PlannedNotification(Guid ReminderId, NotificationType Type, DateTime ScheduledDate);
