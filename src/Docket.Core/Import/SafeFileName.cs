namespace Docket.Core.Import;

/// <summary>Turns untrusted file names from emails into safe single path segments. Pure; touches no disk.</summary>
public static class SafeFileName
{
    // Fixed Windows rules, so behaviour (and tests) do not depend on the OS running the code.
    private const string InvalidChars = "<>:\"/\\|?*";

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM\u00B9", "COM\u00B2", "COM\u00B3",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT\u00B9", "LPT\u00B2", "LPT\u00B3",
    };

    public static string Sanitize(string? name, string fallback, int maxLength = 120)
    {
        var candidate = (name ?? string.Empty).Replace('\\', '/');
        var slash = candidate.LastIndexOf('/');
        if (slash >= 0)
            candidate = candidate[(slash + 1)..]; // drop any directory part (path traversal)

        var chars = candidate
            .Select(c => char.IsControl(c) || InvalidChars.Contains(c) || IsInvisible(c) || c is '\u2028' or '\u2029' ? '_' : c)
            .ToArray();
        candidate = new string(chars).Trim().TrimEnd('.', ' ');
        if (candidate.Length == 0 || candidate.All(c => c is '.' or '_'))
            candidate = fallback;

        var extension = Path.GetExtension(candidate);
        var stem = Path.GetFileNameWithoutExtension(candidate);
        if (extension.Length > 16)
            extension = extension[..16];
        if (IsReservedDeviceName(candidate))
            stem = "_" + stem;

        var maxStem = Math.Max(1, maxLength - extension.Length);
        stem = Truncate(stem, maxStem);
        stem = stem.TrimEnd('.', ' ');
        if (stem.Length == 0)
            stem = "_";

        return stem + extension;
    }

    /// <summary>Cuts to <paramref name="length"/> characters without leaving half of a surrogate pair.</summary>
    private static string Truncate(string value, int length)
    {
        if (value.Length <= length)
            return value;
        return char.IsHighSurrogate(value[length - 1]) ? value[..(length - 1)] : value[..length];
    }

    /// <summary>Windows treats "CON", "nul.tar.gz" and "CON .txt" as devices: only the part before the first dot counts, minus trailing spaces.</summary>
    private static bool IsReservedDeviceName(string fileName)
    {
        var dot = fileName.IndexOf('.');
        var head = (dot >= 0 ? fileName[..dot] : fileName).TrimEnd(' ');
        return Reserved.Contains(head);
    }

    private static bool IsInvisible(char c) => char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format;

    // Direction overrides/embeddings/isolates and line/paragraph separators can spoof or break layout. Joiners stay: real scripts need them.
    private static bool IsBidiOrSeparator(char c) => c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069' or '\u2028' or '\u2029' or '\u200E' or '\u200F';

    /// <summary>Text for showing an untrusted name on screen: control characters, bidirectional overrides and line separators are replaced.</summary>
    public static string ForDisplay(string? text)
        => new((text ?? string.Empty)
            .Select(c => char.IsControl(c) || IsBidiOrSeparator(c) || IsInvisible(c) && c is not ('\u200C' or '\u200D') ? '\u00B7' : c)
            .ToArray());

    /// <summary>Returns <paramref name="fileName"/> or "name (2).ext", "name (3).ext"... that is not in <paramref name="used"/> (case-insensitive), and adds the result to it.</summary>
    public static string MakeUnique(string fileName, ISet<string> used, int maxLength = 120)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        var candidate = fileName;
        for (var i = 2; used.Contains(candidate.ToUpperInvariant()); i++)
        {
            var suffix = $" ({i}){extension}";
            var room = Math.Max(1, maxLength - suffix.Length);
            candidate = Truncate(stem, room) + suffix;
        }

        used.Add(candidate.ToUpperInvariant());
        return candidate;
    }

    /// <summary>Combines segments under <paramref name="root"/> and verifies the result cannot escape it.</summary>
    public static string CombineUnder(string root, params string[] segments)
    {
        var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine([root, .. segments]));
        if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Path escapes its root directory.");
        return full;
    }
}
