using System.IO;
using System.Windows;
using System.Windows.Threading;
using Docket.Core.Import;
using Docket.Core.Notifications;
using Docket.Core.Reminders;
using Docket.Core.Storage;
using Docket.Desktop.Interop;
using Docket.Desktop.Navigation;
using Docket.Desktop.Presentation;
using Docket.Desktop.ViewModels;
using Docket.Infrastructure;
using Docket.Infrastructure.Bootstrap;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Storage;
using Docket.Infrastructure.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;

namespace Docket.Desktop;

/// <summary>Composition root: builds the service provider, prepares the data directory and database, shows the shell.</summary>
public partial class App : Application
{
    private IHost? _host;
    private IServiceProvider? _services;
    private bool _hostStarted;
    private Serilog.Core.Logger? _serilog;
    private Microsoft.Extensions.Logging.ILogger? _log;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        try
        {
            // Legacy code pages (e.g. 1252) are needed to parse MSG files; found missing in M1.
            EncodingRegistration.Register();

            var paths = new DataPaths(BootstrapStore.CreateDefault().GetDataDirectory());
            DataDirectoryInitializer.EnsureCreated(paths);

            _serilog = new LoggerConfiguration()
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", Serilog.Events.LogEventLevel.Warning)
                .WriteTo.File(
                    Path.Combine(paths.LogsDirectory, "docket-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 14,
                    shared: false)
                .CreateLogger();

            // The generic host runs the background reminder service. Defaults are off: no config files, console or event-log logging.
            var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
            builder.Logging.ClearProviders().AddProvider(new SerilogLoggerProvider(_serilog));
            builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(5));
            var services = builder.Services;
            services.AddDocketInfrastructure(paths);
            services.AddSingleton<Func<PageId, PageViewModel>>(sp => id => id switch
            {
                PageId.Settings => sp.GetRequiredService<SettingsViewModel>(),
                PageId.Import => sp.GetRequiredService<ImportViewModel>(),
                _ when PageCatalog.ViewOf(id) is { } view => new ReminderListViewModel(
                    view, PageCatalog.TitleOf(id), PageCatalog.SubtitleOf(id), PageCatalog.EmptyTextOf(id),
                    sp.GetRequiredService<ReminderPageServices>()),
                _ => new PlaceholderPageViewModel(PageCatalog.TitleOf(id), PageCatalog.PlaceholderTextOf(id)),
            });
            services.AddSingleton<IWakeSignal, SystemEventsWakeSignal>();
            services.AddSingleton<AppShutdown>();
            services.AddSingleton<IConfirmationService, MessageBoxConfirmationService>();
            services.AddSingleton<ReminderPageServices>();
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<MainViewModel>();
            services.AddTransient<SettingsViewModel>();
            services.AddSingleton<ImportViewModel>(); // keeps staged emails while the person moves between pages
            services.AddTransient<MainWindow>();
            _host = builder.Build();
            _services = _host.Services;
            _log = _services.GetRequiredService<ILoggerFactory>().CreateLogger<App>();

            await _services.GetRequiredService<DatabaseInitializer>().InitializeAsync();
            await _services.GetRequiredService<IEmailImportService>().CleanStagingAsync(); // leftovers from a crash or exit mid-import

            // Email folders no reminder owns are moved aside. A failure here must never stop Docket from starting.
            try
            {
                await _services.GetRequiredService<IReminderService>().QuarantineOrphanedFoldersAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.LogWarning(ex, "Checking for orphaned email folders failed; continuing.");
            }

            // After the database is ready: the background service reads it as soon as it starts.
            _hostStarted = true; // set first: even a start that fails part-way must be stopped before the host is disposed
            await _host.StartAsync();

            var main = _services.GetRequiredService<MainViewModel>();
            await main.InitializeAsync();

            var window = _services.GetRequiredService<MainWindow>();
            window.DataContext = main;
            MainWindow = window;
            window.Show();
            _log.LogInformation("Docket started.");
        }
        catch (Exception ex)
        {
            _log?.LogError(ex, "Docket failed to start.");
            var message = ex switch
            {
                DatabaseInitializationException or BootstrapFileException => ex.Message,
                // Before logging exists there is no log to point to.
                _ when _log is null => $"Docket could not start ({ex.GetType().Name}). Nothing was written to the log because logging had not started yet.",
                _ => "Docket could not start. Details are in the Logs folder inside the data directory.",
            };
            MessageBox.Show(message, "Docket", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.GetService<AppShutdown>()?.Cancel(); // stop work still running before the database closes
        StopHost();
        _serilog?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Stops the background service (cancelling its token, letting an in-flight database write finish), then disposes the host.</summary>
    private void StopHost()
    {
        if (_host is null)
            return;

        var stopped = true;
        try
        {
            if (_hostStarted)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                // On a pool thread so nothing in the shutdown can wait for the UI thread that is waiting here.
                Task.Run(() => _host.StopAsync(timeout.Token)).GetAwaiter().GetResult();
            }
        }
        catch (Exception ex)
        {
            stopped = false;
            _log?.LogError(ex, "Stopping the background service failed or timed out.");
        }

        // Disposing under a pass that is still writing would break it; the process is exiting anyway.
        if (stopped)
            _host.Dispose();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.LogError(e.Exception, "Unhandled UI exception.");
        MessageBox.Show(
            "Something went wrong. Details are in the Logs folder inside the data directory.",
            "Docket", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
