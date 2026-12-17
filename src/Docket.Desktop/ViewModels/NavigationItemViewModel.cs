using CommunityToolkit.Mvvm.ComponentModel;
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

    [ObservableProperty]
    private bool _isSelected;

    /// <summary>Number shown in the signal colour beside the title; null hides it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCount))]
    private int? _count;

    public bool HasCount => Count is > 0;
}
