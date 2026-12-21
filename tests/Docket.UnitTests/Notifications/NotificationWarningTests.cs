using Docket.Core.Notifications;

namespace Docket.UnitTests.Notifications;

public class NotificationWarningTests
{
    [Theory]
    [InlineData(DoNotDisturbState.Off)]
    [InlineData(DoNotDisturbState.PossiblyOn)]
    [InlineData(DoNotDisturbState.Unknown)]
    public void Describe_WindowsBlocks_ReportsBlockedWhateverDoNotDisturbSays(DoNotDisturbState dnd)
        => Assert.Equal(NotificationWarning.Blocked, NotificationWarning.Describe(true, false, dnd));

    [Fact]
    public void Describe_EnabledAndPossiblyOn_UsesMayWording()
    {
        var text = NotificationWarning.Describe(true, true, DoNotDisturbState.PossiblyOn);
        Assert.Equal(NotificationWarning.MaybeHidden, text);
        Assert.Contains("may", text);
    }

    [Theory]
    [InlineData(DoNotDisturbState.Off)]
    [InlineData(DoNotDisturbState.Unknown)]
    public void Describe_EnabledAndNotInDoNotDisturb_IsEmpty(DoNotDisturbState dnd)
        => Assert.Equal(string.Empty, NotificationWarning.Describe(true, true, dnd));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Describe_SettingUnknown_IsEmpty(bool enabled)
        => Assert.Equal(string.Empty, NotificationWarning.Describe(false, enabled, DoNotDisturbState.PossiblyOn));

    [Theory]
    [InlineData(0u, DoNotDisturbState.Off)]
    [InlineData(1u, DoNotDisturbState.PossiblyOn)]
    [InlineData(2u, DoNotDisturbState.PossiblyOn)]
    [InlineData(7u, DoNotDisturbState.Unknown)]
    public void Parse_Value_MapsToState(uint value, DoNotDisturbState expected)
        => Assert.Equal(expected, DoNotDisturbParser.Parse(value));

    [Fact]
    public void Parse_Null_IsUnknown() => Assert.Equal(DoNotDisturbState.Unknown, DoNotDisturbParser.Parse(null));
}
