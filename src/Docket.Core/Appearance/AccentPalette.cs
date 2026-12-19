namespace Docket.Core.Appearance;

/// <summary>The accent colours the person can choose from in Settings. Teal is the original look and the default.</summary>
public static class AccentPalette
{
    public const string DefaultId = "teal";

    public static IReadOnlyList<AccentChoice> All { get; } =
    [
        new(DefaultId, "Teal", "0A7F70", "076A5E", "9FD9CF", "E3F5F1", "EAF6F4", "F3FAF8", "EEF4F2", "F5FAF9"),
        new("blue", "Blue", "1E6DD4", "1A5FB9", "A3BBDC", "E4ECF6", "E9EFF7", "F4F7FB", "F0F2F5", "F5F7F9"),
        new("lavender", "Lavender", "6640BF", "5A38A8", "B4A3DC", "EAE4F6", "EDE9F7", "F6F4FB", "F1F0F5", "F7F5F9"),
        new("rose", "Rose", "CE2C67", "B5265B", "DCA3B8", "F6E4EB", "F7E9EE", "FBF4F6", "F5F0F2", "F9F5F7"),
        new("peach", "Peach", "BA4E0F", "9E420D", "DCB8A3", "F6EBE4", "F7EEE9", "FBF6F4", "F5F2F0", "F9F7F5"),
        new("sage", "Sage", "2F7C49", "27663C", "A3DCB6", "E4F6EA", "E9F7ED", "F4FBF6", "F0F5F1", "F5F9F7"),
    ];

    public static AccentChoice Default => All[0];

    public static bool IsKnown(string? id) => Find(id) is not null;

    /// <summary>The choice with this id (case-insensitive), or null.</summary>
    public static AccentChoice? Find(string? id) =>
        id is null ? null : All.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>The choice with this id, or <see cref="Default"/> when the id is missing or unknown (for example a hand-edited database).</summary>
    public static AccentChoice Resolve(string? id) => Find(id) ?? Default;
}
