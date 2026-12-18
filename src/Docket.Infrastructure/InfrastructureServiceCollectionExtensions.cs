using Docket.Core.Import;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Core.Storage;
using Docket.Infrastructure.Import;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Reminders;
using Docket.Infrastructure.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Docket.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>Registers persistence and settings. Called once, from the Desktop composition root.</summary>
    public static IServiceCollection AddDocketInfrastructure(this IServiceCollection services, DataPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = paths.DatabaseFile,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            DefaultTimeout = 5, // seconds; also becomes SQLite's busy timeout
        }.ToString();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(paths);
        services.AddDbContextFactory<DocketDbContext>(o => o.UseSqlite(connectionString));
        services.AddSingleton<DatabaseInitializer>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<ReminderChangeNotifier>();
        services.AddSingleton<IEmailImportService, EmailImportService>();
        services.AddSingleton<IReminderService, ReminderService>();
        return services;
    }
}
