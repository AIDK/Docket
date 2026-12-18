namespace Docket.Desktop.Presentation;

/// <summary>What the rest of the application may ask of its main window.</summary>
public interface IAppLifecycle
{
    void MinimiseToTray();

    /// <summary>Brings the window forward, restoring it from the tray or the taskbar. Safe to call from any thread.</summary>
    void ShowMainWindow();

    /// <summary>Closes Docket for good (not just to the tray).</summary>
    void Exit(string reason);
}
