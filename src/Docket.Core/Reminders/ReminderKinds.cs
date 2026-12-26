using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>Rules for the VAT / Recurring / Standard filter buttons.</summary>
public static class ReminderKinds
{
    public static bool Matches(PaymentReminder reminder, ReminderKindFilter filter)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        return filter switch
        {
            ReminderKindFilter.None => true,
            ReminderKindFilter.Vat => reminder.IsVat,
            ReminderKindFilter.Recurring => reminder.IsRecurring,
            ReminderKindFilter.Standard => !reminder.IsVat && !reminder.IsRecurring,
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, null),
        };
    }

    /// <summary>One filter at a time: choosing another switches to it, choosing the active one again clears the filter.</summary>
    public static ReminderKindFilter Toggle(ReminderKindFilter current, ReminderKindFilter clicked)
        => clicked == ReminderKindFilter.None || clicked == current ? ReminderKindFilter.None : clicked;
}
