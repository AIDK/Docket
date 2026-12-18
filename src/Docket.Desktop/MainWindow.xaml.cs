using System.Windows;
using System.Windows.Media;
using Docket.Desktop.Interop;
using Docket.Desktop.Presentation;

namespace Docket.Desktop;

public partial class MainWindow
{
    private readonly EmailDropService _drop;

    public MainWindow(EmailDropService drop)
    {
        _drop = drop;
        InitializeComponent();
        FitToWorkArea();
    }

    // Emails can be dropped anywhere in the window; code-behind only forwards the OLE drop (a view-only concern).
    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = _drop.CanAcceptDrop ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;

        // WPF's DataObject implements the COM IDataObject directly (confirmed on Classic Outlook in M1).
        if (e.Data is System.Runtime.InteropServices.ComTypes.IDataObject com)
            await _drop.HandleAsync(new Docket.Core.Import.DroppedData(com));
    }

    // View-only concern: on a scaled laptop screen (1920x1080 at 150% is only 1280x720 device-independent
    // pixels) the default size would not fit, so cap it to 90% of the usable area (excludes the taskbar).
    private void FitToWorkArea()
    {
        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, Math.Max(MinWidth, area.Width * 0.9));
        Height = Math.Min(Height, Math.Max(MinHeight, area.Height * 0.9));
    }

    // View-only concern: colour the native title bar with the Docket palette once the window handle exists.
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowCaptionColors.Apply(this, ColorResource("PaperColor"), ColorResource("InkColor"), ColorResource("RuleColor"));
    }

    private static Color ColorResource(string key) => (Color)Application.Current.Resources[key];
}
