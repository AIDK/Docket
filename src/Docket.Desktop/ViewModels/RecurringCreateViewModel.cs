using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Core.Reminders;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>The screen for creating a repeating reminder by hand: no email, optional files. Shown in place of a reminder list.</summary>
public sealed partial class RecurringCreateViewModel : ObservableObject
{
    private readonly ReminderPageServices _services;
    private readonly IFilePicker _picker;
    private readonly ILogger _logger;
    private readonly List<string> _files = [];

    public RecurringCreateViewModel(ReminderPageServices services, ReminderPreference defaultPreference)
    {
        _services = services;
        _picker = services.FilePicker;
        _logger = services.LoggerFactory.CreateLogger<RecurringCreateViewModel>();
        Form = new ReminderFormViewModel(services.Clock);
        Form.ResetRecurring(defaultPreference);
    }

    public ReminderFormViewModel Form { get; }

    /// <summary>Files chosen so far (names only on screen). Copied into Docket's data folder when the reminder is saved.</summary>
    public ObservableCollection<string> FileNames { get; } = [];

    public bool HasFiles => FileNames.Count > 0;

    /// <summary>Raised when the person leaves the screen: the new reminder's id when saved, or null when cancelled.</summary>
    public event EventHandler<Guid?>? Closed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    public bool IsIdle => !IsBusy;
    public bool HasError => ErrorMessage.Length > 0;

    [RelayCommand]
    private void AddFiles()
    {
        foreach (var path in _picker.PickFiles("Choose files to attach"))
        {
            if (_files.Contains(path, StringComparer.OrdinalIgnoreCase))
                continue;
            _files.Add(path);
            FileNames.Add(SafeFileName.ForDisplay(Path.GetFileName(path)));
        }

        OnPropertyChanged(nameof(HasFiles));
    }

    [RelayCommand]
    private void ClearFiles()
    {
        _files.Clear();
        FileNames.Clear();
        OnPropertyChanged(nameof(HasFiles));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy)
            return;

        ErrorMessage = string.Empty;
        var input = Form.TryBuildInput();
        if (input is null)
            return;

        IsBusy = true;
        try
        {
            var reminder = await _services.Reminders.CreateRecurringAsync(input, [.. _files], _services.Shutdown.Token);
            Closed?.Invoke(this, reminder.Id);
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
            _logger.LogError(ex, "Creating a repeating reminder failed.");
            ErrorMessage = "The reminder could not be saved. Details were written to the log.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, null);
}
