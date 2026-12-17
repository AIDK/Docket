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
        return row ?? new AppSettings();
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
        var exists = await context.ApplicationSettings
            .AnyAsync(s => s.Id == AppSettings.SingletonId, cancellationToken);

        if (exists)
            context.ApplicationSettings.Update(toSave);
        else
            context.ApplicationSettings.Add(toSave);

        await context.SaveChangesAsync(cancellationToken);
    }
}
