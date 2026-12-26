using Docket.Core.Notifications;
using Docket.Core.Reminders;

namespace Docket.UnitTests.Notifications;

public sealed class NotificationActionTests
{
    private static readonly Guid Id = Guid.Parse("3f2c0f6e-5d2a-4b6e-9c0e-0b8f6f1a2d3c");

    [Fact]
    public void TryParse_Open_WithoutReminder_Works()
    {
        Assert.True(NotificationAction.TryParse("open", null, null, out var action));
        Assert.Equal(new NotificationAction(NotificationActionKind.Open, null), action);
    }

    [Fact]
    public void TryParse_Open_WithReminder_KeepsTheId()
    {
        Assert.True(NotificationAction.TryParse("open", Id.ToString(), null, out var action));
        Assert.Equal(Id, action!.ReminderId);
    }

    [Fact]
    public void TryParse_MarkReceived_NeedsAReminder()
    {
        Assert.False(NotificationAction.TryParse("received", null, null, out _));
        Assert.True(NotificationAction.TryParse("received", Id.ToString(), null, out var action));
        Assert.Equal(NotificationActionKind.MarkReceived, action!.Kind);
        Assert.Equal(Id, action.ReminderId);
    }

    [Fact]
    public void ValueOf_MarkReceived_RoundTripsThroughTryParse()
    {
        Assert.True(NotificationAction.TryParse(NotificationAction.ValueOf(NotificationActionKind.MarkReceived), Id.ToString(), null, out var action));
        Assert.Equal(NotificationActionKind.MarkReceived, action!.Kind);
    }

    [Fact]
    public void TryParse_MarkPaid_NeedsAReminder()
    {
        Assert.False(NotificationAction.TryParse("paid", null, null, out _));
        Assert.True(NotificationAction.TryParse("paid", Id.ToString(), null, out var action));
        Assert.Equal(NotificationActionKind.MarkPaid, action!.Kind);
    }

    [Theory]
    [InlineData(null, SnoozeOption.Tomorrow)]
    [InlineData("", SnoozeOption.Tomorrow)]
    [InlineData("tomorrow", SnoozeOption.Tomorrow)]
    [InlineData("3days", SnoozeOption.InThreeDays)]
    [InlineData("1week", SnoozeOption.InOneWeek)]
    public void TryParse_Snooze_MapsTheChoice(string? choice, SnoozeOption expected)
    {
        Assert.True(NotificationAction.TryParse("snooze", Id.ToString(), choice, out var action));
        Assert.Equal(expected, action!.Snooze);
    }

    [Fact]
    public void TryParse_Snooze_UnknownChoice_IsRejectedRatherThanGuessed()
        => Assert.False(NotificationAction.TryParse("snooze", Id.ToString(), "next-year", out _));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("delete", "3f2c0f6e-5d2a-4b6e-9c0e-0b8f6f1a2d3c")]
    [InlineData("paid", "not-a-guid")]
    public void TryParse_UnknownActionOrBadId_IsRejected(string? action, string? reminder)
        => Assert.False(NotificationAction.TryParse(action, reminder, null, out _));

    [Fact]
    public void ValueAndChoice_RoundTripThroughTryParse()
    {
        foreach (var option in Enum.GetValues<SnoozeOption>())
        {
            Assert.True(NotificationAction.TryParse(
                NotificationAction.ValueOf(NotificationActionKind.Snooze), Id.ToString(), NotificationAction.ChoiceOf(option), out var action));
            Assert.Equal(option, action!.Snooze);
        }

        foreach (var kind in new[] { NotificationActionKind.Open, NotificationActionKind.MarkPaid })
        {
            Assert.True(NotificationAction.TryParse(NotificationAction.ValueOf(kind), Id.ToString(), null, out var action));
            Assert.Equal(kind, action!.Kind);
        }
    }

    [Fact]
    public void TryParse_MarkPaidWithDueDate_CarriesTheExpectedDate()
    {
        var id = Guid.NewGuid();

        var ok = NotificationAction.TryParse("paid", id.ToString(), null, out var action, "2026-12-22");

        Assert.True(ok);
        Assert.Equal(new DateOnly(2026, 12, 22), action!.ExpectedDue);
    }

    [Fact]
    public void TryParse_MarkPaidWithBadDueDate_IgnoresIt()
    {
        var ok = NotificationAction.TryParse("paid", Guid.NewGuid().ToString(), null, out var action, "not a date");

        Assert.True(ok);
        Assert.Null(action!.ExpectedDue);
    }
}
