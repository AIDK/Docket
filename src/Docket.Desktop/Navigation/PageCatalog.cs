using Docket.Core.Reminders;

namespace Docket.Desktop.Navigation;

/// <summary>Titles and placeholder text for the pages. Later milestones replace the placeholders with real views.</summary>
public static class PageCatalog
{
    public static string TitleOf(PageId id) => id switch
    {
        PageId.Dashboard => "Dashboard",
        PageId.DueToday => "Due Today",
        PageId.Overdue => "Overdue",
        PageId.Upcoming => "Upcoming",
        PageId.AllReminders => "All Reminders",
        PageId.Paid => "Paid",
        PageId.Archive => "Archive",
        PageId.Import => "Import email",
        PageId.Settings => "Settings",
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    /// <summary>Resource key of the outline icon (Themes/Icons.xaml) shown beside the page in the navigation.</summary>
    public static string IconKeyOf(PageId id) => id switch
    {
        PageId.Dashboard => "IconGrid",
        PageId.DueToday => "IconCalendar",
        PageId.Overdue => "IconAlert",
        PageId.Upcoming => "IconClock",
        PageId.AllReminders => "IconList",
        PageId.Paid => "IconCheck",
        PageId.Archive => "IconArchive",
        PageId.Import => "IconImport",
        PageId.Settings => "IconGear",
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    /// <summary>The reminder list a page shows, or null for pages that are not reminder lists.</summary>
    public static ReminderView? ViewOf(PageId id) => id switch
    {
        PageId.DueToday => ReminderView.DueToday,
        PageId.Upcoming => ReminderView.Upcoming,
        PageId.Overdue => ReminderView.Overdue,
        PageId.AllReminders => ReminderView.All,
        PageId.Paid => ReminderView.Paid,
        PageId.Archive => ReminderView.Archive,
        _ => null,
    };

    public static string SubtitleOf(PageId id) => id switch
    {
        PageId.DueToday => "Payments due today",
        PageId.Upcoming => "Payments due in the coming weeks",
        PageId.Overdue => "Payments past their due date",
        PageId.AllReminders => "Every reminder that is pending or paid",
        PageId.Paid => "Reminders you have marked as paid",
        PageId.Archive => "Archived reminders. Open one to restore it or delete it permanently.",
        _ => string.Empty,
    };

    public static string EmptyTextOf(PageId id) => id switch
    {
        PageId.DueToday => "Nothing is due today.",
        PageId.Upcoming => "No upcoming payments. Drag an email from Classic Outlook into Import email to add one.",
        PageId.Overdue => "Nothing is overdue.",
        PageId.AllReminders => "No reminders yet. Drag an email from Classic Outlook into Import email to add one.",
        PageId.Paid => "No reminders have been marked as paid yet.",
        PageId.Archive => "The archive is empty.",
        _ => string.Empty,
    };

    public static string PlaceholderTextOf(PageId id) => id switch
    {
        PageId.Dashboard => "The dashboard arrives in a later version. For now, use the lists in the menu, or import an email.",
        _ => string.Empty,
    };
}
