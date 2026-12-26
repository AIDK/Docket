using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>Plain validation of the registration and edit forms. Returns one message per problem; empty means valid.</summary>
public static class ReminderValidator
{
    public const int MaxSupplierLength = 500;
    public const int MaxNotesLength = 4000;

    public const int MaxTitleLength = 998;

    public static IReadOnlyList<string> Validate(ReminderInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Recurrence != RecurrenceType.None)
            return ValidateRecurring(input);

        var errors = new List<string>();

        if (input.DueDate is null)
            errors.Add("Enter the payment due date.");

        if (!Enum.IsDefined(input.Preference))
        {
            errors.Add("Choose when to be reminded.");
        }
        else if (input.Preference == ReminderPreference.Custom)
        {
            if (input.CustomReminderDate is null)
                errors.Add("Enter the reminder date.");
            else if (input.DueDate is { } due && input.CustomReminderDate > due)
                errors.Add("The reminder date cannot be after the due date.");
        }

        if (input.SupplierName is { Length: > MaxSupplierLength })
            errors.Add($"Supplier name can be at most {MaxSupplierLength} characters.");

        if (input.Notes is { Length: > MaxNotesLength })
            errors.Add($"Notes can be at most {MaxNotesLength} characters.");

        return errors;
    }

    public const int MaxVatPartLength = 200;

    /// <summary>Validation for a VAT reminder created from the workbook. A custom reminder date is not offered there, because one choice covers a whole batch.</summary>
    public static IReadOnlyList<string> ValidateVat(VatReminderInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(input.Code))
            errors.Add("A customer code is missing.");
        else if (input.Code.Trim().Length > MaxVatPartLength)
            errors.Add($"A customer code can be at most {MaxVatPartLength} characters.");
        if (string.IsNullOrWhiteSpace(input.Name))
            errors.Add("A customer name is missing.");
        else if (input.Name.Trim().Length > MaxTitleLength - MaxVatPartLength - 10)
            errors.Add("A customer name is too long.");
        if (string.IsNullOrWhiteSpace(input.Period) || input.Period.Trim().Length > 20)
            errors.Add("The VAT period is missing or too long.");
        if (input.DueDate is null)
            errors.Add($"Enter the due date for {Describe(input)}.");
        if (!Enum.IsDefined(input.Preference) || input.Preference == ReminderPreference.Custom)
            errors.Add("Choose when to be reminded (not a custom date).");
        return errors;
    }

    private static string Describe(VatReminderInput input) => $"({input.Code?.Trim()}) {input.Name?.Trim()}";

    private static List<string> ValidateRecurring(ReminderInput input)
    {
        var errors = new List<string>();

        if (!Enum.IsDefined(input.Recurrence))
            errors.Add("Choose how often the reminder repeats.");
        else if (!RecurrenceSchedule.IsValidDay(input.Recurrence, input.RecurrenceDay))
            errors.Add(input.Recurrence == RecurrenceType.Weekly ? "Choose the day of the week." : "Enter a day of the month from 1 to 31.");

        if (string.IsNullOrWhiteSpace(input.Title))
            errors.Add("Enter a title.");
        else if (input.Title.Trim().Length > MaxTitleLength)
            errors.Add($"The title can be at most {MaxTitleLength} characters.");

        if (!Enum.IsDefined(input.Preference))
        {
            errors.Add("Choose when to be reminded.");
        }
        else if (input.Preference == ReminderPreference.Custom)
        {
            errors.Add("A repeating reminder cannot use a custom reminder date.");
        }
        else if (input.Recurrence == RecurrenceType.Weekly && input.Preference == ReminderPreference.SevenDaysBefore)
        {
            errors.Add("A weekly reminder cannot be sent 7 days before; that would be the day it was last due.");
        }

        if (input.Notes is { Length: > MaxNotesLength })
            errors.Add($"Notes can be at most {MaxNotesLength} characters.");

        return errors;
    }
}
