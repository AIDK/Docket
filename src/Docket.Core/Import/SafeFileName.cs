namespace Docket.Core.Import;

/// <summary>Turns untrusted file names from emails into safe single path segments. Pure; touches no disk.</summary>
public static class SafeFileName
{
    // Fixed Windows rules, so behaviour (and tests) do not depend on the OS running the code.
    private const string InvalidChars = "<>:\"/\\|?*";

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static string Sanitize(string? name, string fallback, int maxLength = 120)
    {
        var candidate = (name ?? string.Empty).Replace('\\', '/');
        var slash = candidate.LastIndexOf('/');
        if (slash >= 0)
            candidate = candidate[(slash + 1)..]; // drop any directory part (path traversal)

        var chars = candidate
            .Select(c => char.IsControl(c) || InvalidChars.Contains(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format ? '_' : c)
            .ToArray();
        candidate = new string(chars).Trim().TrimEnd('.', ' ');
        while (candidate.Contains("__", StringComparison.Ordinal))
            candidate = candidate.Replace("__", "_", StringComparison.Ordinal);

        if (candidate.Length == 0 || candidate.All(c => c is '.' or '_'))
            candidate = fallback;

        var extension = Path.GetExtension(candidate);
        var stem = Path.GetFileNameWithoutExtension(candidate);
        if (extension.Length > 16)
            extension = extension[..16];
        if (Reserved.Contains(stem))
            stem = "_" + stem;

        var maxStem = Math.Max(1, maxLength - extension.Length);
        if (stem.Length > maxStem)
            stem = stem[..maxStem];
        stem = stem.TrimEnd('.', ' ');
        if (stem.Length == 0)
            stem = "_";

        return stem + extension;
    }

    /// <summary>Returns <paramref name="fileName"/> or "name (2).ext", "name (3).ext"... that is not in <paramref name="used"/> (case-insensitive), and adds the result to it.</summary>
    public static string MakeUnique(string fileName, ISet<string> used)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        var candidate = fileName;
        for (var i = 2; used.Contains(candidate.ToUpperInvariant()); i++)
            candidate = $"{stem} ({i}){extension}";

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
