using CommunityToolkit.Mvvm.ComponentModel;
using Docket.Core.Entities;
using Docket.Core.Reminders;
using Docket.Desktop.Presentation;

namespace Docket.Desktop.ViewModels;

/// <summary>
/// The fields the person fills in for a reminder: supplier, due date, when to be reminded, notes. Shared by the
/// registration screen and the edit screen. Validation is <see cref="ReminderValidator"/>; this class only holds the
/// values and turns them into a <see cref="ReminderInput"/>.
/// </summary>
public partial class ReminderFormViewModel : ObservableObject
{
    private readonly TimeProvider _clock;

    public ReminderFormViewModel(TimeProvider clock)
    {
        _clock = clock;
        _selectedPreference = ReminderPreferenceOption.All[0];
    }

    public IReadOnlyList<ReminderPreferenceOption> Preferences => ReminderPreferenceOption.All;
    public IReadOnlyList<ReminderPreferenceOption> RecurringPreferences => ReminderPreferenceOption.Recurring;
    public IReadOnlyList<RecurrenceOption> RecurrenceOptions => RecurrenceOption.All;
    public IReadOnlyList<DayOption> Weekdays => DayOption.Weekdays;
    public IReadOnlyList<DayOption> DaysOfMonth => DayOption.DaysOfMonth;

    /// <summary>True when the form is for a repeating reminder made by hand: title, repeat and day instead of supplier and due date.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOneOff))]
    [NotifyPropertyChangedFor(nameof(IsCustom))]
    [NotifyPropertyChangedFor(nameof(ReminderPreview))]
    private bool _isRecurring;

    public bool IsOneOff => !IsRecurring;

    /// <summary>A VAT reminder: its title and customer are fixed, so the supplier box is hidden.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSupplier))]
    private bool _isVat;

    public bool ShowSupplier => IsOneOff && !IsVat;

    private bool _noticesStopped;

    /// <summary>A VAT reminder past "not started" sends no more notices, so the form no longer says when the person will be reminded.</summary>
    public void SetNoticesStopped(bool stopped)
    {
        _noticesStopped = stopped;
        OnPropertyChanged(nameof(ReminderPreview));
    }

    // A separate choice from SelectedPreference, because its list has no "Custom date": one ComboBox cannot hold a value its list lacks.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReminderPreview))]
    private ReminderPreferenceOption _selectedRecurringPreference = ReminderPreferenceOption.Recurring[0];

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWeekly))]
    [NotifyPropertyChangedFor(nameof(IsMonthly))]
    [NotifyPropertyChangedFor(nameof(ReminderPreview))]
    private RecurrenceOption _selectedRecurrence = RecurrenceOption.All[1];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReminderPreview))]
    private DayOption _selectedWeekday = DayOption.Weekdays[0];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReminderPreview))]
    private DayOption _selectedDayOfMonth = DayOption.DaysOfMonth[0];

    public bool IsWeekly => SelectedRecurrence.Value == RecurrenceType.Weekly;
    public bool IsMonthly => SelectedRecurrence.Value == RecurrenceType.Monthly;

    private RecurrenceType _loadedRecurrence;
    private int? _loadedDay;
    private DateOnly? _loadedDue;

    private int SelectedDay => IsWeekly ? SelectedWeekday.Value : SelectedDayOfMonth.Value;

    [ObservableProperty]
    private string _supplierName = string.Empty;

    // DatePicker works with DateTime; only the date part is used.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReminderPreview))]
    private DateTime? _dueDate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustom))]
    [NotifyPropertyChangedFor(nameof(ReminderPreview))]
    private ReminderPreferenceOption _selectedPreference;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReminderPreview))]
    private DateTime? _customDate;

    [ObservableProperty]
    private string _notes = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    public bool IsCustom => IsOneOff && SelectedPreference.Value == ReminderPreference.Custom;
    public bool HasError => ErrorMessage.Length > 0;

    /// <summary>"You will be reminded on …", so the person sees what an offset means before saving.</summary>
    public string ReminderPreview
    {
        get
        {
            if (_noticesStopped)
                return string.Empty;
            if (IsRecurring)
            {
                var due = _loadedDue is { } saved && _loadedRecurrence == SelectedRecurrence.Value && _loadedDay == SelectedDay
                    ? saved
                    : RecurrenceSchedule.FirstOnOrAfter(SelectedRecurrence.Value, SelectedDay, Today());
                var remind = ReminderRules.ResolveReminderDate(due, SelectedRecurringPreference.Value, null, Today());
                return $"Next due {ReminderText.LongDate(due)}. You will be reminded on {ReminderText.LongDate(remind)}.";
            }

            if (DueDate is null || (IsCustom && CustomDate is null))
                return string.Empty;
            var date = ReminderRules.ResolveReminderDate(DateOnly.FromDateTime(DueDate.Value), SelectedPreference.Value,
                CustomDate is { } custom ? DateOnly.FromDateTime(custom) : null, Today());
            return $"You will be reminded on {ReminderText.LongDate(date)}.";
        }
    }

    partial void OnSelectedPreferenceChanged(ReminderPreferenceOption value)
    {
        // Switching to "Custom date" starts from the due date, which is a better starting point than an empty field.
        if (value.Value == ReminderPreference.Custom && CustomDate is null && DueDate is { } due)
            CustomDate = due.Date;
    }

    partial void OnDueDateChanged(DateTime? value) => ErrorMessage = string.Empty;

    partial void OnCustomDateChanged(DateTime? value) => ErrorMessage = string.Empty;

    /// <summary>Empty form for a new reminder, using the default preference from Settings.</summary>
    public void Reset(string? supplier, ReminderPreference defaultPreference)
    {
        SupplierName = supplier ?? string.Empty;
        DueDate = null;
        CustomDate = null;
        SelectedPreference = ReminderPreferenceOption.For(defaultPreference);
        Notes = string.Empty;
        ErrorMessage = string.Empty;
    }

    /// <summary>Empty form for a new repeating reminder, using the default preference from Settings (a custom default becomes "on the due date").</summary>
    public void ResetRecurring(ReminderPreference defaultPreference)
    {
        Reset(null, ReminderPreference.OnDueDate);
        IsRecurring = true;
        SelectedRecurringPreference = ReminderPreferenceOption.Recurring.FirstOrDefault(o => o.Value == defaultPreference) ?? ReminderPreferenceOption.Recurring[0];
        Title = string.Empty;
        SelectedRecurrence = RecurrenceOption.For(RecurrenceType.Monthly);
        SelectedWeekday = DayOption.Weekdays[0];
        SelectedDayOfMonth = DayOption.DaysOfMonth[Today().Day - 1];
        _loadedDue = null;
    }

    /// <summary>Fills the form from a saved reminder.</summary>
    public void Load(PaymentReminder reminder)
    {
        IsVat = reminder.IsVat;
        IsRecurring = reminder.IsRecurring;
        if (reminder.IsRecurring)
        {
            Title = reminder.Subject;
            SelectedRecurrence = RecurrenceOption.For(reminder.Recurrence);
            if (reminder.RecurrenceDay is { } day)
            {
                if (reminder.Recurrence == RecurrenceType.Weekly)
                    SelectedWeekday = DayOption.Weekdays[day - 1];
                else
                    SelectedDayOfMonth = DayOption.DaysOfMonth[day - 1];
            }

            _loadedRecurrence = reminder.Recurrence;
            _loadedDay = reminder.RecurrenceDay;
            _loadedDue = reminder.DueDate;
            SelectedRecurringPreference = ReminderPreferenceOption.Recurring.FirstOrDefault(o => o.Value == reminder.ReminderPreference) ?? ReminderPreferenceOption.Recurring[0];
            Notes = reminder.Notes ?? string.Empty;
            ErrorMessage = string.Empty;
            return;
        }

        SupplierName = reminder.SupplierName ?? string.Empty;
        DueDate = reminder.DueDate.ToDateTime(TimeOnly.MinValue);
        CustomDate = reminder.ReminderPreference == ReminderPreference.Custom ? reminder.ReminderDate.ToDateTime(TimeOnly.MinValue) : null;
        SelectedPreference = ReminderPreferenceOption.For(reminder.ReminderPreference);
        Notes = reminder.Notes ?? string.Empty;
        ErrorMessage = string.Empty;
    }

    /// <summary>Validates; on failure the problems are shown in <see cref="ErrorMessage"/> and null is returned.</summary>
    public ReminderInput? TryBuildInput()
    {
        var input = IsRecurring
            ? new ReminderInput(null, SelectedRecurringPreference.Value, null, null, Notes, SelectedRecurrence.Value, SelectedDay, Title)
            : new ReminderInput(
            DueDate is { } due ? DateOnly.FromDateTime(due) : null,
            SelectedPreference.Value,
            CustomDate is { } custom ? DateOnly.FromDateTime(custom) : null,
            SupplierName,
            Notes);

        var errors = ReminderValidator.Validate(input);
        ErrorMessage = string.Join(" ", errors);
        return errors.Count == 0 ? input : null;
    }

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_clock.GetUtcNow(), _clock.LocalTimeZone).DateTime);
}
