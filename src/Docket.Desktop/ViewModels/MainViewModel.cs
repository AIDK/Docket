using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Reminders;
using Docket.Desktop.Navigation;
using Docket.Desktop.Notifications;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly INavigationService _navigation;
    private readonly List<NavigationItemViewModel> _all;
    private readonly IReminderService _reminders;
    private readonly AppShutdown _shutdown;
    private readonly IAppLifecycle _lifecycle;
    private readonly IGuideOpener _guide;
    private readonly IUserMessageService _messages;
    private readonly ILogger<MainViewModel> _logger;
    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current; // created on the UI thread
    private readonly TimeProvider _clock;
    private ITimer? _midnightTimer;
    private bool _disposed;
    private int _countRequest; // only the newest count query may update the menu

    public MainViewModel(
        INavigationService navigation, IReminderService reminders, ReminderChangeNotifier changes, AppShutdown shutdown, TimeProvider clock,
        NotificationChannelStatus notifications, IAppLifecycle lifecycle, IGuideOpener guide, IUserMessageService messages, ILogger<MainViewModel> logger)
    {
        _guide = guide;
        _messages = messages;
        Notifications = notifications;
        _lifecycle = lifecycle;
        _navigation = navigation;
        _reminders = reminders;
        _shutdown = shutdown;
        _clock = clock;
        _logger = logger;

        // Order follows the approved mockup. Importing is done from the dashboard or by dropping an email anywhere in the window; the Import page is only shown after that.
        MainItems =
        [
            new(PageId.Dashboard), new(PageId.DueToday), new(PageId.Upcoming), new(PageId.Overdue),
            new(PageId.AllReminders), new(PageId.Paid), new(PageId.Archive),
        ];
        SettingsItems = [new(PageId.Settings)];
        _all = [.. MainItems, .. SettingsItems];

        _navigation.Navigated += (_, _) => OnNavigated();

        // Changes can come from any thread (an import runs off the UI thread); the update itself happens on the UI thread.
        changes.Changed += (_, _) =>
        {
            RunOnUiThread(() =>
            {
                _ = RefreshCountsAsync();
                _ = RefreshCurrentPageAsync();
            });
        };
    }

    /// <summary>Whether Windows will show Docket's notifications, for the line at the bottom of the menu.</summary>
    public NotificationChannelStatus Notifications { get; }

    public IReadOnlyList<NavigationItemViewModel> MainItems { get; }
    public IReadOnlyList<NavigationItemViewModel> SettingsItems { get; }

    /// <summary>The How To entry above Settings. It opens the guide in the browser; it is not a page.</summary>
    public ActionItemViewModel HowToItem { get; } = new("How To", "IconHelp");

    [ObservableProperty]
    private PageViewModel? _currentPage;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        _ = RefreshCountsAsync(); // the numbers fill in when ready; the first page does not wait for them
        ScheduleMidnightRefresh();
        await _navigation.NavigateToAsync(PageId.Dashboard, cancellationToken);
    }

    // Due Today and Overdue depend on the date, so the numbers are re-read just after local midnight even if nothing was clicked.
    private void ScheduleMidnightRefresh()
    {
        if (_disposed)
            return;

        var now = TimeZoneInfo.ConvertTime(_clock.GetUtcNow(), _clock.LocalTimeZone);
        var nextMidnight = new DateTimeOffset(now.Date.AddDays(1), _clock.LocalTimeZone.GetUtcOffset(now.Date.AddDays(1)));
        var wait = nextMidnight - now + TimeSpan.FromSeconds(1);
        _midnightTimer?.Dispose();
        _midnightTimer = _clock.CreateTimer(_ => RunOnUiThread(() =>
        {
            if (_disposed)
                return;

            _ = RefreshCountsAsync();
            ScheduleMidnightRefresh();
        }), null, wait, Timeout.InfiniteTimeSpan);
    }

    private void RunOnUiThread(Action action)
    {
        if (_uiContext is null)
            action();
        else
            _uiContext.Post(_ => action(), null);
    }

    public void Dispose()
    {
        _disposed = true;
        _midnightTimer?.Dispose();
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

    // The page that is open may summarise reminders (the dashboard); it reloads itself. A failure is logged and never stops the app.
    private async Task RefreshCurrentPageAsync()
    {
        try
        {
            if (CurrentPage is { } page)
                await page.OnRemindersChangedAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Refreshing the current page after a change failed.");
        }
    }

    [RelayCommand]
    private async Task OpenGuideAsync()
    {
        var problem = await _guide.OpenAsync();
        if (problem is not null)
            _messages.ShowProblem("How To", problem);
    }

    [RelayCommand]
    private void MinimiseToTray() => _lifecycle.MinimiseToTray();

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
