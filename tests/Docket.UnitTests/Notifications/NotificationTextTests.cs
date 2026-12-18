using Docket.Core.Entities;
using Docket.Core.Notifications;

namespace Docket.UnitTests.Notifications;

public sealed class NotificationTextTests
{
    private static NotificationItem Item(int days, string? supplier = "Acme Supplies", string subject = "December statement")
        => new(Guid.NewGuid(), NotificationType.Reminder, subject, supplier, new DateOnly(2026, 12, 20), days);

    [Theory]
    [InlineData(0, "Due today")]
    [InlineData(1, "Due tomorrow")]
    [InlineData(3, "Due in 3 days")]
    [InlineData(-1, "Overdue by 1 day")]
    [InlineData(-2, "Overdue by 2 days")]
    public void DueText_DaysUntilDue_UsesPlainWording(int days, string expected)
        => Assert.Equal(expected, NotificationText.DueText(days));

    [Fact]
    public void Title_SupplierKnown_IsTheSupplier()
        => Assert.Equal("Acme Supplies", NotificationText.Title(Item(1, supplier: "  Acme Supplies ")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Title_NoSupplier_UsesAGenericTitle(string? supplier)
        => Assert.Equal(NotificationText.FallbackTitle, NotificationText.Title(Item(1, supplier)));

    [Fact]
    public void Subject_Empty_SaysSo()
        => Assert.Equal("(no subject)", NotificationText.Subject(Item(1, subject: " ")));

    [Fact]
    public void DueLine_Overdue_NamesTheDaysAndTheDate()
    {
        var line = NotificationText.DueLine(Item(-2));

        Assert.StartsWith("Overdue by 2 days. Due ", line);
        Assert.Contains("2026", line);
    }

    [Fact]
    public void DigestTitle_UsesTheCount()
    {
        Assert.Equal("4 payments need attention", NotificationText.DigestTitle(4));
        Assert.Equal("1 payment needs attention", NotificationText.DigestTitle(1));
    }

    [Fact]
    public void DigestSummary_CountsByKind_AndNeverNamesASubject()
    {
        var items = new[] { Item(-3, subject: "SECRET-SUBJECT"), Item(-1), Item(0), Item(2), Item(5) };

        var summary = NotificationText.DigestSummary(items);

        Assert.Equal("2 overdue, 1 due today, 2 coming up", summary);
        Assert.DoesNotContain("SECRET", summary);
    }
}
