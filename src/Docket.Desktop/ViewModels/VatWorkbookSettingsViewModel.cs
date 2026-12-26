using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Settings;
using Docket.Desktop.Navigation;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>The "VAT workbook" card in Settings: pick the workbook (saved at once) and start an import. The import itself runs on the review screen.</summary>
public sealed partial class VatWorkbookSettingsViewModel : ObservableObject
{
    private const string Filter = "Excel workbooks (*.xlsm;*.xlsx)|*.xlsm;*.xlsx";

    private readonly ISettingsService _settings;
    private readonly IFilePicker _picker;
    private readonly INavigationService _navigation;
    private readonly AppShutdown _shutdown;
    private readonly ILogger<VatWorkbookSettingsViewModel> _logger;

    public VatWorkbookSettingsViewModel(ISettingsService settings, IFilePicker picker, INavigationService navigation, AppShutdown shutdown, ILogger<VatWorkbookSettingsViewModel> logger)
    {
        _settings = settings;
        _picker = picker;
        _navigation = navigation;
        _shutdown = shutdown;
        _logger = logger;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPath))]
    [NotifyPropertyChangedFor(nameof(PathDisplay))]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    private string _path = string.Empty;

    [ObservableProperty]
    private string _message = string.Empty;

    public bool HasPath => Path.Length > 0;
    public string PathDisplay => HasPath ? Path : "No workbook chosen yet.";

    public void Load(AppSettings settings) => Path = settings.VatWorkbookPath ?? string.Empty;

    [RelayCommand]
    private async Task BrowseAsync()
    {
        var chosen = _picker.PickFile("Choose the VAT workbook", Filter);
        if (chosen is null)
            return;

        try
        {
            await _settings.SetVatWorkbookPathAsync(chosen, _shutdown.Token);
            Path = chosen;
            Message = "Saved. Docket reads a copy of this file and never changes it.";
        }
        catch (OperationCanceledException)
        {
            // The application is closing.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Saving the VAT workbook path failed.");
            Message = "The path could not be saved. Details were written to the log.";
        }
    }

    private bool CanImport() => HasPath;

    [RelayCommand(CanExecute = nameof(CanImport))]
    private Task ImportAsync() => _navigation.NavigateToAsync(PageId.VatImport, _shutdown.Token);
}
