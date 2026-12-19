namespace Docket.Core.Settings;

public interface ISettingsService
{
    /// <summary>Loads the settings, creating the default row on first use. Returns a copy.</summary>
    Task<AppSettings> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Validates and saves. Throws <see cref="ArgumentException"/> listing problems if invalid.</summary>
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes only the accent colour, leaving every other column as it is stored. Used by the colour swatches, which apply at
    /// once and must never write back values of other fields that may be half-edited or changed meanwhile.
    /// Throws <see cref="ArgumentException"/> for an unknown id.
    /// </summary>
    Task SetAccentAsync(string accentId, CancellationToken cancellationToken = default);
}
