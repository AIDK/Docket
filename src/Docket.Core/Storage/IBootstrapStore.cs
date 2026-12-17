namespace Docket.Core.Storage;

/// <summary>
/// Locates the data directory. The path cannot live only in the database it locates, so it is kept
/// in a small bootstrap file outside the data directory.
/// </summary>
public interface IBootstrapStore
{
    /// <summary>Returns the configured data directory, or the default when none is configured.</summary>
    string GetDataDirectory();

    void SetDataDirectory(string dataDirectory);
}
