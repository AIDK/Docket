using Docket.Core.Storage;
using Docket.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Persistence;

/// <summary>
/// Creates the data directory, backs up an existing database before applying pending migrations,
/// migrates, and enables WAL. A failure aborts startup rather than running on a half-migrated schema.
/// </summary>
public sealed class DatabaseInitializer
{
    private readonly IDbContextFactory<DocketDbContext> _contextFactory;
    private readonly DataPaths _paths;
    private readonly TimeProvider _clock;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(
        IDbContextFactory<DocketDbContext> contextFactory,
        DataPaths paths,
        TimeProvider clock,
        ILogger<DatabaseInitializer> logger)
    {
        _contextFactory = contextFactory;
        _paths = paths;
        _clock = clock;
        _logger = logger;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            DataDirectoryInitializer.EnsureCreated(_paths);

            await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);

            var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
            if (pending.Count > 0)
            {
                var applied = (await context.Database.GetAppliedMigrationsAsync(cancellationToken)).ToList();
                if (applied.Count > 0)
                    await BackupAsync(context, applied[^1], cancellationToken);

                _logger.LogInformation("Applying {Count} database migration(s).", pending.Count);
                await context.Database.MigrateAsync(cancellationToken);
            }

            // journal_mode is persistent per database file; foreign keys and timeout are set on the connection string.
            await context.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Database initialisation failed ({ExceptionType}).", ex.GetType().Name);
            throw new DatabaseInitializationException(
                "Docket could not open or update its database. Your data has not been changed. " +
                "A backup was taken before the update where possible (Backups folder in the data directory).",
                ex);
        }
    }

    internal async Task BackupAsync(DocketDbContext context, string lastAppliedMigration, CancellationToken cancellationToken)
    {
        var stamp = _clock.GetUtcNow().ToString("yyyyMMdd-HHmmss");
        var target = Path.Combine(_paths.BackupsDirectory, $"pre-migration-{stamp}-{lastAppliedMigration}.db");

        // VACUUM INTO is SQLite's consistent online copy; a raw file copy of a WAL database is not safe.
        await context.Database.ExecuteSqlAsync($"VACUUM INTO {target}", cancellationToken);
        _logger.LogInformation("Pre-migration backup written ({FileName}).", Path.GetFileName(target));
    }
}
