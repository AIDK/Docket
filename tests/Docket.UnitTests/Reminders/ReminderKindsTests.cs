using Docket.Core.Entities;
using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public class ReminderKindsTests
{
    private static PaymentReminder Email() => new() { Subject = "e" };
    private static PaymentReminder Vat() => new() { Subject = "v", VatPeriod = "202611" };
    private static PaymentReminder Recurring() => new() { Subject = "r", Recurrence = RecurrenceType.Weekly };

    [Fact]
    public void Matches_None_ShowsEverything()
    {
        Assert.All(new[] { Email(), Vat(), Recurring() }, r => Assert.True(ReminderKinds.Matches(r, ReminderKindFilter.None)));
    }

    [Fact]
    public void Matches_EachKind_ShowsOnlyThatKind()
    {
        Assert.True(ReminderKinds.Matches(Vat(), ReminderKindFilter.Vat));
        Assert.False(ReminderKinds.Matches(Email(), ReminderKindFilter.Vat));
        Assert.False(ReminderKinds.Matches(Recurring(), ReminderKindFilter.Vat));

        Assert.True(ReminderKinds.Matches(Recurring(), ReminderKindFilter.Recurring));
        Assert.False(ReminderKinds.Matches(Vat(), ReminderKindFilter.Recurring));
        Assert.False(ReminderKinds.Matches(Email(), ReminderKindFilter.Recurring));

        Assert.True(ReminderKinds.Matches(Email(), ReminderKindFilter.Standard));
        Assert.False(ReminderKinds.Matches(Vat(), ReminderKindFilter.Standard));
        Assert.False(ReminderKinds.Matches(Recurring(), ReminderKindFilter.Standard));
    }

    [Theory]
    [InlineData(ReminderKindFilter.None, ReminderKindFilter.Vat, ReminderKindFilter.Vat)]
    [InlineData(ReminderKindFilter.Vat, ReminderKindFilter.Recurring, ReminderKindFilter.Recurring)] // switches, never two at once
    [InlineData(ReminderKindFilter.Recurring, ReminderKindFilter.Standard, ReminderKindFilter.Standard)]
    [InlineData(ReminderKindFilter.Standard, ReminderKindFilter.Standard, ReminderKindFilter.None)] // second click clears
    [InlineData(ReminderKindFilter.Vat, ReminderKindFilter.Vat, ReminderKindFilter.None)]
    public void Toggle_ClickedFilter_SwitchesOrClears(ReminderKindFilter current, ReminderKindFilter clicked, ReminderKindFilter expected)
        => Assert.Equal(expected, ReminderKinds.Toggle(current, clicked));
}
