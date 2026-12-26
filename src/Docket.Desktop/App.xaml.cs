using System.IO;
using System.Windows;
using System.Windows.Threading;
using Docket.Core.Appearance;
using Docket.Core.Import;
using Docket.Core.Notifications;
using Docket.Core.Reminders;
using Docket.Core.Settings;
using Docket.Core.Startup;
using Docket.Core.Storage;
using Docket.Desktop.Interop;
using Docket.Desktop.Navigation;
using Docket.Desktop.Notifications;
using Docket.Desktop.Presentation;
using Docket.Desktop.ViewModels;
using Docket.Infrastructure;
using Docket.Infrastructure.Bootstrap;
using Docket.Infrastructure.Maintenance;
using Docket.Infrastructure.Notifications;
using Docket.Infrastructure.Persistence;
using Docket.Infrastructure.Startup;
using Docket.Infrastructure.Storage;
using Docket.Infrastructure.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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
    private SingleInstance? _singleInstance;
    private TrayIcon? _tray;
    private ToastActivationRouter? _toastRouter;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Closing the window hides it to the tray; the program ends only through AppLifecycle.Exit (or a failed start).
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        SessionEnding += (_, _) => _services?.GetService<AppLifecycle>()?.Exit("Windows is signing out or shutting down");

        // Started from the sign-in task (--minimised) or by a click on a toast while Docket was closed: stay in the tray.
        var startHidden = e.Args.Contains(StartupTaskXml.MinimisedArgument, StringComparer.OrdinalIgnoreCase)
            || e.Args.Contains("-ToastActivated", StringComparer.OrdinalIgnoreCase);

        try
        {
            var identityApplied = AppIdentity.Apply(out var identityResult);

            // Legacy code pages (e.g. 1252) are needed to parse MSG files; found missing in M1.
            EncodingRegistration.Register();

            var paths = new DataPaths(BootstrapStore.CreateDefault().GetDataDirectory());
            DataDirectoryInitializer.EnsureCreated(paths);

            // Only one Docket per data folder. A second launch asks the first to show its window, then leaves.
            _singleInstance = SingleInstance.Acquire(paths.Root);
            if (!_singleInstance.IsFirst)
            {
                // A hidden start (sign-in task) stays silent. A toast click that started a second process (normally Windows hands
                // it to the running one) at least brings the window forward, so the click is not lost without a trace.
                if (!e.Args.Contains(StartupTaskXml.MinimisedArgument, StringComparer.OrdinalIgnoreCase))
                    _singleInstance.SignalFirstInstance();
                Shutdown(0);
                return;
            }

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
            services.AddSingleton<ToastNotificationSink>();
            services.Replace(ServiceDescriptor.Singleton<INotificationSink>(sp => sp.GetRequiredService<ToastNotificationSink>())); // replaces the M5 logging stand-in
            services.AddSingleton<INotificationChannelProbe, ToastChannelProbe>();
            services.AddSingleton<IDoNotDisturbProbe, WnfDoNotDisturbProbe>();
            services.AddSingleton<INoticeMessenger>(sp => sp.GetRequiredService<ToastNotificationSink>());
            services.AddSingleton<NotificationChannelStatus>();
            services.AddSingleton<ReminderOpener>();
            services.AddSingleton<ToastActivationRouter>();
            services.AddSingleton<AppLifecycle>();
            services.AddSingleton<IAppLifecycle>(sp => sp.GetRequiredService<AppLifecycle>());
            services.AddSingleton<IProcessRunner, ProcessRunner>();
            services.AddSingleton<StartupTaskRepairer>();
            services.AddSingleton<IStartupRegistration>(sp => new TaskSchedulerStartupRegistration(
                Environment.ProcessPath ?? string.Empty,
                $@"{Environment.UserDomainName}\{Environment.UserName}",
                sp.GetRequiredService<IProcessRunner>(),
                sp.GetRequiredService<ILogger<TaskSchedulerStartupRegistration>>()));
            services.AddSingleton<Func<PageId, PageViewModel>>(sp => id => id switch
            {
                PageId.Settings => sp.GetRequiredService<SettingsViewModel>(),
                PageId.Import => sp.GetRequiredService<ImportViewModel>(),
                PageId.VatImport => sp.GetRequiredService<VatImportViewModel>(),
                PageId.Dashboard => sp.GetRequiredService<DashboardViewModel>(),
                _ when PageCatalog.ViewOf(id) is { } view => new ReminderListViewModel(
                    view, PageCatalog.TitleOf(id), PageCatalog.SubtitleOf(id), PageCatalog.EmptyTextOf(id),
                    sp.GetRequiredService<ReminderPageServices>()),
                _ => throw new ArgumentOutOfRangeException(nameof(id), id, "No page is registered for this id."),
            });
            services.AddSingleton<IWakeSignal, SystemEventsWakeSignal>();
            services.AddSingleton<AppShutdown>();
            services.AddSingleton<IConfirmationService, MessageBoxConfirmationService>();
            services.AddSingleton<IThemeService, ThemeService>();
            services.AddSingleton<IFileOpener, ShellFileOpener>();
            services.AddSingleton<IFilePicker, WindowsFilePicker>();
            services.AddSingleton<IGuideOpener, ShellGuideOpener>();
            services.AddSingleton<IUserMessageService, MessageBoxUserMessageService>();
            services.AddSingleton<ReminderPageServices>();
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<MainViewModel>();
            services.AddTransient<SettingsViewModel>();
            services.AddTransient<VatWorkbookSettingsViewModel>();
            services.AddTransient<VatImportViewModel>();
            services.AddSingleton<EmailDropService>();
            services.AddSingleton<DashboardFilterState>(); // keeps the dashboard filter while the person visits other pages
            services.AddTransient(sp => new DashboardViewModel(
                sp.GetRequiredService<ReminderPageServices>(), sp.GetRequiredService<INavigationService>(),
                sp.GetRequiredService<EmailDropService>(), sp.GetRequiredService<NotificationChannelStatus>(), UserInitials.From(WindowsUserName.Get()), sp.GetRequiredService<DashboardFilterState>()));
            services.AddSingleton<ImportViewModel>(); // keeps staged emails while the person moves between pages
            services.AddTransient<MainWindow>();
            _host = builder.Build();
            _services = _host.Services;
            _log = _services.GetRequiredService<ILoggerFactory>().CreateLogger<App>();
            if (!identityApplied)
                _log.LogWarning("Setting the Windows app identity failed (HRESULT 0x{Result:X8}); toasts may show under another name.", identityResult);

            // Early on purpose: this also registers Docket with Windows so a toast can start it while it is closed. Anything
            // pressed before startup finishes waits for MarkReady below.
            _toastRouter = _services.GetRequiredService<ToastActivationRouter>();
            _toastRouter.Start();

            // A restore chosen in Settings is applied now, while nothing has opened the database yet.
            var restoreNote = await Task.Run(() => _services.GetRequiredService<RestoreApplier>().ApplyIfStaged());
            if (restoreNote is not null)
                MessageBox.Show(restoreNote, "Docket", MessageBoxButton.OK, MessageBoxImage.Information);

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

            // The chosen accent colour goes on before the host and any window start, so the first frame already has it. A failure keeps the default.
            try
            {
                var saved = await _services.GetRequiredService<ISettingsService>().GetAsync();
                _services.GetRequiredService<IThemeService>().Apply(AccentPalette.Resolve(saved.AccentId));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.LogWarning(ex, "Applying the saved accent colour failed; using the default.");
            }

            // After the database is ready: the background service reads it as soon as it starts.
            _hostStarted = true; // set first: even a start that fails part-way must be stopped before the host is disposed
            await _host.StartAsync();

            var main = _services.GetRequiredService<MainViewModel>();
            await main.InitializeAsync();

            var window = _services.GetRequiredService<MainWindow>();
            window.DataContext = main;
            MainWindow = window;

            var lifecycle = _services.GetRequiredService<AppLifecycle>();
            lifecycle.Attach(window);
            var channel = _services.GetRequiredService<NotificationChannelStatus>();
            channel.Refresh();
            window.Activated += (_, _) => channel.Refresh(); // the person may turn notifications on or off in Windows Settings
            _tray = new TrayIcon(lifecycle.ShowMainWindow, () => lifecycle.Exit("Exit chosen in the tray menu"));
            _singleInstance.ListenForShowRequests(lifecycle.ShowMainWindow);

            if (startHidden)
                _log.LogInformation("Docket started in the tray (no window).");
            else
                window.Show();

            _toastRouter.MarkReady();

            // Off the start-up path: schtasks takes a moment, and a failure only means trying again at the next start.
            var shutdownToken = _services.GetRequiredService<AppShutdown>().Token;
            var repairer = _services.GetRequiredService<StartupTaskRepairer>();
            _ = Task.Run(() => repairer.RunAsync(shutdownToken));

            _log.LogInformation("Docket started. Notifications enabled in Windows: {Enabled}.", channel.Enabled);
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
        _toastRouter?.Stop();
        _tray?.Dispose();
        StopHost();
        _singleInstance?.Dispose();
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
