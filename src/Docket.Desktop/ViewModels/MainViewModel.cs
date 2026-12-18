using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Reminders;
using Docket.Desktop.Navigation;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly INavigationService _navigation;
    private readonly List<NavigationItemViewModel> _all;
    private readonly IReminderService _reminders;
    private readonly AppShutdown _shutdown;
    private readonly ILogger<MainViewModel> _logger;
    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current; // created on the UI thread
    private int _countRequest; // only the newest count query may update the menu

    public MainViewModel(
        INavigationService navigation, IReminderService reminders, ReminderChangeNotifier changes, AppShutdown shutdown, ILogger<MainViewModel> logger)
    {
        _navigation = navigation;
        _reminders = reminders;
        _shutdown = shutdown;
        _logger = logger;

        // Order follows the approved mockup. Import email stays as a menu entry until the dashboard has its own drop zone.
        MainItems =
        [
            new(PageId.Dashboard), new(PageId.DueToday), new(PageId.Upcoming), new(PageId.Overdue),
            new(PageId.AllReminders), new(PageId.Paid), new(PageId.Archive), new(PageId.Import),
        ];
        SettingsItems = [new(PageId.Settings)];
        _all = [.. MainItems, .. SettingsItems];

        _navigation.Navigated += (_, _) => OnNavigated();

        // Changes can come from any thread (an import runs off the UI thread); the update itself happens on the UI thread.
        changes.Changed += (_, _) =>
        {
            if (_uiContext is null || SynchronizationContext.Current == _uiContext)
                _ = RefreshCountsAsync();
            else
                _uiContext.Post(_ => _ = RefreshCountsAsync(), null);
        };
    }

    public IReadOnlyList<NavigationItemViewModel> MainItems { get; }
    public IReadOnlyList<NavigationItemViewModel> SettingsItems { get; }

    [ObservableProperty]
    private PageViewModel? _currentPage;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        _ = RefreshCountsAsync(); // the numbers fill in when ready; the first page does not wait for them
        await _navigation.NavigateToAsync(PageId.Dashboard, cancellationToken);
    }

    /// <summary>Re-reads the numbers beside Due Today, Upcoming and Overdue. A failure only leaves the old numbers; it never stops the app.</summary>
    private async Task RefreshCountsAsync()
    {
        var request = ++_countRequest;
        try
        {
            var counts = await _reminders.CountsAsync(_shutdown.Token);
            if (request != _countRequest)
                return; // a newer refresh is on its way

            foreach (var item in _all)
            {
                item.Count = item.Id switch
                {
                    PageId.DueToday => counts.DueToday,
                    PageId.Upcoming => counts.Upcoming,
                    PageId.Overdue => counts.Overdue,
                    _ => null,
                };
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Refreshing the menu counts failed.");
        }
    }

    [RelayCommand]
    private Task NavigateAsync(NavigationItemViewModel? item)
        => item is null ? Task.CompletedTask : _navigation.NavigateToAsync(item.Id);

    private void OnNavigated()
    {
        _ = RefreshCountsAsync(); // also picks up a change of day while the app stayed open
        CurrentPage = _navigation.Current;
        foreach (var item in _all)
            item.IsSelected = item.Id == _navigation.CurrentId;
    }
}
