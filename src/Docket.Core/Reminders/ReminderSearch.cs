using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>Search on the lists. Every word typed must appear in the subject, supplier or sender (name or address), in any order, ignoring case.</summary>
public static class ReminderSearch
{
    public static bool Matches(PaymentReminder reminder, string? term)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        if (string.IsNullOrWhiteSpace(term))
            return true;

        string?[] fields = [reminder.Subject, reminder.SupplierName, reminder.SenderName, reminder.SenderEmail];
        foreach (var word in term.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!fields.Any(f => f is not null && f.Contains(word, StringComparison.CurrentCultureIgnoreCase)))
                return false;
        }

        return true;
    }
}
