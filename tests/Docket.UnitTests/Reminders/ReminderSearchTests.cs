using Docket.Core.Entities;
using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class ReminderSearchTests
{
    private static PaymentReminder Reminder() => new()
    {
        Subject = "December Supplier Statement",
        SupplierName = "Acme Supplies",
        SenderName = "Jo Bloggs",
        SenderEmail = "jo@acme.example",
    };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Matches_EmptyTerm_MatchesEverything(string? term) => Assert.True(ReminderSearch.Matches(Reminder(), term));

    [Theory]
    [InlineData("statement")]
    [InlineData("ACME")]
    [InlineData("bloggs")]
    [InlineData("jo@acme")]
    [InlineData("acme  december")]
    public void Matches_WordsInAnyField_ReturnsTrue(string term) => Assert.True(ReminderSearch.Matches(Reminder(), term));

    [Theory]
    [InlineData("invoice")]
    [InlineData("acme january")]
    public void Matches_WordMissing_ReturnsFalse(string term) => Assert.False(ReminderSearch.Matches(Reminder(), term));

    [Fact]
    public void Matches_NullFields_DoesNotThrow()
        => Assert.False(ReminderSearch.Matches(new PaymentReminder { Subject = "x" }, "acme"));
}
