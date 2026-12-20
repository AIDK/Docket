using System.Diagnostics;
using System.IO;
using System.Reflection;
using Docket.Core.Storage;
using Docket.Infrastructure.Guide;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.Presentation;

/// <summary>Opens the How To guide that is built into the exe: writes it under the data folder (Guide) and hands it to the default browser. Opened only when the person asks.</summary>
public sealed class ShellGuideOpener : IGuideOpener
{
    /// <summary>Name of the embedded resource (see the csproj).</summary>
    public const string ResourceName = "Docket.Guide.how-to.html";

    private readonly GuideFileStore _store;
    private readonly ILogger<ShellGuideOpener> _logger;

    public ShellGuideOpener(DataPaths paths, ILoggerFactory loggerFactory)
    {
        _store = new GuideFileStore(Path.Combine(paths.Root, "Guide"), loggerFactory.CreateLogger<GuideFileStore>());
        _logger = loggerFactory.CreateLogger<ShellGuideOpener>();
    }

    public async Task<string?> OpenAsync()
    {
        string path;
        try
        {
            var assembly = typeof(ShellGuideOpener).Assembly;
            // "1.2.0+<commit>" becomes "1.2.0", so the file name (and the browser's remembered light/dark choice) is stable per release.
            var version = (assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? assembly.GetName().Version?.ToString() ?? "current").Split('+')[0];
            path = await _store.EnsureAsync(version, () =>
                assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Preparing the How To guide failed.");
            return "Docket could not prepare the How To guide. Please try again, and send the log if it keeps happening.";
        }

        try
        {
            using var process = await Task.Run(() => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }));
            _logger.LogInformation("Opened the How To guide {Path} with the shell.", path);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Opening the How To guide {Path} failed.", path);
            return "Windows could not open the guide. There may be no web browser set up for .html files.";
        }
    }
}
