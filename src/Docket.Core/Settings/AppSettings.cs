using Docket.Core.Appearance;
using Docket.Core.Entities;

namespace Docket.Core.Settings;

/// <summary>User settings, persisted as a single row. Some members are used only by later milestones.</summary>
public class AppSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    /// <summary>Local time of day at which reminders fire.</summary>
    public TimeOnly NotifyTime { get; set; } = new(9, 0);

    /// <summary>Days overdue after which the "Still need to pay this?" prompt appears.</summary>
    public int LongOverdueDays { get; set; } = 30;

    public ReminderPreference DefaultReminderPreference { get; set; } = ReminderPreference.OnDueDate;
    public int CheckIntervalSeconds { get; set; } = 60;
    public bool StartWithWindows { get; set; }
    public bool StartMinimised { get; set; }
    public int BackupRetentionCount { get; set; } = 10;

    /// <summary>Id of the chosen accent colour (see <see cref="AccentPalette"/>).</summary>
    public string AccentId { get; set; } = AccentPalette.DefaultId;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}
