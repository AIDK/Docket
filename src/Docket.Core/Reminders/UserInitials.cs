namespace Docket.Core.Reminders;

/// <summary>The letters in the round badge at the top of the dashboard.</summary>
public static class UserInitials
{
    /// <summary>
    /// First letter of the first and last word ("Ann Marie Smith" gives "AS"); one word gives its first two letters.
    /// Returns an empty string when the name has no letters, so the caller can hide the badge.
    /// </summary>
    public static string From(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        var words = name.Split([' ', '.', '_', '-', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(w => new string([.. w.Where(char.IsLetter)]))
            .Where(w => w.Length > 0)
            .ToList();
        if (words.Count == 0)
            return string.Empty;

        var text = words.Count == 1
            ? words[0][..Math.Min(2, words[0].Length)]
            : $"{words[0][0]}{words[^1][0]}";
        return text.ToUpperInvariant();
    }
}
