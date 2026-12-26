using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Core.Reminders;
using Docket.Desktop.Navigation;
using Docket.Desktop.Notifications;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>
/// The overview: counts, the drop zone, the next payments, a month calendar and recent activity. Everything is derived from
/// the open (pending) reminders and the activity timestamps; nothing is stored for the dashboard itself.
/// </summary>
public partial class DashboardViewModel : PageViewModel
{
    private const int ActivityCount = 6;

    private readonly ReminderPageServices _services;
    private readonly DashboardFilterState _filterState;
    private ReminderKindFilter _kindFilter;
    private readonly INavigationService _navigation;
    private readonly EmailDropService _drop;
    private readonly ILogger<DashboardViewModel> _logger;
    private IReadOnlyList<PaymentReminder> _open = [];
    private DateOnly _today;
    private int _loadCounter;

    public DashboardViewModel(ReminderPageServices services, INavigationService navigation, EmailDropService drop, NotificationChannelStatus notifications, string userInitials, DashboardFilterState filterState)
    {
        _filterState = filterState;
        _kindFilter = filterState.Kind;
        _services = services;
        _navigation = navigation;
        _drop = drop;
        Notifications = notifications;
        _logger = services.LoggerFactory.CreateLogger<DashboardViewModel>();
        UserInitials = userInitials;
        _today = CurrentToday();
        _shownMonth = new DateOnly(_today.Year, _today.Month, 1);
    }

    public override string Title => "Dashboard";
    public string Subtitle => "Keep track of your upcoming payments";

    /// <summary>Letters for the round badge; empty hides it.</summary>
    public string UserInitials { get; }
    public bool HasInitials => UserInitials.Length > 0;

    public ObservableCollection<ReminderRowViewModel> Rows { get; } = [];
    public ObservableCollection<CalendarDayViewModel> Days { get; } = [];
    public ObservableCollection<ActivityRowViewModel> Activity { get; } = [];

    public IReadOnlyList<string> WeekdayHeaders { get; } = BuildWeekdayHeaders();

    [ObservableProperty] private int _dueTodayCount;
    [ObservableProperty] private int _upcomingCount;
    [ObservableProperty] private int _overdueCount;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthTitle))]
    private DateOnly _shownMonth;

    /// <summary>The day picked on the calendar; the table then lists only payments due that day.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedDay))]
    [NotifyPropertyChangedFor(nameof(TableTitle))]
    private DateOnly? _selectedDay;

    [ObservableProperty]
    private bool _tipVisible = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string _importMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TableEmptyText))]
    [NotifyPropertyChangedFor(nameof(TableIsEmpty))]
    private bool _isLoaded;

    /// <summary>Drives the warning banner shown when Windows blocks (or may hide) Docket's notices.</summary>
    public NotificationChannelStatus Notifications { get; }

    /// <summary>Shown when emails from an import are still on the Import page, since that page has no menu entry.</summary>
    public bool HasPendingImport => _drop.WaitingCount > 0;
    public string PendingImportText => _drop.WaitingCount switch
    {
        0 => string.Empty,
        1 => "1 email is waiting for its due date.",
        var n => $"{n} emails are waiting for their due dates.",
    };

    [RelayCommand]
    private Task ContinueImportAsync() => _drop.ShowImportPageAsync();

    public bool HasError => ErrorMessage.Length > 0;
    public bool HasMessage => ImportMessage.Length > 0;
    public bool HasSelectedDay => SelectedDay is not null;
    public bool TableIsEmpty => IsLoaded && Rows.Count == 0;
    public string MonthTitle => ShownMonth.ToString("MMMM yyyy", CultureInfo.CurrentCulture);

    public string TableTitle => SelectedDay is { } day ? $"Due on {ReminderText.Date(day)}" : "Upcoming Payments";

    public string TableEmptyText
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SearchText))
                return "No payments match your search.";
            if (_kindFilter != ReminderKindFilter.None)
                return "No reminders of this kind to show.";
            return SelectedDay is not null ? "Nothing is due on this day." : "No payments to show. Drag an Outlook email onto this window to add one.";
        }
    }

    partial void OnSearchTextChanged(string value) => RebuildTable();

    partial void OnSelectedDayChanged(DateOnly? value)
    {
        RebuildTable();
        RebuildCalendar();
    }

    partial void OnShownMonthChanged(DateOnly value) => RebuildCalendar();

    public override Task OnNavigatedToAsync(CancellationToken cancellationToken) => LoadAsync(cancellationToken);

    public override Task OnRemindersChangedAsync() => LoadAsync(CancellationToken.None);

    private DateOnly CurrentToday()
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_services.Clock.GetUtcNow(), _services.Clock.LocalTimeZone).DateTime);

    private async Task LoadAsync(CancellationToken navigation)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(navigation, _services.Shutdown.Token);
        var cancellationToken = linked.Token;
        var request = ++_loadCounter;
        try
        {
            var reminders = await _services.Reminders.ListAsync(ReminderView.All, cancellationToken);
            var activity = await _services.Reminders.RecentActivityAsync(ActivityCount, cancellationToken);
            if (request != _loadCounter)
                return; // a newer load is the current one

            _today = CurrentToday();
            _open = [.. reminders.Where(r => r.Status == ReminderStatus.Pending)];
            DueTodayCount = _open.Count(r => ReminderRules.StatusOf(r, _today) == EffectiveStatus.DueToday);
            UpcomingCount = _open.Count(r => ReminderRules.StatusOf(r, _today) == EffectiveStatus.Pending);
            OverdueCount = _open.Count(r => ReminderRules.StatusOf(r, _today) == EffectiveStatus.Overdue);

            var nowLocal = TimeZoneInfo.ConvertTime(_services.Clock.GetUtcNow(), _services.Clock.LocalTimeZone).DateTime;
            Activity.Clear();
            foreach (var item in activity)
                Activity.Add(new ActivityRowViewModel(item, nowLocal));

            ErrorMessage = string.Empty;
            OnPropertyChanged(nameof(HasPendingImport));
            OnPropertyChanged(nameof(PendingImportText));
            RebuildTable();
            RebuildCalendar();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Loading the dashboard failed.");
            if (request == _loadCounter)
                ErrorMessage = "The dashboard could not be loaded. Details were written to the log.";
        }
        finally
        {
            if (request == _loadCounter && !cancellationToken.IsCancellationRequested)
                IsLoaded = true;
        }
    }

    // Soonest due first (the list order); overdue items come first because they are the oldest dates.
    private void RebuildTable()
    {
        var shown = _open
            .Where(r => SelectedDay is not { } day || r.DueDate == day)
            .Where(r => ReminderKinds.Matches(r, _kindFilter))
            .Where(r => ReminderSearch.Matches(r, SearchText))
            .Select(r => new ReminderRowViewModel(r, _today));
        ReconcileRows([.. shown]);
        OnPropertyChanged(nameof(TableIsEmpty));
        OnPropertyChanged(nameof(TableEmptyText));
    }

    // Updates the table in place instead of clearing it, so the scroll position survives a refresh.
    private void ReconcileRows(IReadOnlyList<ReminderRowViewModel> wanted)
    {
        var ids = wanted.Select(r => r.Id).ToHashSet();
        for (var i = Rows.Count - 1; i >= 0; i--)
            if (!ids.Contains(Rows[i].Id))
                Rows.RemoveAt(i);

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < Rows.Count && Rows[i].Id == wanted[i].Id)
            {
                if (Rows[i].Signature != wanted[i].Signature)
                    Rows[i] = wanted[i]; // an unchanged row keeps its instance, so the selection survives
            }
            else
            {
                var existing = -1;
                for (var j = i + 1; j < Rows.Count && existing < 0; j++)
                    if (Rows[j].Id == wanted[i].Id)
                        existing = j;
                if (existing >= 0)
                    Rows.RemoveAt(existing);
                Rows.Insert(i, wanted[i]);
            }
        }

        while (Rows.Count > wanted.Count)
            Rows.RemoveAt(Rows.Count - 1);
    }

    private void RebuildCalendar()
    {
        var byDay = _open.GroupBy(r => r.DueDate).ToDictionary(g => g.Key, g => g.ToList());
        Days.Clear();
        foreach (var date in MonthGrid.Build(ShownMonth.Year, ShownMonth.Month))
        {
            byDay.TryGetValue(date, out var due);
            EffectiveStatus? marker = due is null ? null : due.Select(r => ReminderRules.StatusOf(r, _today)).Min(Urgency) switch
            {
                0 => EffectiveStatus.Overdue,
                1 => EffectiveStatus.DueToday,
                _ => EffectiveStatus.Pending,
            };
            Days.Add(new CalendarDayViewModel(date, date.Month == ShownMonth.Month, date == _today, date == SelectedDay, marker, due?.Count ?? 0));
        }
    }

    private static int Urgency(EffectiveStatus status) => status switch
    {
        EffectiveStatus.Overdue => 0,
        EffectiveStatus.DueToday => 1,
        _ => 2,
    };

    private static IReadOnlyList<string> BuildWeekdayHeaders()
    {
        var names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames; // Sunday first
        return [.. Enumerable.Range(1, 7).Select(i => names[i % 7][..Math.Min(2, names[i % 7].Length)])];
    }

    [RelayCommand]
    private void PreviousMonth() => ShownMonth = ShownMonth.AddMonths(-1);

    [RelayCommand]
    private void NextMonth() => ShownMonth = ShownMonth.AddMonths(1);

    /// <summary>Clicking the selected day again clears the filter.</summary>
    [RelayCommand]
    private void SelectDay(CalendarDayViewModel? day)
    {
        if (day is null)
            return;

        SelectedDay = SelectedDay == day.Date ? null : day.Date;
        if (!day.InMonth)
            ShownMonth = new DateOnly(day.Date.Year, day.Date.Month, 1);
    }

    // "on" / "off" because the button style reads them from the button's Tag with a plain trigger.
    public string VatFilter => _kindFilter == ReminderKindFilter.Vat ? "on" : "off";
    public string RecurringFilter => _kindFilter == ReminderKindFilter.Recurring ? "on" : "off";
    public string StandardFilter => _kindFilter == ReminderKindFilter.Standard ? "on" : "off";

    /// <summary>One filter at a time: another button switches to it, the active one clears the filter. The choice is kept for the session.</summary>
    [RelayCommand]
    private void ToggleKind(string? kind)
    {
        if (!Enum.TryParse<ReminderKindFilter>(kind, out var clicked))
            return;

        _kindFilter = ReminderKinds.Toggle(_kindFilter, clicked);
        _filterState.Kind = _kindFilter;
        OnPropertyChanged(nameof(VatFilter));
        OnPropertyChanged(nameof(RecurringFilter));
        OnPropertyChanged(nameof(StandardFilter));
        RebuildTable();
    }

    private bool _vatBusy;

    /// <summary>Moves a VAT row to its next status. The last step asks for confirmation and archives the reminder.</summary>
    [RelayCommand]
    private async Task AdvanceVatAsync(ReminderRowViewModel? row)
    {
        if (row is null || !row.IsVat || _vatBusy)
            return;

        if (Core.Vat.VatTitle.NextStatus(row.VatStatus) is not { } next)
            return;

        _vatBusy = true;
        try
        {
            if (next == VatStatus.VatCaptured
                && !_services.Confirmation.Confirm(ReminderText.VatCapturedTitle, ReminderText.VatCapturedMessage, ReminderText.VatCapturedConfirmLabel))
                return;

            await _services.Reminders.SetVatStatusAsync(row.Id, next, _services.Shutdown.Token);
            ErrorMessage = string.Empty;
            await LoadAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Setting VAT status {Status} on reminder {ReminderId} from the dashboard failed.", next, row.Id);
            await LoadAsync(CancellationToken.None); // a successful reload clears the message, so set it afterwards
            ErrorMessage = "The status could not be changed. Details were written to the log.";
        }
        finally
        {
            _vatBusy = false;
        }
    }

    [RelayCommand]
    private void ClearDay() => SelectedDay = null;

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    [RelayCommand]
    private void DismissTip() => TipVisible = false;

    /// <summary>Opens a row of the table in the list that holds it (Overdue, Due Today or Upcoming), showing its detail.</summary>
    /// <summary>Opens the form for a new recurring reminder, on the All Reminders page where the same button lives.</summary>
    [RelayCommand]
    private async Task NewRecurringAsync()
    {
        try
        {
            await _navigation.NavigateToAsync(PageId.AllReminders);
            if (_navigation.Current is ReminderListViewModel list)
                await list.StartNewRecurringAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Opening the new recurring reminder form from the dashboard failed.");
        }
    }

    /// <summary>Starts the VAT import with the workbook saved in Settings. The review screen says so, with a way to Settings, when none is chosen.</summary>
    [RelayCommand]
    private async Task ImportVatAsync()
    {
        try
        {
            await _navigation.NavigateToAsync(PageId.VatImport, _services.Shutdown.Token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Opening the VAT import from the dashboard failed.");
        }
    }

    [RelayCommand]
    private async Task OpenRowAsync(ReminderRowViewModel? row)
    {
        if (row is null)
            return;

        try
        {
            var page = row.StatusKind switch
            {
                EffectiveStatus.Overdue => PageId.Overdue,
                EffectiveStatus.DueToday => PageId.DueToday,
                _ => PageId.Upcoming,
            };
            await _navigation.NavigateToAsync(page);
            if (_navigation.Current is ReminderListViewModel list)
                await list.OpenReminderAsync(row.Id);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Opening reminder {ReminderId} from the dashboard failed.", row.Id);
            ErrorMessage = "The reminder could not be opened. Details were written to the log.";
        }
    }

    [RelayCommand]
    private Task ShowDueTodayAsync() => _navigation.NavigateToAsync(PageId.DueToday);

    [RelayCommand]
    private Task ShowUpcomingAsync() => _navigation.NavigateToAsync(PageId.Upcoming);

    [RelayCommand]
    private Task ShowOverdueAsync() => _navigation.NavigateToAsync(PageId.Overdue);

    [RelayCommand]
    private Task ShowAllAsync() => _navigation.NavigateToAsync(PageId.AllReminders);

    /// <summary>Whether the window will take a drop right now (false while an earlier one is being read or saved).</summary>
    public bool CanAcceptDrop => _drop.CanAcceptDrop;

    /// <summary>Called by the view with the .msg files chosen in the file dialog.</summary>
    public async Task ImportFilesAsync(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0 || !_drop.CanAcceptDrop)
            return;

        ImportMessage = string.Empty;
        if (!await _drop.ImportFilesAsync(paths))
            ImportMessage = "The file could not be imported. Details were written to the log.";
    }
}
