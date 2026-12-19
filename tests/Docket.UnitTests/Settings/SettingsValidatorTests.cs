using Docket.Core.Entities;
using Docket.Core.Settings;

namespace Docket.UnitTests.Settings;

public class SettingsValidatorTests
{
    [Fact]
    public void Validate_DefaultSettings_NoErrors()
        => Assert.Empty(SettingsValidator.Validate(new AppSettings()));

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(366)]
    public void Validate_LongOverdueDaysOutOfRange_ReturnsError(int days)
    {
        var errors = SettingsValidator.Validate(new AppSettings { LongOverdueDays = days });
        Assert.Single(errors);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    [InlineData(365)]
    public void Validate_LongOverdueDaysInRange_NoErrors(int days)
        => Assert.Empty(SettingsValidator.Validate(new AppSettings { LongOverdueDays = days }));

    [Fact]
    public void Validate_CheckIntervalTooSmall_ReturnsError()
        => Assert.Single(SettingsValidator.Validate(new AppSettings { CheckIntervalSeconds = 1 }));

    [Fact]
    public void Validate_BackupRetentionZero_ReturnsError()
        => Assert.Single(SettingsValidator.Validate(new AppSettings { BackupRetentionCount = 0 }));

    [Fact]
    public void Validate_UnknownReminderPreference_ReturnsError()
        => Assert.Single(SettingsValidator.Validate(new AppSettings { DefaultReminderPreference = (ReminderPreference)999 }));

    [Fact]
    public void Validate_MultipleProblems_ReturnsOneMessageEach()
    {
        var errors = SettingsValidator.Validate(new AppSettings { LongOverdueDays = 0, CheckIntervalSeconds = 0 });
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void Validate_NullSettings_Throws()
        => Assert.Throws<ArgumentNullException>(() => SettingsValidator.Validate(null!));

    [Fact]
    public void Validate_UnknownAccent_ReturnsError()
        => Assert.Single(SettingsValidator.Validate(new AppSettings { AccentId = "magenta" }));

    [Theory]
    [InlineData("teal")]
    [InlineData("Lavender")]
    public void Validate_KnownAccent_NoErrors(string id)
        => Assert.Empty(SettingsValidator.Validate(new AppSettings { AccentId = id }));

    [Theory]
    [InlineData(DayOfWeek.Monday)]
    [InlineData(DayOfWeek.Friday)]
    public void Validate_AutoBackupDayMondayOrFriday_NoErrors(DayOfWeek day)
        => Assert.Empty(SettingsValidator.Validate(new AppSettings { AutoBackupDay = day }));

    [Fact]
    public void Validate_AutoBackupDayOtherThanMondayOrFriday_ReturnsError()
        => Assert.Single(SettingsValidator.Validate(new AppSettings { AutoBackupDay = DayOfWeek.Wednesday }));

    [Fact]
    public void Validate_DefaultSettings_AutomaticBackupsOnOnMonday()
    {
        var s = new AppSettings();
        Assert.True(s.AutoBackupEnabled);
        Assert.Equal(DayOfWeek.Monday, s.AutoBackupDay);
    }
}
