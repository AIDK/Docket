using Docket.Core.Storage;

namespace Docket.Infrastructure.Storage;

public static class DataDirectoryInitializer
{
    /// <summary>Creates the data directory and its standard sub-folders if missing. Idempotent.</summary>
    public static void EnsureCreated(DataPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        foreach (var directory in paths.AllDirectories)
            Directory.CreateDirectory(directory);
    }
}
