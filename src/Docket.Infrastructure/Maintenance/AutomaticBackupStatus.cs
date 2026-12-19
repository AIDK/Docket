using Docket.Core.Maintenance;

namespace Docket.Infrastructure.Maintenance;

/// <summary>Shared between the scheduled backup job (writes) and the Settings page (reads).</summary>
public sealed class AutomaticBackupStatus : IAutomaticBackupStatus
{
    private int _failures;

    public int ConsecutiveFailures => Volatile.Read(ref _failures);

    internal void RecordSuccess() => Volatile.Write(ref _failures, 0);

    internal int RecordFailure() => Interlocked.Increment(ref _failures);
}
