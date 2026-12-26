using Docket.Core.Import;
using Docket.Core.Maintenance;
using Docket.Core.Notifications;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Core.Storage;
using Docket.Core.Vat;
using Docket.Infrastructure.Vat;
using Docket.Infrastructure.Import;
using Docket.Infrastructure.Maintenance;
using Docket.Infrastructure.Notifications;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Reminders;
using Docket.Infrastructure.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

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
        services.AddSingleton<RecurrenceRoller>();
        services.AddSingleton<IEmailImportService, EmailImportService>();
        services.AddSingleton<IReminderService, ReminderService>();
        services.AddSingleton<IVatWorkbookReader, VatWorkbookReader>();
        services.AddSingleton<IVatService, VatService>();
#if DEBUG
        // Testing aid only: not registered in Release builds, so a production user cannot wipe their data from Settings.
        services.AddSingleton<IDataResetService, DataResetService>();
#endif
        services.AddSingleton<IBackupService, BackupService>();
        services.AddSingleton<AutomaticBackupStatus>();
        services.AddSingleton<IAutomaticBackupStatus>(sp => sp.GetRequiredService<AutomaticBackupStatus>());
        services.AddSingleton<RestoreApplier>();
        services.TryAddSingleton<INotificationSink, LoggingNotificationSink>(); // the desktop app replaces it with the toast channel
        services.AddSingleton<NotificationEngine>();
        services.AddSingleton<NotificationActionHandler>();
        services.AddHostedService<ScheduledBackupService>(); // also needs an IWakeSignal
        services.AddHostedService<ReminderBackgroundService>(); // needs an IWakeSignal from the host application
        return services;
    }
}
