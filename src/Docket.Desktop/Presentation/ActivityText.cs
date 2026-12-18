using System.Globalization;
using Docket.Core.Reminders;

namespace Docket.Desktop.Presentation;

/// <summary>Wording for the Recent Activity card.</summary>
public static class ActivityText
{
    public static string Title(ActivityKind kind) => kind switch
    {
        ActivityKind.Registered => "New reminder added",
        ActivityKind.MarkedPaid => "Marked as paid",
        ActivityKind.ReminderSent => "Reminder sent",
        _ => kind.ToString(),
    };

    /// <summary>"Today at 14:32", "Yesterday at 16:20", otherwise the date.</summary>
    public static string When(DateTime occurredUtc, DateTime nowLocal)
    {
        var local = occurredUtc.ToLocalTime();
        var time = local.ToString("HH:mm", CultureInfo.CurrentCulture);
        if (local.Date == nowLocal.Date)
            return $"Today at {time}";
        if (local.Date == nowLocal.Date.AddDays(-1))
            return $"Yesterday at {time}";
        return local.ToString("d MMM yyyy", CultureInfo.CurrentCulture);
    }
}
