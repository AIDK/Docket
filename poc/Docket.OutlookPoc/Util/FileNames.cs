using System.Text.RegularExpressions;

namespace Docket.OutlookPoc.Util;

/// <summary>Turns untrusted file names from emails into safe single path segments.</summary>
internal static partial class FileNames
{
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static string Sanitize(string? name, string fallback, int maxLength = 120)
    {
        var candidate = name ?? string.Empty;

        // Drop any directory part (path traversal), then replace invalid and control characters.
        candidate = candidate.Replace('\\', '/');
        var slash = candidate.LastIndexOf('/');
        if (slash >= 0)
        {
            candidate = candidate[(slash + 1)..];
        }

        var invalid = Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*").ToArray();
        var chars = candidate.Select(c => char.IsControl(c) || invalid.Contains(c) ? '_' : c).ToArray();
        candidate = new string(chars).Trim().TrimEnd('.', ' ');
        candidate = MultiUnderscore().Replace(candidate, "_");

        if (candidate.Length == 0 || candidate.All(c => c == '.' || c == '_'))
        {
            candidate = fallback;
        }

        var ext = Path.GetExtension(candidate);
        var stem = Path.GetFileNameWithoutExtension(candidate);
        if (Reserved.Contains(stem))
        {
            stem = "_" + stem;
        }

        if (ext.Length > 16)
        {
            ext = ext[..16];
        }

        var maxStem = Math.Max(1, maxLength - ext.Length);
        if (stem.Length > maxStem)
        {
            stem = stem[..maxStem];
        }

        return stem + ext;
    }

    /// <summary>Returns a name that does not exist in <paramref name="directory"/> yet (adds " (2)", " (3)", ...).</summary>
    public static string MakeUnique(string directory, string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        var candidate = fileName;
        for (var i = 2; File.Exists(Path.Combine(directory, candidate)); i++)
        {
            candidate = $"{stem} ({i}){ext}";
        }

        return candidate;
    }

    /// <summary>Verifies the final path stays under <paramref name="root"/>.</summary>
    public static string CombineUnder(string root, params string[] segments)
    {
        var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine([root, .. segments]));
        if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Path escapes the output directory.");
        }

        return full;
    }

    [GeneratedRegex("_{2,}")]
    private static partial Regex MultiUnderscore();
}
