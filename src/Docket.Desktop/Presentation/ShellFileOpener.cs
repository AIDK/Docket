using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using Docket.Core.Import;
using Docket.Core.Storage;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.Presentation;

/// <summary>Opens stored emails and attachments through the Windows shell. The path must stay under the data folder; the file is never changed.</summary>
public sealed class ShellFileOpener : IFileOpener
{
    private readonly DataPaths _paths;
    private readonly ILogger<ShellFileOpener> _logger;

    public ShellFileOpener(DataPaths paths, ILogger<ShellFileOpener> logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public async Task<string?> OpenAsync(string relativePath, string displayName)
    {
        string full;
        try
        {
            full = SafeFileName.CombineUnder(_paths.Root, relativePath);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            _logger.LogWarning(ex, "Refused to open {Name}: its stored path {Path} is not under the data folder.", displayName, relativePath);
            return "This file is not stored where Docket expects it, so it was not opened.";
        }

        if (!await Task.Run(() => File.Exists(full)))
        {
            _logger.LogWarning("Cannot open {Name}: the stored file {Path} does not exist.", displayName, relativePath);
            return "The stored file could not be found. It may have been moved or deleted.";
        }

        try
        {
            using var process = await Task.Run(() => Process.Start(new ProcessStartInfo(full) { UseShellExecute = true }));
            _logger.LogInformation("Opened {Name} ({Path}) with the shell.", displayName, relativePath);
            return null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            _logger.LogWarning(ex, "Opening {Name} ({Path}) failed.", displayName, relativePath);
            return "Windows could not open this file. There may be no program set up for this type of file.";
        }
    }
}
