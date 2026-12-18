namespace Docket.Core.Maintenance;

/// <summary>What a reset removed. <see cref="FoldersNotRemoved"/> counts folders that could not be deleted (for example, a file is open elsewhere).</summary>
public sealed record DataResetResult(int RemindersDeleted, int FoldersNotRemoved);
