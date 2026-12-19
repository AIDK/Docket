namespace Docket.Core.Maintenance;

/// <summary>
/// A finished backup in the Backups folder. <see cref="Name"/> is its folder name and the handle used to restore it.
/// <see cref="IsAutomatic"/> tells the scheduled ones from those the person made with "Back up now".
/// </summary>
public sealed record BackupInfo(string Name, DateTime CreatedUtc, long SizeBytes, bool IsAutomatic = false);
