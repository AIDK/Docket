namespace Docket.Core.Settings;

public interface ISettingsService
{
    /// <summary>Loads the settings, creating the default row on first use. Returns a copy.</summary>
    Task<AppSettings> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Validates and saves. Throws <see cref="ArgumentException"/> listing problems if invalid.</summary>
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}
