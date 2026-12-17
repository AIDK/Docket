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

    public static string PlaceholderTextOf(PageId id) => id switch
    {
        PageId.Dashboard or PageId.DueToday or PageId.Overdue or PageId.Upcoming or PageId.AllReminders
            => "Your payment reminders will be listed here once email registration is added.",
        PageId.Paid => "Reminders you have marked as paid will be listed here.",
        PageId.Archive => "Archived reminders will be listed here. You will be able to restore or delete them.",
        _ => string.Empty,
    };
}
