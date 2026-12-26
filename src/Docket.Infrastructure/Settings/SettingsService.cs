using Docket.Core.Appearance;
using Docket.Core.Settings;
using Docket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Docket.Infrastructure.Settings;

public sealed class SettingsService : ISettingsService
{
    private readonly IDbContextFactory<DocketDbContext> _contextFactory;

    public SettingsService(IDbContextFactory<DocketDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<AppSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var row = await context.ApplicationSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == AppSettings.SingletonId, cancellationToken);
        var settings = row ?? new AppSettings();
        // A hand-edited or future database may name a colour this version does not know; show the default instead of failing later saves.
        settings.AccentId = AccentPalette.Resolve(settings.AccentId).Id;
        return settings;
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var errors = SettingsValidator.Validate(settings);
        if (errors.Count > 0)
            throw new ArgumentException(string.Join(" ", errors), nameof(settings));

        var toSave = settings.Clone();
        toSave.Id = AppSettings.SingletonId;

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var stored = await context.ApplicationSettings.AsNoTracking()
            .Where(s => s.Id == AppSettings.SingletonId)
            .Select(s => new { s.VatWorkbookPath })
            .FirstOrDefaultAsync(cancellationToken);
        var exists = stored is not null;
        // The workbook path has its own write (SetVatWorkbookPathAsync); a save of the form must never put an older value back.
        toSave.VatWorkbookPath = stored?.VatWorkbookPath;

        if (exists)
            context.ApplicationSettings.Update(toSave);
        else
            context.ApplicationSettings.Add(toSave);

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task SetVatWorkbookPathAsync(string? path, CancellationToken cancellationToken = default)
    {
        var cleaned = string.IsNullOrWhiteSpace(path) ? null : path.Trim();
        if (cleaned is { Length: > SettingsValidator.MaxPathLength })
            throw new ArgumentException($"The path can be at most {SettingsValidator.MaxPathLength} characters.", nameof(path));

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var changed = await context.ApplicationSettings
            .Where(s => s.Id == AppSettings.SingletonId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.VatWorkbookPath, cleaned), cancellationToken);

        if (changed == 0)
        {
            context.ApplicationSettings.Add(new AppSettings { VatWorkbookPath = cleaned });
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task SetAccentAsync(string accentId, CancellationToken cancellationToken = default)
    {
        var choice = AccentPalette.Find(accentId)
            ?? throw new ArgumentException("The accent colour is not one of the available colours.", nameof(accentId));

        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var changed = await context.ApplicationSettings
            .Where(s => s.Id == AppSettings.SingletonId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.AccentId, choice.Id), cancellationToken);

        if (changed == 0)
        {
            // No settings row yet (nothing was ever saved): create it with the defaults plus this colour.
            context.ApplicationSettings.Add(new AppSettings { AccentId = choice.Id });
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
