using System.IO;
using System.Windows;
using System.Windows.Threading;
using Docket.Core.Import;
using Docket.Core.Storage;
using Docket.Desktop.Navigation;
using Docket.Desktop.ViewModels;
using Docket.Infrastructure;
using Docket.Infrastructure.Bootstrap;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Storage;
using Docket.Infrastructure.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;

namespace Docket.Desktop;

/// <summary>Composition root: builds the service provider, prepares the data directory and database, shows the shell.</summary>
public partial class App : Application
{
    private ServiceProvider? _services;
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

            var services = new ServiceCollection();
            services.AddLogging(b => b.ClearProviders().AddProvider(new SerilogLoggerProvider(_serilog)));
            services.AddDocketInfrastructure(paths);
            services.AddSingleton<Func<PageId, PageViewModel>>(sp => id => id switch
            {
                PageId.Settings => sp.GetRequiredService<SettingsViewModel>(),
                PageId.Import => sp.GetRequiredService<ImportViewModel>(),
                _ => new PlaceholderPageViewModel(PageCatalog.TitleOf(id), PageCatalog.PlaceholderTextOf(id)),
            });
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<MainViewModel>();
            services.AddTransient<SettingsViewModel>();
            services.AddSingleton<ImportViewModel>(); // keeps staged emails while the person moves between pages
            services.AddTransient<MainWindow>();
            _services = services.BuildServiceProvider();
            _log = _services.GetRequiredService<ILoggerFactory>().CreateLogger<App>();

            await _services.GetRequiredService<DatabaseInitializer>().InitializeAsync();
            await _services.GetRequiredService<IEmailImportService>().CleanStagingAsync(); // leftovers from a crash or exit mid-import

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
            _log?.LogError("Docket failed to start: {Failure}.", ExceptionSummary.Describe(ex));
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
        _services?.Dispose();
        _serilog?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.LogError("Unhandled UI exception: {Failure}.", ExceptionSummary.Describe(e.Exception));
        MessageBox.Show(
            "Something went wrong. Details are in the Logs folder inside the data directory.",
            "Docket", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
