using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Core.Settings;
using Docket.Desktop.Navigation;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>
/// Drop emails, then register them one at a time: each ready email gets a registration form (due date, reminder), and
/// saving it calls <see cref="IEmailImportService.CommitAsync"/>. Duplicates and failures are listed with their reason.
/// </summary>
public partial class ImportViewModel : PageViewModel
{
    private readonly IEmailImportService _import;
    private readonly ISettingsService _settings;
    private readonly TimeProvider _clock;
    private readonly INavigationService _navigation;
    private readonly ILogger<ImportViewModel> _logger;
    private readonly CancellationToken _shutdown;

    public ImportViewModel(IEmailImportService import, ISettingsService settings, TimeProvider clock, INavigationService navigation, AppShutdown shutdown, ILogger<ImportViewModel> logger)
    {
        _navigation = navigation;
        _import = import;
        _settings = settings;
        _clock = clock;
        _logger = logger;
        _shutdown = shutdown.Token;
    }

    public override string Title => "Import email";

    public ObservableCollection<ImportResultViewModel> Results { get; } = [];

    // Several operations can overlap (reading a drop while the person clicks Skip), so "busy" is a count, not a flag:
    // one operation finishing must not clear the busy state of another that is still running.
    private int _operations;

    public bool IsBusy => _operations > 0;

    private void BeginOperation()
    {
        _operations++;
        NotifyBusyChanged();
    }

    private void EndOperation()
    {
        _operations--;
        NotifyBusyChanged();
    }

    private void NotifyBusyChanged()
    {
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(ShowEmptyHint));
        OnPropertyChanged(nameof(CanAcceptDrop));
    }

    [ObservableProperty]
    private string _summary = string.Empty;

    /// <summary>The form for the email being registered now, or null when none is waiting.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAcceptDrop))]
    private RegistrationViewModel? _registration;

    public bool HasResults => Results.Count > 0;
    public bool ShowEmptyHint => !IsBusy && Results.Count == 0;

    /// <summary>False while a drop is being read or a registration is being saved; the view refuses further drops until it is done.</summary>
    public bool CanAcceptDrop => !IsBusy && !_maintenance && Registration is not { IsSaving: true };

    partial void OnRegistrationChanged(RegistrationViewModel? oldValue, RegistrationViewModel? newValue)
    {
        if (oldValue is not null)
            oldValue.PropertyChanged -= OnRegistrationPropertyChanged;
        if (newValue is not null)
            newValue.PropertyChanged += OnRegistrationPropertyChanged;
    }

    private void OnRegistrationPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RegistrationViewModel.IsSaving))
            OnPropertyChanged(nameof(CanAcceptDrop));
    }

    /// <summary>
    /// Called from the Drop event. The first thing it does is start <see cref="IEmailImportService.PrepareAsync"/>, which
    /// copies the bytes before its first await: the data object belongs to Outlook and is only valid during the drop.
    /// A drop that arrives while another is being read or saved is ignored. Emails still waiting for registration stay in
    /// the queue; the new ones are added behind them.
    /// </summary>
    public Task<bool> HandleDropAsync(DroppedData dropData)
        => HandleAsync(() => _import.PrepareAsync(dropData, _shutdown));

    /// <summary>The same as a drop, for .msg files chosen with the Import Email button.</summary>
    public Task<bool> HandleFilesAsync(IReadOnlyList<string> paths)
        => HandleAsync(() => _import.PrepareFilesAsync(paths, _shutdown));

    // `prepare` is called synchronously on the caller's thread: for a drop, the copy out of Outlook happens before its first await.
    // Returns false when the drop was refused (busy, saving, or the data is being deleted); true once it was handled.
    private async Task<bool> HandleAsync(Func<Task<IReadOnlyList<ImportItemResult>>> prepareItems)
    {
        if (!CanAcceptDrop)
            return false;

        BeginOperation();
        try
        {
            var prepare = prepareItems(); // synchronous part runs here, on the UI thread
            Summary = "Reading email…";

            IReadOnlyList<ImportItemResult> results;
            try
            {
                results = await prepare;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Import failed; {Waiting} email(s) were waiting for registration.", StagedItems().Count);
                results = [ImportItemResult.Failed("(dropped item)", new ImportFailure(ImportErrorKind.Unexpected,
                    "Something unexpected went wrong while importing. Details were written to the log."))];
            }

            AddResults(results);
            await StartNextRegistrationAsync();
        }
        catch (OperationCanceledException)
        {
            // The application is closing.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Reading the drop failed; {Waiting} email(s) were waiting for registration.", StagedItems().Count);
            AddResults([ImportItemResult.Failed("(dropped item)", new ImportFailure(ImportErrorKind.Unexpected,
                "Something unexpected went wrong while reading the dropped email. Details were written to the log."))]);
        }
        finally
        {
            EndOperation();
        }

        return true;
    }

    /// <summary>True while a drop is being read or a registration is being saved, so nothing may delete the staging folder.</summary>
    public bool IsWorking => IsBusy || Registration is { IsSaving: true };

    private bool _maintenance;

    /// <summary>Stops new drops while the stored data is being deleted. False if an import or save is running; pair with <see cref="EndMaintenance"/>.</summary>
    public bool TryBeginMaintenance()
    {
        if (IsWorking || _maintenance)
            return false;

        _maintenance = true;
        OnPropertyChanged(nameof(CanAcceptDrop));
        return true;
    }

    public void EndMaintenance()
    {
        _maintenance = false;
        OnPropertyChanged(nameof(CanAcceptDrop));
    }

    /// <summary>Emails read but not yet registered or skipped.</summary>
    public int WaitingCount => Results.Count(r => r.Outcome == ImportOutcome.Ready);

    [RelayCommand]
    private Task ClearAsync() => ClearQueueAsync();

    /// <summary>Abandons everything on the page and deletes the staged copies. Does nothing (returns false) while an import or save is running.</summary>
    public async Task<bool> ClearQueueAsync()
    {
        if (IsWorking)
            return false;

        // Everything still waiting is abandoned, so its staged copies go too.
        var waiting = StagedItems();
        Registration = null;
        Results.Clear();
        Summary = string.Empty;
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(ShowEmptyHint));
        await DiscardAsync(waiting);
        return true;
    }

    /// <summary>Shows the form for the first email that is ready and not yet dealt with, unless one is already showing.</summary>
    private async Task StartNextRegistrationAsync()
    {
        if (Registration is not null)
        {
            UpdateSummary();
            return;
        }

        var next = Results.FirstOrDefault(r => r.Outcome == ImportOutcome.Ready);
        if (next?.Result.Staged is not { } staged)
        {
            UpdateSummary();
            return;
        }

        var preference = ReminderPreference.OnDueDate;
        try
        {
            preference = (await _settings.GetAsync(_shutdown)).DefaultReminderPreference;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The form still works with the built-in default; do not strand the staged email over a settings read.
            _logger.LogWarning(ex, "Reading the default reminder preference failed; using \"on the due date\".");
        }

        // Another operation may have shown a form while the settings were being read.
        if (Registration is not null)
        {
            UpdateSummary();
            return;
        }

        var form = new RegistrationViewModel(staged, staged.Email.SenderName, preference, _import, _clock, _logger, _shutdown);
        form.Finished += OnRegistrationFinished;
        Registration = form;
        UpdateSummary();
    }

    // async void is the event-handler shape; everything inside is guarded so nothing can escape unobserved.
    private async void OnRegistrationFinished(object? sender, RegistrationOutcome outcome)
    {
        if (sender is not RegistrationViewModel form)
            return;

        var returnToDashboard = false;
        BeginOperation(); // no drop may start while this moves on
        try
        {
            form.Finished -= OnRegistrationFinished;
            Registration = null;

            var item = Results.FirstOrDefault(r => ReferenceEquals(r.Result.Staged, form.Staged));
            switch (outcome)
            {
                case RegistrationOutcome.Saved:
                    item?.MarkRegistered();
                    break;
                case RegistrationOutcome.Duplicate:
                    item?.MarkDuplicate(form.DuplicateMessage ?? "Already registered.");
                    await DiscardAsync([form.Staged]);
                    break;
                default:
                    item?.MarkSkipped(); // before the discard, so nothing can pick the email up again
                    await DiscardAsync([form.Staged]);
                    break;
            }

            await StartNextRegistrationAsync();
            returnToDashboard = ShouldReturnToDashboard();
        }
        catch (OperationCanceledException)
        {
            // The application is closing.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Moving on after registration of import {ImportId} failed.", form.Staged.Id);
            UpdateSummary();
        }
        finally
        {
            EndOperation();
        }

        if (returnToDashboard)
        {
            try
            {
                await _navigation.NavigateToAsync(PageId.Dashboard, _shutdown);
            }
            catch (OperationCanceledException)
            {
                // The application is closing.
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Returning to the dashboard after the last registration failed.");
            }
        }
    }

    // When the last waiting email has been dealt with and nothing needs reading (no duplicate or failure to show), the work is done.
    private bool ShouldReturnToDashboard()
        => Registration is null
           && Results.All(r => r.Outcome is ImportOutcome.Registered or ImportOutcome.Skipped)
           && Results.Any(r => r.Outcome == ImportOutcome.Registered)
           && _navigation.Current == this;

    private void UpdateSummary()
    {
        var waiting = Results.Count(r => r.Outcome == ImportOutcome.Ready);
        var registered = Results.Count(r => r.Outcome == ImportOutcome.Registered);
        Summary = (waiting, registered) switch
        {
            (0, 0) when Results.Count == 0 => string.Empty,
            (0, 0) => "Nothing to register.",
            (0, 1) => "1 reminder registered.",
            (0, _) => $"{registered} reminders registered.",
            (1, _) => "Register this email below.",
            _ => $"{waiting} emails to register. Register them one at a time below.",
        };
    }

    /// <summary>Emails that are still waiting in the staging folder: ready, and not yet registered or skipped.</summary>
    private List<StagedEmail> StagedItems()
        => Results.Where(r => r.Outcome == ImportOutcome.Ready).Select(r => r.Result.Staged).OfType<StagedEmail>().ToList();

    private async Task DiscardAsync(IEnumerable<StagedEmail> staged)
    {
        foreach (var item in staged)
        {
            try
            {
                await _import.DiscardAsync(item, _shutdown);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Discarding staged import {ImportId} failed.", item.Id);
            }
        }
    }

    /// <summary>Drops the entries that are finished (registered, skipped, duplicate, failed), keeps the ones still waiting, and adds the new ones behind them.</summary>
    private void AddResults(IReadOnlyList<ImportItemResult> results)
    {
        foreach (var finished in Results.Where(r => r.Outcome != ImportOutcome.Ready).ToList())
            Results.Remove(finished);

        foreach (var result in results)
            Results.Add(new ImportResultViewModel(result));

        UpdateSummary();
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(ShowEmptyHint));
    }
}
