using System.Globalization;

namespace Docket.Core.Settings;

/// <summary>Turns the text typed on the Settings page into validated settings. No UI types, so it is unit tested.</summary>
public static class SettingsInputParser
{
    public const string NotifyTimeFormat = "HH:mm";

    public static bool TryBuild(
        AppSettings current,
        string? notifyTimeText,
        string? longOverdueDaysText,
        out AppSettings result,
        out IReadOnlyList<string> errors,
        string? backupsToKeepText = null)
    {
        ArgumentNullException.ThrowIfNull(current);

        result = current.Clone();
        var problems = new List<string>();

        if (TimeOnly.TryParseExact(notifyTimeText?.Trim(), NotifyTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            result.NotifyTime = time;
        else
            problems.Add("Enter the reminder time as hours and minutes, for example 09:00.");

        if (int.TryParse(longOverdueDaysText?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var days))
            result.LongOverdueDays = days;
        else
            problems.Add("Enter the number of overdue days as a whole number, for example 30.");

        // null = the page has no such field (older callers): keep the stored value.
        if (backupsToKeepText is not null)
        {
            if (int.TryParse(backupsToKeepText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var keep))
                result.BackupRetentionCount = keep;
            else
                problems.Add("Enter the number of backups to keep as a whole number, for example 10.");
        }

        if (problems.Count == 0)
            problems.AddRange(SettingsValidator.Validate(result));

        errors = problems;
        return problems.Count == 0;
    }
}
