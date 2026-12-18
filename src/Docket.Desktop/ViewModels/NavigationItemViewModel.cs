using CommunityToolkit.Mvvm.ComponentModel;
using Docket.Core.Reminders;
using Docket.Desktop.Navigation;

namespace Docket.Desktop.ViewModels;

public partial class NavigationItemViewModel : ObservableObject
{
    public NavigationItemViewModel(PageId id)
    {
        Id = id;
        Title = PageCatalog.TitleOf(id);
        IconKey = PageCatalog.IconKeyOf(id);
    }

    public PageId Id { get; }
    public string Title { get; }
    public string IconKey { get; }

    /// <summary>Colour of the count badge, using the same colours as the status pills in the lists.</summary>
    public EffectiveStatus CountKind => Id switch
    {
        PageId.Overdue => EffectiveStatus.Overdue,
        PageId.DueToday => EffectiveStatus.DueToday,
        _ => EffectiveStatus.Pending,
    };

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Number shown in a pill beside the title; null or zero hides it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCount))]
    private int? _count;

    public bool HasCount => Count is > 0;
}
