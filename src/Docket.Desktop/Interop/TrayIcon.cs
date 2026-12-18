using System.Windows.Forms;

namespace Docket.Desktop.Interop;

/// <summary>
/// The icon in the notification area. WPF has no tray icon of its own, so this wraps the Windows Forms one, which is the only
/// reason that library is referenced. Dispose it on exit, or Windows keeps a
/// ghost icon until the pointer moves over it.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu = new();

    public TrayIcon(Action open, Action exit)
    {
        _menu.Items.Add("Open Docket", null, (_, _) => open());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit Docket", null, (_, _) => exit());
        _menu.Items[0].Font = new System.Drawing.Font(_menu.Items[0].Font, System.Drawing.FontStyle.Bold); // the default action

        _icon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Docket",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                open();
        };
    }

    // The official icon from the embedded resource at the size the tray uses; the stock icon only if loading fails.
    private static System.Drawing.Icon LoadIcon()
    {
        try
        {
            var stream = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/docket.ico"))?.Stream;
            if (stream is not null)
            {
                using (stream)
                    return new System.Drawing.Icon(stream, SystemInformation.SmallIconSize);
            }
        }
        catch (Exception ex)
        {
            // Falls through to the stock icon: a missing logo must never stop the tray from working.
            System.Diagnostics.Trace.TraceWarning("Tray icon could not be loaded: " + ex.Message);
        }

        return System.Drawing.SystemIcons.Application;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
