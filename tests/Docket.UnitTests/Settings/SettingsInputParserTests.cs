using Docket.Core.Settings;

namespace Docket.UnitTests.Settings;

public class SettingsInputParserTests
{
    [Fact]
    public void TryBuild_ValidInput_AppliesValuesAndKeepsOthers()
    {
        var current = new AppSettings { StartMinimised = true, KeepNoticesOnScreen = true };

        var ok = SettingsInputParser.TryBuild(current, "08:30", "45", out var result, out var errors);

        Assert.True(ok);
        Assert.Empty(errors);
        Assert.Equal(new TimeOnly(8, 30), result.NotifyTime);
        Assert.Equal(45, result.LongOverdueDays);
        Assert.True(result.StartMinimised);
        Assert.True(result.KeepNoticesOnScreen);
    }

    [Fact]
    public void TryBuild_ValidInput_DoesNotMutateCurrent()
    {
        var current = new AppSettings();
        SettingsInputParser.TryBuild(current, "08:30", "45", out _, out _);
        Assert.Equal(new TimeOnly(9, 0), current.NotifyTime);
        Assert.Equal(30, current.LongOverdueDays);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("9am")]
    [InlineData("25:00")]
    [InlineData("08:60")]
    [InlineData(null)]
    public void TryBuild_BadTime_ReturnsFalseWithMessage(string? time)
    {
        var ok = SettingsInputParser.TryBuild(new AppSettings(), time, "30", out _, out var errors);
        Assert.False(ok);
        Assert.Single(errors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-3")]
    [InlineData("2.5")]
    [InlineData(null)]
    public void TryBuild_BadDays_ReturnsFalseWithMessage(string? days)
    {
        var ok = SettingsInputParser.TryBuild(new AppSettings(), "09:00", days, out _, out var errors);
        Assert.False(ok);
        Assert.Single(errors);
    }

    [Fact]
    public void TryBuild_DaysOutOfRange_ReturnsValidatorMessage()
    {
        var ok = SettingsInputParser.TryBuild(new AppSettings(), "09:00", "0", out _, out var errors);
        Assert.False(ok);
        Assert.Single(errors);
    }

    [Fact]
    public void TryBuild_SurroundingWhitespace_IsTrimmed()
    {
        var ok = SettingsInputParser.TryBuild(new AppSettings(), " 07:05 ", " 12 ", out var result, out _);
        Assert.True(ok);
        Assert.Equal(new TimeOnly(7, 5), result.NotifyTime);
        Assert.Equal(12, result.LongOverdueDays);
    }

    [Fact]
    public void TryBuild_BackupsToKeepGiven_IsParsed()
    {
        var ok = SettingsInputParser.TryBuild(new AppSettings(), "09:00", "30", out var result, out _, "25");

        Assert.True(ok);
        Assert.Equal(25, result.BackupRetentionCount);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("101")]
    public void TryBuild_BackupsToKeepInvalid_ReturnsFalse(string text)
        => Assert.False(SettingsInputParser.TryBuild(new AppSettings(), "09:00", "30", out _, out _, text));

    [Fact]
    public void TryBuild_BackupsToKeepOmitted_KeepsTheStoredValue()
    {
        var current = new AppSettings { BackupRetentionCount = 7 };

        SettingsInputParser.TryBuild(current, "09:00", "30", out var result, out _);

        Assert.Equal(7, result.BackupRetentionCount);
    }
}
