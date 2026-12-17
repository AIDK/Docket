namespace Docket.Core.Storage;

/// <summary>
/// Locates the data directory. The path cannot live only in the database it locates, so it is kept
/// in a small bootstrap file outside the data directory.
/// </summary>
public interface IBootstrapStore
{
    /// <summary>Returns the configured data directory, or the default when there is no bootstrap file. Throws <see cref="BootstrapFileException"/> when the file exists but cannot be used.</summary>
    string GetDataDirectory();

    void SetDataDirectory(string dataDirectory);
}
