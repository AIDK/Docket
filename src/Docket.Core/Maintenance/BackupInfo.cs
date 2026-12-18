namespace Docket.Core.Maintenance;

/// <summary>A finished backup in the Backups folder. <see cref="Name"/> is its folder name and the handle used to restore it.</summary>
public sealed record BackupInfo(string Name, DateTime CreatedUtc, long SizeBytes);
