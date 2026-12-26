using Docket.Core.Entities;
using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class ReminderSorterTests
{
    private static PaymentReminder R(string subject, DateOnly due, string? supplier = null, DateTime? received = null)
        => new() { Id = Guid.NewGuid(), Subject = subject, DueDate = due, SupplierName = supplier, EmailReceivedDate = received };

    private static string[] Subjects(IEnumerable<PaymentReminder> items) => [.. items.Select(r => r.Subject)];

    [Fact]
    public void Sort_Default_KeepsOriginalOrder()
    {
        var items = new[] { R("b", new DateOnly(2026, 1, 2)), R("a", new DateOnly(2026, 1, 1)) };
        Assert.Equal(["b", "a"], Subjects(ReminderSorter.Sort(items, r => r, ReminderSortKey.Default, descending: true)));
    }

    [Fact]
    public void Sort_DueDate_AscendingAndDescending()
    {
        var items = new[] { R("b", new DateOnly(2026, 1, 2)), R("a", new DateOnly(2026, 1, 1)), R("c", new DateOnly(2026, 1, 3)) };
        Assert.Equal(["a", "b", "c"], Subjects(ReminderSorter.Sort(items, r => r, ReminderSortKey.DueDate, false)));
        Assert.Equal(["c", "b", "a"], Subjects(ReminderSorter.Sort(items, r => r, ReminderSortKey.DueDate, true)));
    }

    [Fact]
    public void Sort_Supplier_IgnoresCaseAndFallsBackToSender()
    {
        var items = new[] { R("1", default, "beta"), R("2", default, "Alpha"), new PaymentReminder { Id = Guid.NewGuid(), Subject = "3", SenderName = "Carl" } };
        Assert.Equal(["2", "1", "3"], Subjects(ReminderSorter.Sort(items, r => r, ReminderSortKey.Supplier, false)));
    }

    [Fact]
    public void Sort_ReceivedDate_PutsUnknownFirstWhenAscending()
    {
        var items = new[] { R("new", default, received: new DateTime(2026, 5, 1)), R("unknown", default), R("old", default, received: new DateTime(2026, 1, 1)) };
        Assert.Equal(["unknown", "old", "new"], Subjects(ReminderSorter.Sort(items, r => r, ReminderSortKey.ReceivedDate, false)));
    }

    [Fact]
    public void Sort_EqualKeys_IsStableByIdSoRefreshDoesNotShuffle()
    {
        var items = new[] { R("x", new DateOnly(2026, 1, 1)), R("y", new DateOnly(2026, 1, 1)), R("z", new DateOnly(2026, 1, 1)) };
        var first = Subjects(ReminderSorter.Sort(items, r => r, ReminderSortKey.DueDate, false));
        var second = Subjects(ReminderSorter.Sort(items.Reverse(), r => r, ReminderSortKey.DueDate, false));
        Assert.Equal(first, second);
    }

    [Fact]
    public void Sort_Supplier_VatAndRecurringRemindersSortByTheirTitle()
    {
        var vat = R("(B1) Beta", new DateOnly(2026, 1, 1)); vat.VatPeriod = "202611";
        var rec = R("Annual fee", new DateOnly(2026, 1, 1)); rec.Recurrence = RecurrenceType.Monthly;
        var email = R("Fwd: statement", new DateOnly(2026, 1, 1), supplier: "Charlie Co");

        var sorted = ReminderSorter.Sort(new[] { email, vat, rec }, r => r, ReminderSortKey.Supplier, false);

        Assert.Equal(["(B1) Beta", "Annual fee", "Fwd: statement"], Subjects(sorted));
    }
}
