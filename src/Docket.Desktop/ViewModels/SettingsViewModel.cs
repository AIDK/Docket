using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Settings;
using Docket.Core.Startup;
using Docket.Core.Storage;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

public partial class SettingsViewModel : PageViewModel
{
    private readonly ISettingsService _settingsService;
    private readonly IStartupRegistration _startup;
    private readonly ILogger<SettingsViewModel> _logger;
    private AppSettings _current = new();

    public SettingsViewModel(ISettingsService settingsService, IStartupRegistration startup, DataPaths paths, ILogger<SettingsViewModel> logger)
    {
        _settingsService = settingsService;
        _startup = startup;
        _logger = logger;
        DataFolder = paths.Root;
    }

    public override string Title => "Settings";

    public string DataFolder { get; }

    [ObservableProperty]
    private string _notifyTimeText = string.Empty;

    [ObservableProperty]
    private string _longOverdueDaysText = string.Empty;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _startMinimised;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public bool HasError => ErrorMessage.Length > 0;

    // A message about an old value must not linger once the person edits the field.
    partial void OnNotifyTimeTextChanged(string value) => ClearMessages();

    partial void OnLongOverdueDaysTextChanged(string value) => ClearMessages();

    partial void OnStartWithWindowsChanged(bool value) => ClearMessages();

    partial void OnStartMinimisedChanged(bool value) => ClearMessages();

    private void ClearMessages()
    {
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
    }

    public override async Task OnNavigatedToAsync(CancellationToken cancellationToken)
    {
        _current = await _settingsService.GetAsync(cancellationToken);
        NotifyTimeText = _current.NotifyTime.ToString(SettingsInputParser.NotifyTimeFormat, System.Globalization.CultureInfo.InvariantCulture);
        LongOverdueDaysText = _current.LongOverdueDays.ToString(System.Globalization.CultureInfo.InvariantCulture);
        // Whether Docket starts at sign-in is what Windows says (the task can be removed in Task Scheduler), not what was last saved.
        try
        {
            _current.StartWithWindows = await _startup.IsEnabledAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Reading the start-with-Windows task failed; showing the saved setting.");
        }

        StartWithWindows = _current.StartWithWindows;
        StartMinimised = _current.StartMinimised;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
    }

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        StatusMessage = string.Empty;

        if (!SettingsInputParser.TryBuild(_current, NotifyTimeText, LongOverdueDaysText, out var updated, out var errors))
        {
            ErrorMessage = string.Join(" ", errors);
            return;
        }

        updated.StartWithWindows = StartWithWindows;
        updated.StartMinimised = StartMinimised;

        // Windows first: if it refuses, nothing is saved. (If saving fails afterwards, the page next time shows what Windows really does.)
        var startupChanged = false;
        if (updated.StartWithWindows != _current.StartWithWindows || (updated.StartWithWindows && updated.StartMinimised != _current.StartMinimised))
        {
            try
            {
                if (updated.StartWithWindows)
                    await _startup.EnableAsync(updated.StartMinimised, cancellationToken);
                else
                    await _startup.DisableAsync(cancellationToken);
                startupChanged = true;
                _current.StartWithWindows = updated.StartWithWindows; // what Windows now does, even if saving the rest fails below
                _current.StartMinimised = updated.StartMinimised;
            }
            catch (StartupException ex)
            {
                // Already logged in full by the registration; the message is safe to show.
                ErrorMessage = $"Docket could not change how it starts with Windows. {ex.Message}";
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Changing the start-with-Windows task failed.");
                ErrorMessage = "Docket could not change how it starts with Windows. Details were written to the log.";
                return;
            }
        }

        try
        {
            await _settingsService.SaveAsync(updated, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Saving settings failed.");
            ErrorMessage = startupChanged
                ? "Starting with Windows was changed, but the other settings could not be saved. Please try again."
                : "The settings could not be saved. Please try again.";
            return;
        }

        _current = updated;
        ErrorMessage = string.Empty;
        StatusMessage = "Saved.";
    }
}
