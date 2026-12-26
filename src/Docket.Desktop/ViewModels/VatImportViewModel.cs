using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Entities;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Core.Vat;
using Docket.Desktop.Navigation;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>
/// The review screen after a VAT import: the period and the customers that still need a reminder. The person removes the ones they do not
/// want, sets a due date for each (or one date for all), chooses when to be reminded, and creates the reminders. Only code and name are shown.
/// </summary>
public sealed partial class VatImportViewModel : PageViewModel
{
    private readonly IVatService _vat;
    private readonly ISettingsService _settings;
    private readonly INavigationService _navigation;
    private readonly AppShutdown _shutdown;
    private readonly ILogger<VatImportViewModel> _logger;
    private string _period = string.Empty;

    public VatImportViewModel(IVatService vat, ISettingsService settings, INavigationService navigation, AppShutdown shutdown, ILogger<VatImportViewModel> logger)
    {
        _vat = vat;
        _settings = settings;
        _navigation = navigation;
        _shutdown = shutdown;
        _logger = logger;
        _selectedPreference = ReminderPreferenceOption.Recurring[0];
    }

    public override string Title => "VAT reminders";

    public override bool HasUnsavedWork => Rows.Count > 0 && !IsDone;

    public ObservableCollection<VatRowViewModel> Rows { get; } = [];

    /// <summary>The choices for when to be reminded. No custom date: one choice covers every reminder created here.</summary>
    public IReadOnlyList<ReminderPreferenceOption> Preferences => ReminderPreferenceOption.Recurring;

    [ObservableProperty]
    private ReminderPreferenceOption _selectedPreference;

    [ObservableProperty]
    private DateTime? _dateForAll;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _heading = "VAT reminders";

    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows))]
    [NotifyPropertyChangedFor(nameof(CanCreate))]
    private bool _isLoaded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCreate))]
    [NotifyPropertyChangedFor(nameof(HasRows))]
    private bool _isDone;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    public bool IsIdle => !IsBusy;

    /// <summary>A typed date must match the Windows short date format, so the screen shows an example in that format.</summary>
    public string DateHint => $"Type a date the way Windows writes it, for example {DateTime.Today.AddDays(14).ToString("d", System.Globalization.CultureInfo.CurrentCulture)}, then press Tab. Or pick it from the calendar.";
    public bool HasError => ErrorMessage.Length > 0;
    public bool HasRows => IsLoaded && !IsDone && Rows.Count > 0;
    public bool CanCreate => HasRows;

    public override async Task OnNavigatedToAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        try
        {
            var path = (await _settings.GetAsync(cancellationToken)).VatWorkbookPath;
            var preview = await _vat.ImportAsync(path ?? string.Empty, cancellationToken);
            _period = preview.Period;
            Heading = $"VAT period {preview.Period}";
            foreach (var customer in preview.NewCustomers)
                Rows.Add(new VatRowViewModel(customer));

            Summary = Describe(preview);
        }
        catch (VatWorkbookException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Importing the VAT workbook failed.");
            ErrorMessage = "The VAT workbook could not be imported. Details were written to the log.";
        }
        finally
        {
            IsLoaded = true;
            IsBusy = false;
            OnPropertyChanged(nameof(HasRows));
        }
    }

    private static string Describe(VatImportPreview preview)
    {
        var parts = new List<string>();
        parts.Add(preview.NewCustomers.Count switch
        {
            0 => "Every customer for this period already has a reminder. Nothing new to add.",
            1 => "1 customer needs a reminder.",
            _ => $"{preview.NewCustomers.Count} customers need a reminder.",
        });
        if (preview.AlreadyCreated > 0)
            parts.Add($"{preview.AlreadyCreated} already {(preview.AlreadyCreated == 1 ? "has one and was" : "have one and were")} skipped.");
        if (preview.IncompleteRows > 0)
            parts.Add($"{preview.IncompleteRows} row(s) without a code or name, or with a repeated code, were left out.");
        return string.Join(' ', parts);
    }

    [RelayCommand]
    private void Remove(VatRowViewModel? row)
    {
        if (row is null || IsDone)
            return;

        Rows.Remove(row);
        ErrorMessage = string.Empty;
        OnPropertyChanged(nameof(HasRows));
        OnPropertyChanged(nameof(CanCreate));
    }

    [RelayCommand]
    private void ApplyDateToAll()
    {
        if (DateForAll is not { } date)
        {
            ErrorMessage = "Choose the date to apply first.";
            return;
        }

        ErrorMessage = string.Empty;
        foreach (var row in Rows)
            row.DueDate = date.Date;
    }

    [RelayCommand]
    private async Task CreateAsync()
    {
        if (IsBusy || !CanCreate)
            return;

        var missing = Rows.Where(r => r.DueDate is null).ToList();
        if (missing.Count > 0)
        {
            ErrorMessage = missing.Count == 1
                ? $"Enter a due date for {missing[0].Display}, or remove it."
                : $"Enter a due date for the {missing.Count} customers without one, or remove them.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            var requests = Rows.Select(r => new VatReminderRequest(r.Code, r.Name, DateOnly.FromDateTime(r.DueDate!.Value))).ToList();
            var created = await _vat.CreateRemindersAsync(_period, requests, SelectedPreference.Value, _shutdown.Token);
            IsDone = true;
            Summary = created.Count switch
            {
                0 => "Nothing was created: every customer already had a reminder.",
                1 => "1 VAT reminder created.",
                _ => $"{created.Count} VAT reminders created.",
            };
            if (created.Count < requests.Count)
                Summary += $" {requests.Count - created.Count} already existed and were skipped.";
        }
        catch (InvalidReminderOperationException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (OperationCanceledException)
        {
            // The application is closing.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Creating VAT reminders failed.");
            ErrorMessage = "The reminders could not be created. Details were written to the log.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task ShowRemindersAsync() => _navigation.NavigateToAsync(PageId.AllReminders, _shutdown.Token);

    [RelayCommand]
    private Task BackAsync() => _navigation.NavigateToAsync(PageId.Settings, _shutdown.Token);
}
