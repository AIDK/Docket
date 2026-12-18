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

    public bool IsCustom => SelectedPreference.Value == ReminderPreference.Custom;
    public bool HasError => ErrorMessage.Length > 0;

    /// <summary>"You will be reminded on …", so the person sees what an offset means before saving.</summary>
    public string ReminderPreview
    {
        get
        {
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

    /// <summary>Fills the form from a saved reminder.</summary>
    public void Load(PaymentReminder reminder)
    {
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
        var input = new ReminderInput(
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
