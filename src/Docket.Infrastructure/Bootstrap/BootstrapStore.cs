using System.Text.Json;
using Docket.Core.Storage;

namespace Docket.Infrastructure.Bootstrap;

/// <summary>Reads and writes <c>bootstrap.json</c>, which records where the data directory is.</summary>
public sealed class BootstrapStore : IBootstrapStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _filePath;
    private readonly string _defaultDataDirectory;

    public BootstrapStore(string filePath, string defaultDataDirectory)
    {
        _filePath = filePath;
        _defaultDataDirectory = defaultDataDirectory;
    }

    /// <summary>The standard locations: <c>%LocalAppData%\Docket\bootstrap.json</c>, data in <c>...\Docket\Data</c>.</summary>
    public static BootstrapStore CreateDefault()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Docket");
        return new BootstrapStore(Path.Combine(root, "bootstrap.json"), Path.Combine(root, "Data"));
    }

    public string GetDataDirectory()
    {
        if (!File.Exists(_filePath))
            return _defaultDataDirectory;

        try
        {
            using var stream = File.OpenRead(_filePath);
            var model = JsonSerializer.Deserialize<BootstrapModel>(stream);
            var configured = model?.DataDirectory;
            return !string.IsNullOrWhiteSpace(configured) && Path.IsPathFullyQualified(configured)
                ? configured
                : _defaultDataDirectory;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // A damaged bootstrap file must not stop the app from starting; fall back to the default.
            return _defaultDataDirectory;
        }
    }

    public void SetDataDirectory(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory) || !Path.IsPathFullyQualified(dataDirectory))
            throw new ArgumentException("Data directory must be an absolute path.", nameof(dataDirectory));

        var directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);

        // Write to a temp file then replace, so a crash never leaves a half-written bootstrap file.
        var temp = _filePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new BootstrapModel { DataDirectory = dataDirectory }, JsonOptions));
        File.Move(temp, _filePath, overwrite: true);
    }

    private sealed class BootstrapModel
    {
        public string? DataDirectory { get; set; }
    }
}
