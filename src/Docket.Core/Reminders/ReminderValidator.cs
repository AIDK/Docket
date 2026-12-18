using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>Plain validation of the registration and edit forms. Returns one message per problem; empty means valid.</summary>
public static class ReminderValidator
{
    public const int MaxSupplierLength = 500;
    public const int MaxNotesLength = 4000;

    public static IReadOnlyList<string> Validate(ReminderInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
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
}
