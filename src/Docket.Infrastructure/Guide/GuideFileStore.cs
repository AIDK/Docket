using System.Text;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Guide;

/// <summary>
/// Keeps one copy of the bundled How To guide on disk so the default browser can open it. The file name carries the app version, so a new
/// build writes a fresh copy and removes older ones. Only this folder is touched; nothing else is read or changed.
/// </summary>
public sealed class GuideFileStore
{
    private const string Prefix = "how-to-";
    private const string Extension = ".html";
    private readonly string _folder;
    private readonly ILogger<GuideFileStore> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1); // two quick clicks must not write the same file at once

    public GuideFileStore(string folder, ILogger<GuideFileStore> logger)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder))
            throw new ArgumentException("An absolute folder is required.", nameof(folder));

        _folder = Path.GetFullPath(folder);
        _logger = logger;
    }

    /// <summary>Makes sure the guide for <paramref name="version"/> is on disk, rewriting it if it is missing or different, and returns its path.</summary>
    public async Task<string> EnsureAsync(string version, Func<Stream> openContent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(openContent);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await EnsureCoreAsync(version, openContent, cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string> EnsureCoreAsync(string version, Func<Stream> openContent, CancellationToken cancellationToken)
    {
        byte[] content;
        await using (var source = openContent())
        {
            using var buffer = new MemoryStream();
            await source.CopyToAsync(buffer, cancellationToken);
            content = buffer.ToArray();
        }

        if (content.Length == 0)
            throw new InvalidOperationException("The bundled guide is empty.");

        Directory.CreateDirectory(_folder);
        var fileName = Prefix + SafeVersion(version) + Extension;
        var path = Path.Combine(_folder, fileName);

        var upToDate = File.Exists(path) && (await File.ReadAllBytesAsync(path, cancellationToken)).AsSpan().SequenceEqual(content);
        if (!upToDate)
        {
            // Write next to the target and rename, so a browser never reads a half-written file.
            var temp = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
            try
            {
                await File.WriteAllBytesAsync(temp, content, cancellationToken);
                File.Move(temp, path, overwrite: true);
            }
            finally
            {
                try
                {
                    if (File.Exists(temp))
                        File.Delete(temp); // a failed rename (file open in a browser) must not leave the temporary copy behind
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _logger.LogWarning(ex, "Could not remove the temporary guide file {Temp}.", temp); // never hide the original error
                }
            }

            _logger.LogInformation("Wrote the How To guide ({Bytes} bytes) to {Path}.", content.Length, path);
        }

        RemoveOtherVersions(fileName);
        return path;
    }

    private void RemoveOtherVersions(string keep)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_folder, Prefix + "*" + Extension))
            {
                if (!string.Equals(Path.GetFileName(file), keep, StringComparison.OrdinalIgnoreCase))
                    File.Delete(file);
            }

            foreach (var leftover in Directory.EnumerateFiles(_folder, Prefix + "*.tmp"))
                File.Delete(leftover);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A copy still open in a browser can stay behind; it is harmless and is removed next time.
            _logger.LogWarning(ex, "Could not remove an older copy of the How To guide from {Folder}.", _folder);
        }
    }

    // The version becomes part of a file name: keep letters, digits, dot, dash and plus, and replace everything else.
    private static string SafeVersion(string version)
    {
        if (string.IsNullOrWhiteSpace(version))
            return "current";

        var sb = new StringBuilder(version.Length);
        foreach (var ch in version.Trim())
            sb.Append(char.IsAsciiLetterOrDigit(ch) || ch is '.' or '-' or '+' ? ch : '_');

        return sb.Length > 40 ? sb.ToString(0, 40) : sb.ToString();
    }
}
