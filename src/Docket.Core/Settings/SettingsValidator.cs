using Docket.Core.Appearance;
using Docket.Core.Maintenance;

namespace Docket.Core.Settings;

/// <summary>Plain validation of settings values. Returns one message per problem; empty means valid.</summary>
public static class SettingsValidator
{
    public const int MinLongOverdueDays = 1;
    public const int MaxLongOverdueDays = 365;
    public const int MinCheckIntervalSeconds = 10;
    public const int MaxCheckIntervalSeconds = 3600;
    public const int MinBackupRetention = 1;
    public const int MaxBackupRetention = 100;
    public const int MaxPathLength = 1000;

    public static IReadOnlyList<string> Validate(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var errors = new List<string>();

        if (settings.LongOverdueDays is < MinLongOverdueDays or > MaxLongOverdueDays)
            errors.Add($"Days overdue before the prompt must be between {MinLongOverdueDays} and {MaxLongOverdueDays}.");

        if (settings.CheckIntervalSeconds is < MinCheckIntervalSeconds or > MaxCheckIntervalSeconds)
            errors.Add($"Check interval must be between {MinCheckIntervalSeconds} and {MaxCheckIntervalSeconds} seconds.");

        if (settings.BackupRetentionCount is < MinBackupRetention or > MaxBackupRetention)
            errors.Add($"Backups to keep must be between {MinBackupRetention} and {MaxBackupRetention}.");

        if (!BackupSchedule.IsAllowedDay(settings.AutoBackupDay))
            errors.Add("The automatic backup day must be Monday or Friday.");

        if (!AccentPalette.IsKnown(settings.AccentId))
            errors.Add("The accent colour is not one of the available colours.");

        if (settings.VatWorkbookPath is { Length: > MaxPathLength })
            errors.Add($"The VAT workbook path can be at most {MaxPathLength} characters.");

        if (!Enum.IsDefined(settings.DefaultReminderPreference))
            errors.Add("Default reminder preference is not a known value.");

        return errors;
    }
}
