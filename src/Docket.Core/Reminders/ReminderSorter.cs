using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>Orders reminders for the lists. Always a stable, total order (ties fall back to the id), so a refresh never shuffles rows.</summary>
public static class ReminderSorter
{
    public static IReadOnlyList<T> Sort<T>(IEnumerable<T> items, Func<T, PaymentReminder> reminderOf, ReminderSortKey key, bool descending)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(reminderOf);
        if (key == ReminderSortKey.Default)
            return [.. items]; // the service already ordered them; direction is not offered for Default

        var comparer = StringComparer.CurrentCultureIgnoreCase;
        IOrderedEnumerable<T> ordered = key switch
        {
            ReminderSortKey.DueDate => Order(items, i => reminderOf(i).DueDate, Comparer<DateOnly>.Default, descending),
            ReminderSortKey.ReceivedDate => Order(items, i => reminderOf(i).EmailReceivedDate ?? DateTime.MinValue, Comparer<DateTime>.Default, descending),
            ReminderSortKey.Supplier => Order(items, i => SupplierKey(reminderOf(i)), comparer, descending),
            ReminderSortKey.Subject => Order(items, i => reminderOf(i).Subject ?? string.Empty, comparer, descending),
            _ => throw new ArgumentOutOfRangeException(nameof(key), key, null),
        };

        return [.. ordered.ThenBy(i => reminderOf(i).Id)];
    }

    private static IOrderedEnumerable<T> Order<T, TKey>(IEnumerable<T> items, Func<T, TKey> key, IComparer<TKey> comparer, bool descending)
        => descending ? items.OrderByDescending(key, comparer) : items.OrderBy(key, comparer);

    // A VAT or repeating reminder has no supplier; the Supplier column shows its title, so that is what it sorts by.
    private static string SupplierKey(PaymentReminder r)
        => r.IsVat || r.IsRecurring ? r.Subject ?? string.Empty : new[] { r.SupplierName, r.SenderName, r.SenderEmail }.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? string.Empty;
}
