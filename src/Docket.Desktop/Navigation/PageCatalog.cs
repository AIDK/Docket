namespace Docket.Desktop.Navigation;

/// <summary>Titles and placeholder text for the pages. Later milestones replace the placeholders with real views.</summary>
public static class PageCatalog
{
    public static string TitleOf(PageId id) => id switch
    {
        PageId.Today => "Today",
        PageId.Overdue => "Overdue",
        PageId.Upcoming => "Upcoming",
        PageId.Everything => "Everything",
        PageId.Paid => "Paid",
        PageId.Archive => "Archive",
        PageId.Import => "Import email",
        PageId.Settings => "Settings",
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    public static string PlaceholderTextOf(PageId id) => id switch
    {
        PageId.Today or PageId.Overdue or PageId.Upcoming or PageId.Everything
            => "Your payment reminders will be listed here once email registration is added.",
        PageId.Paid => "Reminders you have marked as paid will be listed here.",
        PageId.Archive => "Archived reminders will be listed here. You will be able to restore or delete them.",
        _ => string.Empty,
    };
}
