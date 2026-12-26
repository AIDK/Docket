using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Appearance;
using Docket.Core.Maintenance;
using Docket.Core.Settings;
using Docket.Core.Startup;
using Docket.Core.Storage;
using Docket.Desktop.Presentation;
using Docket.Desktop.Notifications;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

public partial class SettingsViewModel : PageViewModel
{
    private readonly ISettingsService _settingsService;
    private readonly IStartupRegistration _startup;
    private readonly IDataResetService? _reset;
    private readonly IBackupService _backups;
    private readonly IAppLifecycle _lifecycle;
    private readonly ImportViewModel _import;
    private readonly IConfirmationService _confirmation;
    private readonly IThemeService _theme;
    private readonly IAutomaticBackupStatus _autoStatus;
    private readonly INoticeMessenger _noticeMessenger;
    private readonly SemaphoreSlim _writeGate = new(1, 1); // never disposed: a command may still be finishing when the page is dropped
    private string _committedAccent = AccentPalette.DefaultId;
    private readonly ILogger<SettingsViewModel> _logger;
    private AppSettings _current = new();

    public SettingsViewModel(ISettingsService settingsService, IStartupRegistration startup, IBackupService backups, IAppLifecycle lifecycle, ImportViewModel import, IConfirmationService confirmation, IThemeService theme, IAutomaticBackupStatus autoStatus, NotificationChannelStatus notifications, INoticeMessenger noticeMessenger, DataPaths paths, ILogger<SettingsViewModel> logger, VatWorkbookSettingsViewModel vat, IDataResetService? reset = null)
    {
        Vat = vat;
        _settingsService = settingsService;
        _startup = startup;
        _reset = reset;
        _backups = backups;
        _lifecycle = lifecycle;
        _import = import;
        _confirmation = confirmation;
        _theme = theme;
        _autoStatus = autoStatus;
        Notifications = notifications;
        _noticeMessenger = noticeMessenger;
        _logger = logger;
        DataFolder = paths.Root;
    }

    public override string Title => "Settings";

    private bool _isLoaded;
    private string _savedNotifyTime = string.Empty;
    private string _savedLongOverdue = string.Empty;
    private string _savedBackupsToKeep = string.Empty;

    /// <summary>True when the form differs from what was loaded or last saved.</summary>
    public override bool HasUnsavedWork => _isLoaded
        && (NotifyTimeText != _savedNotifyTime || LongOverdueDaysText != _savedLongOverdue
            || StartWithWindows != _current.StartWithWindows || StartMinimised != _current.StartMinimised || KeepNoticesOnScreen != _current.KeepNoticesOnScreen
            || AutoBackupEnabled != _current.AutoBackupEnabled || BackupOnFriday != (_current.AutoBackupDay == DayOfWeek.Friday)
            || BackupsToKeepText != _savedBackupsToKeep);

    public string DataFolder { get; }

    /// <summary>The VAT workbook card. It saves its own path at once, so it takes no part in the Save bar.</summary>
    public VatWorkbookSettingsViewModel Vat { get; }

    /// <summary>Whether Windows blocks (or may hide) Docket's notices; drives the warning in the Reminders card.</summary>
    public NotificationChannelStatus Notifications { get; }

    [ObservableProperty]
    private string _testNoticeMessage = string.Empty;

    [RelayCommand]
    private void SendTestNotice()
    {
        Notifications.Refresh();
        try
        {
            _noticeMessenger.ShowMessage("Docket test notice", "If you can read this, Docket's notices reach you.");
            TestNoticeMessage = "Test notice sent. If you do not see it, check the Action Center and whether Do Not Disturb or Focus is on.";
            _logger.LogInformation("Test notice sent.");
        }
        catch (Exception ex)
        {
            TestNoticeMessage = Notifications.WarningText is { Length: > 0 } warning
                ? "The test notice was not shown. " + warning
                : "The test notice could not be shown. Check Windows notification settings for Docket.";
            _logger.LogWarning(ex, "Sending the test notice failed.");
        }
    }

    /// <summary>The testing section exists only where the reset service is registered (Debug builds), never in a release.</summary>
    public bool ShowTestingTools => _reset is not null;

    /// <summary>The app version (from the assembly), shown as a small label so support can tell which build is running.</summary>
    public string VersionText { get; } = AppVersion.Text;

    public ObservableCollection<BackupItem> Backups { get; } = [];

    public IReadOnlyList<AccentItem> Accents { get; } = AccentPalette.All.Select(c => new AccentItem(c)).ToList();

    [ObservableProperty]
    private string _accentMessage = string.Empty;

    /// <summary>
    /// Appearance is applied and saved the moment a colour is chosen (there is nothing to get wrong, so no Save step).
    /// Only the accent column is written, so other fields being edited on this page stay unsaved. Choosing a colour and Save
    /// take turns (<see cref="_writeGate"/>) so neither can write over the other.
    /// </summary>
    [RelayCommand]
    private async Task SelectAccentAsync(AccentItem? item, CancellationToken cancellationToken)
    {
        if (item is null || item.Id == _committedAccent)
            return;

        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            if (item.Id == _committedAccent)
                return;

            AccentMessage = string.Empty;
            ShowAccent(item.Id);
            try
            {
                // No token: a single-column write is quick, and a cancel arriving after it committed must not leave screen and database apart.
                await _settingsService.SetAccentAsync(item.Id, CancellationToken.None);
                _committedAccent = item.Id;
                _current.AccentId = item.Id; // a later Save of the other settings must not write the old colour back
            }
            catch (Exception ex)
            {
                // Back to what is stored (also after a cancel: _committedAccent is only advanced once the write has returned).
                ShowAccent(_committedAccent);
                _logger.LogError(ex, "Saving the accent colour {Accent} failed.", item.Id);
                AccentMessage = "The colour could not be saved. Details were written to the log.";
            }
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private void ShowAccent(string id)
    {
        var choice = AccentPalette.Resolve(id);
        _theme.Apply(choice);
        foreach (var a in Accents)
            a.IsSelected = a.Id == choice.Id;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreBackupCommand))]
    private BackupItem? _selectedBackup;

    [ObservableProperty]
    private string _backupMessage = string.Empty;

    [RelayCommand]
    private async Task BackUpNowAsync(CancellationToken cancellationToken)
    {
        BackupMessage = "Backing up…";
        try
        {
            var info = await _backups.CreateBackupAsync(cancellationToken);
            BackupMessage = $"Backup created ({BackupItem.FormatSize(info.SizeBytes)}).";
            try
            {
                await RefreshBackupsAsync(info.Name, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Listing backups after a backup failed.");
            }
        }
        catch (OperationCanceledException)
        {
            BackupMessage = string.Empty;
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Creating a backup failed.");
            BackupMessage = "The backup could not be created. Details were written to the log.";
        }
    }

    private bool CanRestore() => SelectedBackup is not null;

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private async Task RestoreBackupAsync(CancellationToken cancellationToken)
    {
        if (SelectedBackup is not { } chosen)
            return;
        if (!_confirmation.Confirm(
                "Restore a backup",
                $"Docket will close now. The next time you start it, your reminders and stored emails are replaced by the backup from {chosen.Display}. " +
                "Emails waiting on the Import page and unsaved settings are discarded. Your current data is kept in the Backups folder.",
                "Restore and close"))
            return;

        if (!_backups.StageRestore(chosen.Name))
        {
            BackupMessage = "That backup is missing or incomplete, so it cannot be restored.";
            try
            {
                await RefreshBackupsAsync(null, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Listing backups failed.");
            }

            return;
        }

        _lifecycle.Exit("Restore of a backup was requested in Settings");
    }

    private BackupItem? _newestAutomatic;

    private void ShowAutomaticBackupStatus() => AutomaticBackupStatusText = DescribeAutomaticBackups(_newestAutomatic);

    private string DescribeAutomaticBackups(BackupItem? newest)
    {
        if (!_current.AutoBackupEnabled)
            return "Automatic backups are off.";

        var last = newest is null
            ? "No automatic backup has been made yet."
            : $"Last automatic backup: {newest.CreatedLocal.ToString("d MMM yyyy, HH:mm", System.Globalization.CultureInfo.CurrentCulture)}.";
        // A single failure is retried quietly; only a run of failures is worth the person's attention.
        return _autoStatus.ConsecutiveFailures >= 3
            ? last + " The last automatic backups failed. Details were written to the log."
            : last;
    }

    private async Task RefreshBackupsAsync(string? select, CancellationToken cancellationToken)
    {
        var list = await _backups.ListBackupsAsync(cancellationToken);
        Backups.Clear();
        foreach (var b in list)
            Backups.Add(new BackupItem(b));
        _newestAutomatic = Backups.FirstOrDefault(b => b.IsAutomatic);
        ShowAutomaticBackupStatus();
        SelectedBackup = Backups.FirstOrDefault(b => b.Name == select);
    }

    [ObservableProperty]
    private string _notifyTimeText = string.Empty;

    [ObservableProperty]
    private string _longOverdueDaysText = string.Empty;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _startMinimised;

    [ObservableProperty]
    private bool _keepNoticesOnScreen;

    [ObservableProperty]
    private bool _autoBackupEnabled = true;

    /// <summary>True: Friday. False: Monday (the default). Only these two days are offered.</summary>
    [ObservableProperty]
    private bool _backupOnFriday;

    [ObservableProperty]
    private string _backupsToKeepText = string.Empty;

    [ObservableProperty]
    private string _automaticBackupStatusText = string.Empty;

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

    partial void OnKeepNoticesOnScreenChanged(bool value) => ClearMessages();

    partial void OnAutoBackupEnabledChanged(bool value) => ClearMessages();

    partial void OnBackupOnFridayChanged(bool value) => ClearMessages();

    partial void OnBackupsToKeepTextChanged(string value) => ClearMessages();

    private void ClearMessages()
    {
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
    }

    public override async Task OnNavigatedToAsync(CancellationToken cancellationToken)
    {
        TestNoticeMessage = string.Empty;
        Notifications.Refresh();
        // Read and apply the stored colour inside the gate, so a colour click that is still being written cannot be overtaken by an older read.
        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            _current = await _settingsService.GetAsync(cancellationToken);
            _committedAccent = _current.AccentId;
            Vat.Load(_current);
            ShowAccent(_committedAccent);
        }
        finally
        {
            _writeGate.Release();
        }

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
        KeepNoticesOnScreen = _current.KeepNoticesOnScreen;
        AutoBackupEnabled = _current.AutoBackupEnabled;
        BackupOnFriday = _current.AutoBackupDay == DayOfWeek.Friday;
        BackupsToKeepText = _current.BackupRetentionCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _savedBackupsToKeep = BackupsToKeepText;
        _savedNotifyTime = NotifyTimeText;
        _savedLongOverdue = LongOverdueDaysText;
        try
        {
            await RefreshBackupsAsync(null, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A problem with the Backups folder must not stop the rest of the settings from loading.
            _logger.LogWarning(ex, "Listing backups failed.");
            BackupMessage = "The list of backups could not be read. Details were written to the log.";
        }

        _isLoaded = true;
        ErrorMessage = string.Empty;
        StatusMessage = string.Empty;
    }

    [ObservableProperty]
    private string _resetMessage = string.Empty;

    [RelayCommand]
    private async Task ResetDataAsync(CancellationToken cancellationToken)
    {
        ResetMessage = string.Empty;
        if (_reset is null)
            return;
        if (!_confirmation.Confirm(
                "Delete all test data",
                "This permanently deletes every reminder, its history and the stored copies of the emails and attachments. Settings are kept. The emails in Outlook are not touched.",
                "Delete everything"))
            return;

        // Imports are refused from here until the reset is over, so nothing can be staged into folders that are being deleted.
        if (!_import.TryBeginMaintenance())
        {
            ResetMessage = "An email is being read or saved right now. Wait until it has finished, then try again.";
            return;
        }

        try
        {
            // Emails still waiting on the Import page point into the folders about to be deleted, so they go first.
            await _import.ClearQueueAsync();
            var result = await _reset!.ResetAsync(cancellationToken);
            ResetMessage = result.FoldersNotRemoved == 0
                ? $"Deleted {result.RemindersDeleted} reminders."
                : $"Deleted {result.RemindersDeleted} reminders, but {result.FoldersNotRemoved} stored folders could not be removed (a file may be open). Details are in the log.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Deleting all test data failed.");
            ResetMessage = "The data could not be deleted. Details were written to the log.";
        }
        finally
        {
            _import.EndMaintenance();
        }
    }

    [RelayCommand]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        await _writeGate.WaitAsync(cancellationToken);
        try
        {
            await SaveCoreAsync(cancellationToken);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private async Task SaveCoreAsync(CancellationToken cancellationToken)
    {
        StatusMessage = string.Empty;

        if (!SettingsInputParser.TryBuild(_current, NotifyTimeText, LongOverdueDaysText, out var updated, out var errors, BackupsToKeepText))
        {
            ErrorMessage = string.Join(" ", errors);
            return;
        }

        updated.StartWithWindows = StartWithWindows;
        updated.StartMinimised = StartMinimised;
        updated.KeepNoticesOnScreen = KeepNoticesOnScreen;
        updated.AutoBackupEnabled = AutoBackupEnabled;
        updated.AutoBackupDay = BackupOnFriday ? DayOfWeek.Friday : DayOfWeek.Monday;
        updated.AccentId = _committedAccent; // taken inside the gate, after any colour change has finished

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
        _savedNotifyTime = NotifyTimeText;
        _savedLongOverdue = LongOverdueDaysText;
        _savedBackupsToKeep = BackupsToKeepText;
        ShowAutomaticBackupStatus();
        ErrorMessage = string.Empty;
        StatusMessage = "Saved.";
    }
}
