using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Entities;
using Docket.Core.Reminders;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>A list of reminders (Due Today, Upcoming, Overdue, All, Paid or Archive). Opening a row shows its detail in place of the list.</summary>
public partial class ReminderListViewModel : PageViewModel
{
    private readonly ReminderView _view;
    private readonly ReminderPageServices _services;
    private readonly ILogger<ReminderListViewModel> _logger;
    private IReadOnlyList<ReminderRowViewModel> _selection = [];
    private int _loadCounter; // only the newest load may fill the list
    private bool _isWorking; // a double-click must not run the same action twice
    private IReadOnlyList<PaymentReminder> _loaded = [];
    private DateOnly _today;
    private bool _reloadPending;

    public ReminderListViewModel(ReminderView view, string title, string subtitle, string emptyText, ReminderPageServices services)
    {
        _view = view;
        Title = title;
        Subtitle = subtitle;
        EmptyText = emptyText;
        _services = services;
        _logger = services.LoggerFactory.CreateLogger<ReminderListViewModel>();
    }

    public override string Title { get; }

    public override bool HasUnsavedWork => Detail is not null || Creator is not null;
    public string Subtitle { get; }
    public string EmptyText { get; }

    public ObservableCollection<ReminderRowViewModel> Items { get; } = [];

    /// <summary>The orderings offered in the Sort box. "Default" is the order of the page itself (soonest due first).</summary>
    public IReadOnlyList<SortOption> SortOptions { get; } =
    [
        new(ReminderSortKey.Default, "Default order"),
        new(ReminderSortKey.DueDate, "Due date"),
        new(ReminderSortKey.ReceivedDate, "Received date"),
        new(ReminderSortKey.Supplier, "Supplier"),
        new(ReminderSortKey.Subject, "Email subject"),
    ];

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseDirection))]
    private SortOption _selectedSort = new(ReminderSortKey.Default, "Default order");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DirectionLabel))]
    private bool _sortDescending;

    public bool CanChooseDirection => SelectedSort.Key != ReminderSortKey.Default;
    public string DirectionLabel => SortDescending ? "\u2193 Descending" : "\u2191 Ascending";

    /// <summary>Shows only VAT reminders.</summary>
    [ObservableProperty]
    private bool _vatOnly;

    partial void OnVatOnlyChanged(bool value) => ApplyFilter();

    partial void OnSearchTextChanged(string value) => ApplyFilter();
    partial void OnSelectedSortChanged(SortOption value) => ApplyFilter();
    partial void OnSortDescendingChanged(bool value) => ApplyFilter();

    [RelayCommand]
    private void ToggleDirection() => SortDescending = !SortDescending;

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    /// <summary>Text shown when the table is empty: a search that found nothing reads differently from an empty list.</summary>
    public string EmptyDisplayText => _loaded.Count > 0 ? (VatOnly ? "No VAT reminders match." : "No reminders match your search.") : EmptyText;

    private void ApplyFilter()
    {
        var shown = ReminderSorter.Sort(_loaded.Where(r => (!VatOnly || r.IsVat) && ReminderSearch.Matches(r, SearchText)), r => r, SelectedSort.Key, SortDescending);
        Items.Clear();
        foreach (var reminder in shown)
            Items.Add(new ReminderRowViewModel(reminder, _today));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyDisplayText));
    }

    /// <summary>Archived reminders cannot be archived again.</summary>
    public bool CanArchive => _view != ReminderView.Archive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyPropertyChangedFor(nameof(CountText))]
    private bool _isLoaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListVisible))]
    private ReminderDetailViewModel? _detail;

    /// <summary>The "new recurring reminder" screen, shown in place of the list while it is open.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListVisible))]
    private RecurringCreateViewModel? _creator;

    public bool IsListVisible => Detail is null && Creator is null;

    /// <summary>Paid and Archive hold finished reminders; a new one is added from the working lists.</summary>
    public bool CanCreate => _view is not (ReminderView.Paid or ReminderView.Archive);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string _message = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private string _errorMessage = string.Empty;

    public bool HasMessage => Message.Length > 0;
    public bool HasError => ErrorMessage.Length > 0;
    public bool IsEmpty => IsLoaded && !HasError && Items.Count == 0;

    public string CountText => Items.Count switch
    {
        0 => string.Empty,
        _ when Items.Count != _loaded.Count => $"{Items.Count} of {_loaded.Count} reminders · Double-click a row to open it",
        1 => "1 reminder · Double-click a row to open it",
        _ => $"{Items.Count} reminders · Double-click a row to open it",
    };

    public override Task OnNavigatedToAsync(CancellationToken cancellationToken) => LoadAsync(cancellationToken);

    // Something changed elsewhere (an import, a toast button). Not while a reminder is open (the list reloads when it closes) or rows are selected (a reload would clear the selection).
    public override Task OnRemindersChangedAsync()
    {
        if (Detail is null && Creator is null && !_isWorking && _selection.Count == 0)
            return LoadAsync();

        _reloadPending = true; // done as soon as the selection is cleared (a closed reminder reloads the list itself)
        return Task.CompletedTask;
    }

    /// <summary>Called by the view when the selection in the table changes (a view-only concern: DataGrid.SelectedItems cannot be bound).</summary>
    public void SetSelection(IReadOnlyList<ReminderRowViewModel> rows)
    {
        _selection = rows;
        if (rows.Count == 0 && _reloadPending && Detail is null && Creator is null && !_isWorking)
            _ = LoadAsync();
        ArchiveSelectedCommand.NotifyCanExecuteChanged();
        OpenSelectedCommand.NotifyCanExecuteChanged();
    }

    private async Task LoadAsync(CancellationToken navigation = default)
    {
        // Stops with the application, or earlier when a newer navigation supersedes this one.
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(navigation, _services.Shutdown.Token);
        var cancellationToken = linked.Token;
        var request = ++_loadCounter;
        _reloadPending = false;
        try
        {
            var reminders = await _services.Reminders.ListAsync(_view, cancellationToken);
            if (request != _loadCounter)
                return; // a newer load started meanwhile; its result is the current one
            _today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_services.Clock.GetUtcNow(), _services.Clock.LocalTimeZone).DateTime);
            _loaded = reminders;
            ApplyFilter();
            ErrorMessage = string.Empty;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Loading the {View} list failed.", _view);
            if (request != _loadCounter)
                return; // a newer load owns the screen now
            ErrorMessage = "The reminders could not be loaded. Details were written to the log.";
        }
        finally
        {
            // A cancelled load has shown nothing, so it must not make the page claim the list is empty.
            if (request == _loadCounter && !cancellationToken.IsCancellationRequested)
            {
                IsLoaded = true;
                OnPropertyChanged(nameof(CountText));
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    [RelayCommand]
    private Task OpenAsync(ReminderRowViewModel? row) => row is null ? Task.CompletedTask : OpenDetailAsync(row.Id);

    [RelayCommand(CanExecute = nameof(CanOpenSelected))]
    private Task OpenSelectedAsync() => OpenDetailAsync(_selection[0].Id);

    private bool CanOpenSelected() => _selection.Count == 1;

    [RelayCommand(CanExecute = nameof(CanArchiveSelected))]
    private async Task ArchiveSelectedAsync()
    {
        if (_isWorking)
            return;

        if (_selection.Any(r => r.IsRecurring) && !_services.Confirmation.Confirm(
                "Stop repeating",
                "One or more of the selected reminders repeats. Archiving stops it repeating and reminding you; you can restore it from the Archive. Do you want to archive them?",
                "Archive"))
            return;

        _isWorking = true;
        Message = string.Empty;
        var ids = _selection.Select(r => r.Id).ToList();
        try
        {
            var count = await _services.Reminders.ArchiveAsync(ids, _services.Shutdown.Token);
            Message = count == 1 ? "1 reminder archived." : $"{count} reminders archived.";
            ErrorMessage = string.Empty;
        }
        catch (OperationCanceledException)
        {
            // The application is closing.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Archiving {Count} reminder(s) failed.", ids.Count);
            ErrorMessage = "The reminders could not be archived. Details were written to the log.";
        }
        finally
        {
            _isWorking = false;
        }

        await LoadAsync();
    }

    private bool CanArchiveSelected() => CanArchive && _selection.Count > 0;

    /// <summary>Opens the new recurring reminder form (used when another page, such as the dashboard, sends the person here).</summary>
    public Task StartNewRecurringAsync() => NewRecurringAsync();

    [RelayCommand]
    private async Task NewRecurringAsync()
    {
        if (_isWorking || Detail is not null || Creator is not null)
            return;

        _isWorking = true;
        try
        {
            var settings = await _services.Settings.GetAsync(_services.Shutdown.Token);
            var creator = new RecurringCreateViewModel(_services, settings.DefaultReminderPreference);
            creator.Closed += OnCreatorClosed;
            Message = string.Empty;
            ErrorMessage = string.Empty;
            Creator = creator;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Opening the new recurring reminder screen failed.");
            ErrorMessage = "The form could not be opened. Details were written to the log.";
        }
        finally
        {
            _isWorking = false;
        }
    }

    // async void is the event-handler shape; LoadAsync catches its own errors.
    private async void OnCreatorClosed(object? sender, Guid? savedId)
    {
        if (sender is RecurringCreateViewModel creator)
            creator.Closed -= OnCreatorClosed;

        Creator = null;
        Message = savedId is null ? string.Empty : "Recurring reminder saved.";
        try
        {
            await LoadAsync();
        }
        catch (OperationCanceledException)
        {
            // The application is closing.
        }
    }

    /// <summary>Shows the detail of one reminder (used when another page, such as the dashboard, sends the person here).</summary>
    public Task OpenReminderAsync(Guid id) => OpenDetailAsync(id);

    /// <summary>True while the detail of this reminder is on screen.</summary>
    public bool IsShowing(Guid id) => Detail?.ReminderId == id;

    /// <summary>
    /// Shows a reminder even if the list has another detail or the recurring form open. The caller has already asked the person, because the open
    /// screen is dropped without saving. The new reminder is loaded first and the old screen is dropped only once it is ready, so a reminder that
    /// no longer exists leaves what was open untouched. Returns false when nothing changed (the list is busy, or the reminder could not be opened).
    /// </summary>
    public async Task<bool> ReplaceWithReminderAsync(Guid id)
    {
        if (IsBusy)
        {
            Message = "Docket was busy. Click the notification again to open the reminder.";
            return false;
        }

        var reloadAfter = false;
        _isWorking = true;
        ErrorMessage = string.Empty;
        try
        {
            var detail = new ReminderDetailViewModel(id, _services);
            if (!await detail.LoadAsync())
            {
                Message = "That reminder no longer exists.";
                reloadAfter = Detail is null && Creator is null; // drop its stale row, as OpenDetailAsync does (after _isWorking is cleared)
                return false;
            }

            if (Detail is { } old)
            {
                old.Closed -= OnDetailClosed;
                Detail = null;
            }

            if (Creator is { } creator)
            {
                creator.Closed -= OnCreatorClosed;
                Creator = null;
            }

            detail.Closed += OnDetailClosed;
            Message = string.Empty;
            Detail = detail;
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Opening reminder {ReminderId} failed.", id);
            ErrorMessage = "The reminder could not be opened. Details were written to the log.";
            return false;
        }
        finally
        {
            _isWorking = false;
            if (reloadAfter)
                await LoadAsync();
        }
    }

    /// <summary>True while the list is loading or a reminder or form on it is saving, so a screen must not be swapped out from under it.</summary>
    public bool IsBusy => _isWorking || Detail is { IsIdle: false } || Creator is { IsBusy: true };

    private async Task OpenDetailAsync(Guid id)
    {
        if (_isWorking || Detail is not null || Creator is not null)
            return;

        _isWorking = true;
        ErrorMessage = string.Empty;
        try
        {
            var detail = new ReminderDetailViewModel(id, _services);
            if (!await detail.LoadAsync())
            {
                Message = "That reminder no longer exists.";
                await LoadAsync();
                return;
            }

            detail.Closed += OnDetailClosed;
            Message = string.Empty;
            Detail = detail;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Opening reminder {ReminderId} failed.", id);
            ErrorMessage = "The reminder could not be opened. Details were written to the log.";
        }
        finally
        {
            _isWorking = false;
        }
    }

    // async void is the event-handler shape; LoadAsync catches its own errors.
    private async void OnDetailClosed(object? sender, string? message)
    {
        if (sender is ReminderDetailViewModel detail)
            detail.Closed -= OnDetailClosed;

        Detail = null;
        Message = message ?? string.Empty;
        try
        {
            await LoadAsync();
        }
        catch (OperationCanceledException)
        {
            // The application is closing.
        }
    }
}
