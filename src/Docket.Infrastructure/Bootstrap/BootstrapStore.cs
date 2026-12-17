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

    /// <summary>Name of the environment variable that moves the whole Docket root (tooling and tests only).</summary>
    public const string RootOverrideVariable = "DOCKET_ROOT";

    /// <summary>
    /// The standard locations: <c>%LocalAppData%\Docket\bootstrap.json</c>, data in <c>...\Docket\Data</c>.
    /// If the <c>DOCKET_ROOT</c> environment variable holds an absolute path, that folder is used instead, so screenshot
    /// and test tooling can run the app without touching the user's real data.
    /// </summary>
    public static BootstrapStore CreateDefault() => CreateDefault(Environment.GetEnvironmentVariable(RootOverrideVariable));

    /// <exception cref="ArgumentException">The override is set but is not an absolute path.</exception>
    public static BootstrapStore CreateDefault(string? rootOverride)
    {
        string root;
        if (string.IsNullOrWhiteSpace(rootOverride))
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Docket");
        else if (Path.IsPathFullyQualified(rootOverride))
            root = rootOverride;
        else
            throw new ArgumentException($"{RootOverrideVariable} must be an absolute path.", nameof(rootOverride));

        return new BootstrapStore(Path.Combine(root, "bootstrap.json"), Path.Combine(root, "Data"));
    }

    /// <exception cref="BootstrapFileException">The file exists but is damaged, locked or holds a relative path.</exception>
    public string GetDataDirectory()
    {
        if (!File.Exists(_filePath))
            return _defaultDataDirectory;

        BootstrapModel? model;
        try
        {
            using var stream = File.OpenRead(_filePath);
            model = JsonSerializer.Deserialize<BootstrapModel>(stream);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new BootstrapFileException(
                $"Docket could not read its settings file ({_filePath}). It may be damaged or in use by another program. " +
                "Your emails and reminders have not been touched. Close other programs that may be using the file and start Docket again. " +
                "Do not delete or rename it unless you know your data is in the default folder: without it Docket would open an empty database there.",
                ex);
        }

        var configured = model?.DataDirectory;
        if (string.IsNullOrWhiteSpace(configured))
            return _defaultDataDirectory;

        if (!Path.IsPathFullyQualified(configured))
            throw new BootstrapFileException(
                $"Docket's settings file ({_filePath}) points to a folder that is not a full path. Your data has not been touched. Correct or remove the file and start Docket again.");

        return configured;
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
