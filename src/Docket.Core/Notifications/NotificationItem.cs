using Docket.Core.Entities;

namespace Docket.Core.Notifications;

/// <summary>
/// What a notification channel needs to show one reminder. Deliberately small: no email body and no amounts
/// (notifications can appear on a locked screen).
/// </summary>
/// <param name="DaysUntilDue">Negative when overdue, zero when due today.</param>
public sealed record NotificationItem(
    Guid ReminderId,
    NotificationType Type,
    string Subject,
    string? Supplier,
    DateOnly DueDate,
    int DaysUntilDue,
    bool IsRecurring = false,
    bool IsWeekly = false,
    bool IsVat = false);
