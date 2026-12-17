using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Desktop.Navigation;

namespace Docket.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly INavigationService _navigation;
    private readonly List<NavigationItemViewModel> _all;

    public MainViewModel(INavigationService navigation)
    {
        _navigation = navigation;

        // Order follows the approved mockup. Import email stays as a menu entry until the dashboard has its own drop zone.
        MainItems =
        [
            new(PageId.Dashboard), new(PageId.DueToday), new(PageId.Upcoming), new(PageId.Overdue),
            new(PageId.AllReminders), new(PageId.Paid), new(PageId.Archive), new(PageId.Import),
        ];
        SettingsItems = [new(PageId.Settings)];
        _all = [.. MainItems, .. SettingsItems];

        _navigation.Navigated += (_, _) => OnNavigated();
    }

    public IReadOnlyList<NavigationItemViewModel> MainItems { get; }
    public IReadOnlyList<NavigationItemViewModel> SettingsItems { get; }

    [ObservableProperty]
    private PageViewModel? _currentPage;

    public Task InitializeAsync(CancellationToken cancellationToken = default)
        => _navigation.NavigateToAsync(PageId.Dashboard, cancellationToken);

    [RelayCommand]
    private Task NavigateAsync(NavigationItemViewModel? item)
        => item is null ? Task.CompletedTask : _navigation.NavigateToAsync(item.Id);

    private void OnNavigated()
    {
        CurrentPage = _navigation.Current;
        foreach (var item in _all)
            item.IsSelected = item.Id == _navigation.CurrentId;
    }
}
