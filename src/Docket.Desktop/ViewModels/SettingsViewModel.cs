using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Settings;
using Docket.Core.Storage;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

public partial class SettingsViewModel : PageViewModel
{
    private readonly ISettingsService _settingsService;
    private readonly ILogger<SettingsViewModel> _logger;
    private AppSettings _current = new();

    public SettingsViewModel(ISettingsService settingsService, DataPaths paths, ILogger<SettingsViewModel> logger)
    {
        _settingsService = settingsService;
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
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public bool HasError => ErrorMessage.Length > 0;

    // A message about an old value must not linger once the person edits the field.
    partial void OnNotifyTimeTextChanged(string value) => ClearMessages();

    partial void OnLongOverdueDaysTextChanged(string value) => ClearMessages();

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

        try
        {
            await _settingsService.SaveAsync(updated, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError("Saving settings failed ({ExceptionType}).", ex.GetType().Name);
            ErrorMessage = "The settings could not be saved. Please try again.";
            return;
        }

        _current = updated;
        ErrorMessage = string.Empty;
        StatusMessage = "Saved.";
    }
}
