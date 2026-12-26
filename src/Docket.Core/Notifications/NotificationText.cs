using System.Globalization;

namespace Docket.Core.Notifications;

/// <summary>
/// The wording of a notification, in one place so it can be unit tested and every channel says the same thing.
/// Only the supplier or sender, the subject and the due date appear: no email body and no amounts, because a notification
/// can be read on a locked screen.
/// </summary>
public static class NotificationText
{
    public const string FallbackTitle = "Payment reminder";
    public const string RecurringTitle = "Recurring reminder";
    public const string VatTitle = "VAT reminder";

    /// <summary>The first line: who the payment is for.</summary>
    public static string Title(NotificationItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.IsRecurring)
            return RecurringTitle;
        if (item.IsVat)
            return VatTitle;
        return string.IsNullOrWhiteSpace(item.Supplier) ? FallbackTitle : item.Supplier.Trim();
    }

    /// <summary>The second line: the email subject.</summary>
    public static string Subject(NotificationItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return string.IsNullOrWhiteSpace(item.Subject) ? "(no subject)" : item.Subject.Trim();
    }

    /// <summary>The third line: how close the due date is and the date itself, for example "Overdue by 2 days. Due 16 Dec 2026".</summary>
    public static string DueLine(NotificationItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var date = item.DueDate.ToString("d MMM yyyy", CultureInfo.CurrentCulture);
        return $"{DueText(item.DaysUntilDue)}. Due {date}";
    }

    /// <summary>"Due today", "Due tomorrow", "Due in 3 days", "Overdue by 1 day".</summary>
    public static string DueText(int daysUntilDue) => daysUntilDue switch
    {
        0 => "Due today",
        1 => "Due tomorrow",
        > 1 => $"Due in {daysUntilDue} days",
        -1 => "Overdue by 1 day",
        _ => $"Overdue by {-daysUntilDue} days",
    };

    public static string DigestTitle(int count) => count == 1 ? "1 payment needs attention" : $"{count} payments need attention";

    /// <summary>A one-line summary of a digest: counts by kind, never subjects.</summary>
    public static string DigestSummary(IReadOnlyCollection<NotificationItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var overdue = items.Count(i => i.DaysUntilDue < 0);
        var today = items.Count(i => i.DaysUntilDue == 0);
        var upcoming = items.Count - overdue - today;

        var parts = new List<string>();
        if (overdue > 0)
            parts.Add($"{overdue} overdue");
        if (today > 0)
            parts.Add($"{today} due today");
        if (upcoming > 0)
            parts.Add($"{upcoming} coming up");

        return string.Join(", ", parts);
    }
}
