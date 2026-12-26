using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Docket.Core.Entities;
using Docket.Core.Import;
using Docket.Core.Reminders;
using Docket.Core.Vat;
using Docket.Desktop.Presentation;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.ViewModels;

/// <summary>
/// One reminder opened for viewing and editing: the email's own details (read-only), the editable reminder fields,
/// and the actions that apply to its current state. The rules are in Core; this class only calls them.
/// </summary>
public sealed partial class ReminderDetailViewModel : ObservableObject
{
    private readonly Guid _id;

    /// <summary>The reminder this screen shows.</summary>
    public Guid ReminderId => _id;
    private readonly ReminderPageServices _services;
    private readonly ILogger _logger;
    private PaymentReminder? _reminder;
    private int _longOverdueDays = 30;
    private RecurrenceType _recurrenceType;

    public ReminderDetailViewModel(Guid id, ReminderPageServices services)
    {
        _id = id;
        _services = services;
        _logger = services.LoggerFactory.CreateLogger<ReminderDetailViewModel>();
        Form = new ReminderFormViewModel(services.Clock);
    }

    public ReminderFormViewModel Form { get; }

    /// <summary>Raised when the person leaves the detail (back, or after an action that ends it). The argument is a message for the list, or null.</summary>
    public event EventHandler<string?>? Closed;

    // Read-only information from the email.
    [ObservableProperty] private string _subject = string.Empty;
    [ObservableProperty] private string _sender = string.Empty;
    [ObservableProperty] private string _received = string.Empty;
    [ObservableProperty] private IReadOnlyList<AttachmentItemViewModel> _attachments = [];

    // Repeating reminders: how it repeats, what was missed, and what happened to earlier occurrences.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmailBased))]
    [NotifyPropertyChangedFor(nameof(CanMarkPaid))]
    [NotifyPropertyChangedFor(nameof(CanMarkDone))]
    [NotifyPropertyChangedFor(nameof(CanStopRepeating))]
    [NotifyPropertyChangedFor(nameof(CanArchive))]
    [NotifyPropertyChangedFor(nameof(CanAddFiles))]
    private bool _isRecurring;

    // VAT reminders: customer and period, and how far the VAT work has got.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmailBased))]
    [NotifyPropertyChangedFor(nameof(CanMarkPaid))]
    private bool _isVat;

    [ObservableProperty] private string _vatPeriodText = string.Empty;
    [ObservableProperty] private string _vatStatusText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSetReceived))]
    [NotifyPropertyChangedFor(nameof(CanSetCaptured))]
    [NotifyPropertyChangedFor(nameof(CanSetVatCaptured))]
    private VatStatus _vatStatus;

    /// <summary>Each step is offered only when it is the next one, so the order Received, Captured, VAT Captured cannot be broken.</summary>
    public bool CanSetReceived => IsVat && IsOpen && VatStatus == VatStatus.NotStarted;
    public bool CanSetCaptured => IsVat && IsOpen && VatStatus == VatStatus.Received;
    public bool CanSetVatCaptured => IsVat && IsOpen && VatStatus == VatStatus.Captured;

    [ObservableProperty] private string _repeatText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMissed))]
    private string _missedText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHistory))]
    private IReadOnlyList<OccurrenceItemViewModel> _history = [];

    public bool IsEmailBased => !IsRecurring && !IsVat;
    public bool HasMissed => MissedText.Length > 0;
    public bool HasHistory => History.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyPropertyChangedFor(nameof(CanMarkPaid))]
    [NotifyPropertyChangedFor(nameof(CanReopen))]
    [NotifyPropertyChangedFor(nameof(CanSnooze))]
    [NotifyPropertyChangedFor(nameof(CanSnoozeWeek))]
    [NotifyPropertyChangedFor(nameof(CanArchive))]
    [NotifyPropertyChangedFor(nameof(CanRestore))]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    [NotifyPropertyChangedFor(nameof(CanMarkDone))]
    [NotifyPropertyChangedFor(nameof(CanStopRepeating))]
    [NotifyPropertyChangedFor(nameof(CanAddFiles))]
    [NotifyPropertyChangedFor(nameof(CanSetReceived))]
    [NotifyPropertyChangedFor(nameof(CanSetCaptured))]
    [NotifyPropertyChangedFor(nameof(CanSetVatCaptured))]
    private EffectiveStatus _status;

    [ObservableProperty] private string _statusText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSnooze))]
    private string _snoozeText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLongOverdueBanner))]
    private bool _isLongOverdue;

    [ObservableProperty] private string _longOverdueText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string _message = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isBusy;

    public bool IsIdle => !IsBusy;

    public bool HasAttachments => Attachments.Count > 0;
    public bool HasMessage => Message.Length > 0;
    public bool HasError => ErrorMessage.Length > 0;
    public bool HasSnooze => SnoozeText.Length > 0;
    public bool ShowLongOverdueBanner => IsLongOverdue;

    public bool CanEdit => Status != EffectiveStatus.Archived;
    private bool IsOpen => Status is EffectiveStatus.Pending or EffectiveStatus.DueToday or EffectiveStatus.Overdue;
    public bool CanMarkPaid => IsOpen && !IsRecurring && !IsVat;
    public bool CanMarkDone => IsOpen && IsRecurring;
    private bool _noticesStopped;

    /// <summary>Snoozing only delays notices, and a VAT reminder that has been started sends none.</summary>
    public bool CanSnooze => IsOpen && !_noticesStopped;

    /// <summary>The Snooze row shows while any snooze button applies, including Remove snooze.</summary>
    public bool ShowSnoozeRow => CanSnooze || HasSnooze;

    /// <summary>A weekly reminder cannot be snoozed for a week: that would skip its next occurrence.</summary>
    public bool CanSnoozeWeek => IsOpen && !_noticesStopped && _recurrenceType != RecurrenceType.Weekly;
    public bool CanReopen => Status == EffectiveStatus.Paid;

    /// <summary>A repeating reminder is ended with "Stop repeating", which asks first; the plain Archive is for email reminders.</summary>
    public bool CanArchive => Status != EffectiveStatus.Archived && !IsRecurring;
    public bool CanStopRepeating => IsRecurring && Status != EffectiveStatus.Archived;
    public bool CanAddFiles => IsRecurring && Status != EffectiveStatus.Archived;
    public bool CanRestore => Status == EffectiveStatus.Archived;
    public bool CanDelete => Status == EffectiveStatus.Archived;

    /// <summary>Loads the reminder. False if it no longer exists.</summary>
    public async Task<bool> LoadAsync()
    {
        var cancellationToken = _services.Shutdown.Token;
        var reminder = await _services.Reminders.GetAsync(_id, cancellationToken);
        if (reminder is null)
            return false;

        _longOverdueDays = (await _services.Settings.GetAsync(cancellationToken)).LongOverdueDays;
        Apply(reminder, reloadForm: true);
        return true;
    }

    private void Apply(PaymentReminder reminder, bool reloadForm)
    {
        _reminder = reminder;
        var today = Today();

        IsRecurring = reminder.IsRecurring;
        IsVat = reminder.IsVat;
        VatStatus = reminder.VatStatus;
        _noticesStopped = reminder.IsVat && reminder.VatStatus != VatStatus.NotStarted;
        Form.SetNoticesStopped(_noticesStopped);
        OnPropertyChanged(nameof(CanSnooze));
        OnPropertyChanged(nameof(CanSnoozeWeek));
        OnPropertyChanged(nameof(ShowSnoozeRow));
        VatStatusText = reminder.IsVat ? VatTitle.StatusText(reminder.VatStatus) : string.Empty;
        VatPeriodText = reminder.IsVat ? $"Period {reminder.VatPeriod}" : string.Empty;
        _recurrenceType = reminder.Recurrence;
        OnPropertyChanged(nameof(CanSnoozeWeek));
        RepeatText = RecurrenceSchedule.Describe(reminder.Recurrence, reminder.RecurrenceDay);
        MissedText = reminder.IsRecurring && reminder.MissedCount > 0
            ? $"Missed {reminder.MissedCount} time{(reminder.MissedCount == 1 ? string.Empty : "s")} since it was last marked done."
            : string.Empty;
        History = [.. reminder.Occurrences.OrderByDescending(o => o.DueDate).Select(o => new OccurrenceItemViewModel(o))];

        Subject = SafeFileName.ForDisplay(reminder.Subject);
        Sender = SafeFileName.ForDisplay(ReminderText.Sender(reminder));
        Received = ReminderText.Received(reminder.EmailReceivedDate);
        Attachments = [.. reminder.Attachments.Select(a => new AttachmentItemViewModel(a))];
        OnPropertyChanged(nameof(HasAttachments));

        Status = ReminderRules.StatusOf(reminder, today);
        StatusText = Status == EffectiveStatus.Overdue
            ? $"Overdue by {ReminderRules.DaysOverdue(reminder, today)} day(s)"
            : ReminderText.Status(Status);
        SnoozeText = reminder.SnoozedUntil is { } until && reminder.Status == ReminderStatus.Pending
            && !(reminder.IsVat && reminder.VatStatus != VatStatus.NotStarted) // notices are stopped; an old snooze means nothing
            ? $"Snoozed until {until.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture)}"
            : string.Empty;

        OnPropertyChanged(nameof(ShowSnoozeRow)); // after Status and SnoozeText are known
        IsLongOverdue = ReminderRules.IsLongOverdue(reminder, today, _longOverdueDays);
        LongOverdueText = $"This reminder is {ReminderRules.DaysOverdue(reminder, today)} days overdue. Do you still need to pay it?";

        if (reloadForm)
            Form.Load(reminder);
    }

    /// <summary>Opens the stored copy of the email (the .msg) in Outlook. Never changes it.</summary>
    [RelayCommand]
    private async Task OpenEmailAsync()
    {
        if (_reminder?.OriginalEmailPath is not { } path)
            return;

        ReportOpenResult(await _services.Files.OpenAsync(path, "email"));
    }

    /// <summary>Opens an attachment on the person's explicit click. A file type that can run code asks first.</summary>
    [RelayCommand]
    private async Task OpenAttachmentAsync(AttachmentItemViewModel? attachment)
    {
        if (attachment is null)
            return;

        if (attachment.IsRisky && !_services.Confirmation.Confirm(
                "Open attachment",
                $"\"{attachment.Display}\" is a type of file that can run programs. Only open it if you were expecting it from someone you trust.",
                "Open it anyway"))
            return;

        ReportOpenResult(await _services.Files.OpenAsync(attachment.RelativePath, attachment.Display));
    }

    private void ReportOpenResult(string? error)
    {
        ErrorMessage = error ?? string.Empty;
        if (error is null)
            Message = string.Empty;
    }

    [RelayCommand]
    private Task SaveAsync() => RunAsync("Saved.", async () =>
    {
        var input = Form.TryBuildInput();
        if (input is null)
            return false;
        Apply(await _services.Reminders.EditAsync(_id, input, _services.Shutdown.Token), reloadForm: true);
        return true;
    });

    [RelayCommand]
    private Task MarkPaidAsync() => RunAsync(null, async () =>
    {
        await _services.Reminders.MarkPaidAsync(cancellationToken: _services.Shutdown.Token, id: _id);
        Close("Marked as paid.");
        return true;
    });

    [RelayCommand]
    private Task MarkDoneAsync() => RunAsync(null, async () =>
    {
        var updated = await _services.Reminders.MarkDoneAsync(_id, _reminder?.DueDate, _services.Shutdown.Token);
        Close($"Done. It comes back on {ReminderText.LongDate(updated.DueDate)}.");
        return true;
    });

    [RelayCommand]
    private Task SetReceivedAsync() => SetVatStatusAsync(VatStatus.Received, "Marked as Received. Notices for this reminder have stopped.");

    [RelayCommand]
    private Task SetCapturedAsync() => SetVatStatusAsync(VatStatus.Captured, "Marked as Captured.");

    [RelayCommand]
    private Task SetVatCapturedAsync() => RunAsync(null, async () =>
    {
        if (!_services.Confirmation.Confirm(
                ReminderText.VatCapturedTitle,
                ReminderText.VatCapturedMessage,
                ReminderText.VatCapturedConfirmLabel))
            return false;

        await _services.Reminders.SetVatStatusAsync(_id, VatStatus.VatCaptured, _services.Shutdown.Token);
        Close("VAT Captured. The reminder is in the Archive.");
        return true;
    });

    private Task SetVatStatusAsync(VatStatus status, string message) => RunAsync(message, async () =>
    {
        Apply(await _services.Reminders.SetVatStatusAsync(_id, status, _services.Shutdown.Token), reloadForm: false);
        return true;
    });

    [RelayCommand]
    private Task StopRepeatingAsync() => RunAsync(null, async () =>
    {
        var confirmed = _services.Confirmation.Confirm(
            "Stop repeating",
            "Docket will stop reminding you about this. It moves to the Archive, where you can delete it for good, " +
            "or restore it to start repeating again. Do you want to stop it repeating?",
            "Stop repeating");
        if (!confirmed)
            return false;

        if (await _services.Reminders.ArchiveAsync([_id], _services.Shutdown.Token) == 0)
        {
            ErrorMessage = "This reminder was already archived or no longer exists. Go back to the list to see its current state.";
            return false;
        }

        Close("Stopped repeating. It is in the Archive.");
        return true;
    });

    [RelayCommand]
    private Task AddFilesAsync() => RunAsync(null, async () =>
    {
        var files = _services.FilePicker.PickFiles("Choose files to attach");
        if (files.Count == 0)
            return false;

        await _services.Reminders.AddAttachmentsAsync(_id, files, _services.Shutdown.Token);
        var refreshed = await _services.Reminders.GetAsync(_id, _services.Shutdown.Token);
        if (refreshed is not null)
            Apply(refreshed, reloadForm: false);
        Message = files.Count == 1 ? "1 file added." : $"{files.Count} files added.";
        return false;
    });

    [RelayCommand]
    private Task ReopenAsync() => RunAsync("Reopened.", async () =>
    {
        Apply(await _services.Reminders.ReopenAsync(_id, _services.Shutdown.Token), reloadForm: false);
        return true;
    });

    [RelayCommand]
    private Task SnoozeTomorrowAsync() => SnoozeAsync(SnoozeOption.Tomorrow);

    [RelayCommand]
    private Task SnoozeThreeDaysAsync() => SnoozeAsync(SnoozeOption.InThreeDays);

    [RelayCommand]
    private Task SnoozeWeekAsync() => SnoozeAsync(SnoozeOption.InOneWeek);

    private Task SnoozeAsync(SnoozeOption option) => RunAsync("Snoozed.", async () =>
    {
        Apply(await _services.Reminders.SnoozeAsync(_id, option, _services.Shutdown.Token), reloadForm: false);
        return true;
    });

    [RelayCommand]
    private Task ClearSnoozeAsync() => RunAsync("Snooze removed.", async () =>
    {
        Apply(await _services.Reminders.ClearSnoozeAsync(_id, _services.Shutdown.Token), reloadForm: false);
        return true;
    });

    [RelayCommand]
    private Task KeepAsync() => RunAsync("Kept. You will be asked again later.", async () =>
    {
        Apply(await _services.Reminders.KeepOverdueAsync(_id, _services.Shutdown.Token), reloadForm: false);
        return true;
    });

    [RelayCommand]
    private Task ArchiveAsync() => RunAsync(null, async () =>
    {
        if (await _services.Reminders.ArchiveAsync([_id], _services.Shutdown.Token) == 0)
        {
            ErrorMessage = "This reminder was already archived or no longer exists. Go back to the list to see its current state.";
            return false;
        }

        Close("Archived. You can restore it from the Archive.");
        return true;
    });

    [RelayCommand]
    private Task RestoreAsync() => RunAsync(null, async () =>
    {
        await _services.Reminders.RestoreAsync(_id, _services.Shutdown.Token);
        Close("Restored.");
        return true;
    });

    [RelayCommand]
    private Task DeleteAsync() => RunAsync(null, () =>
    {
        var confirmed = _services.Confirmation.Confirm(
            "Delete reminder",
            "This permanently deletes the reminder and Docket's stored copy of the email and its attachments. " +
            "The original email in Outlook is not touched. This cannot be undone.",
            "Delete permanently");
        if (!confirmed)
            return Task.FromResult(false);

        return DeleteConfirmedAsync();
    });

    private async Task<bool> DeleteConfirmedAsync()
    {
        var filesRemoved = await _services.Reminders.DeleteAsync(_id, _services.Shutdown.Token);
        Close(filesRemoved
            ? "Deleted permanently."
            : "Deleted, but Docket could not remove the stored email files (a file may be open in another program, or its location was unexpected). Details are in the log.");
        return true;
    }

    [RelayCommand]
    private void Back() => Close(null);

    private void Close(string? message) => Closed?.Invoke(this, message);

    /// <summary>Runs an action with the busy flag set and the errors turned into text. <paramref name="successMessage"/> is shown when the action returns true.</summary>
    private async Task RunAsync(string? successMessage, Func<Task<bool>> action)
    {
        if (IsBusy)
            return;

        IsBusy = true;
        ErrorMessage = string.Empty;
        Message = string.Empty;
        try
        {
            if (await action() && successMessage is not null)
                Message = successMessage;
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
            _logger.LogError(ex, "An action on reminder {ReminderId} failed.", _id);
            ErrorMessage = "That did not work. Details were written to the log.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_services.Clock.GetUtcNow(), _services.Clock.LocalTimeZone).DateTime);
}
