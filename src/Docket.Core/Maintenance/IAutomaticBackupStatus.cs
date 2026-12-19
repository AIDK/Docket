namespace Docket.Core.Maintenance;

/// <summary>What the scheduled backup job has done since Docket started, for the Settings page.</summary>
public interface IAutomaticBackupStatus
{
    /// <summary>Failed attempts in a row since the last success. Zero when the last attempt worked or none was needed.</summary>
    int ConsecutiveFailures { get; }
}
