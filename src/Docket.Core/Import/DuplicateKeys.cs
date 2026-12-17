using System.Text.RegularExpressions;

namespace Docket.Core.Import;

/// <summary>Normalisation used for duplicate detection (M1: the same email dragged twice has different bytes, so content hashes are not enough).</summary>
public static partial class DuplicateKeys
{
    /// <summary>"&lt;Abc@Host&gt;" becomes "abc@host". Returns null when empty.</summary>
    public static string? NormalizeMessageId(string? messageId)
    {
        var value = messageId?.Trim().Trim('<', '>').Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public static string? NormalizeEmail(string? email)
    {
        var value = email?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    /// <summary>Strips reply/forward prefixes, collapses whitespace and lower-cases.</summary>
    public static string NormalizeSubject(string? subject)
    {
        var value = (subject ?? string.Empty).Trim();
        var previous = string.Empty;
        while (previous != value)
        {
            previous = value;
            value = ReplyPrefix().Replace(value, string.Empty).TrimStart();
        }

        return Whitespace().Replace(value, " ").Trim().ToLowerInvariant();
    }

    /// <summary>Drops sub-second precision so values compare equal after a database round trip.</summary>
    public static DateTime TruncateToSecond(DateTime utc)
        => new(utc.Ticks - (utc.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);

    [GeneratedRegex(@"^(re|fw|fwd|aw|wg|sv|vs|antw|r|tr)\s*(\[\d+\])?\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex ReplyPrefix();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
