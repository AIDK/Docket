using System.Windows;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.Presentation;

/// <summary>
/// Where the main window lives between uses. Closing the window hides it to the tray; only Exit (tray menu), Windows
/// signing out or shutting down, or a failed start really ends the program. Everything here runs on the UI thread, and the
/// methods that other threads call (<see cref="ShowMainWindow"/>, <see cref="Exit"/>) switch to it themselves.
/// </summary>
public sealed class AppLifecycle(ILogger<AppLifecycle> logger) : IAppLifecycle
{
    private Window? _window;
    private bool _exiting;

    public bool IsExiting => _exiting;

    /// <summary>Takes charge of the window's Close button. Call once, with the window not yet shown.</summary>
    public void Attach(Window window)
    {
        _window = window;
        window.Closing += OnClosing;
    }

    public void MinimiseToTray()
    {
        if (_window is null || _exiting)
            return;

        _window.Hide();
        logger.LogInformation("Main window hidden to the tray.");
    }

    public void ShowMainWindow()
    {
        Invoke(() =>
        {
            if (_window is null || _exiting)
                return;

            if (!_window.IsVisible)
                _window.Show();
            if (_window.WindowState == WindowState.Minimized)
                _window.WindowState = WindowState.Normal;

            _window.Activate();
            logger.LogInformation("Main window shown.");
        });
    }

    /// <summary>Ends the program. The shutdown path in <c>App.OnExit</c> then stops the background service cleanly.</summary>
    public void Exit(string reason)
    {
        Invoke(() =>
        {
            if (_exiting)
                return;

            _exiting = true;
            logger.LogInformation("Docket is exiting ({Reason}).", reason);
            Application.Current.Shutdown();
        });
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_exiting)
            return;

        e.Cancel = true;
        MinimiseToTray();
    }

    private static void Invoke(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted)
            return;

        if (dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }
}
