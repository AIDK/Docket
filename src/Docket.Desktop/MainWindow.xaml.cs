using System.Windows;
using System.Windows.Media;
using Docket.Desktop.Interop;

namespace Docket.Desktop;

public partial class MainWindow
{
    public MainWindow()
    {
        InitializeComponent();
        FitToWorkArea();
    }

    // View-only concern: on a scaled laptop screen (1920x1080 at 150% is only 1280x720 device-independent
    // pixels) the default size would not fit, so cap it to 90% of the usable area (excludes the taskbar).
    private void FitToWorkArea()
    {
        var area = SystemParameters.WorkArea;
        Width = Math.Min(Width, Math.Max(MinWidth, area.Width * 0.9));
        Height = Math.Min(Height, Math.Max(MinHeight, area.Height * 0.9));
    }

    // View-only concern: colour the native title bar with the Ledger palette once the window handle exists.
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowCaptionColors.Apply(this, ColorResource("PaperColor"), ColorResource("InkColor"), ColorResource("RuleColor"));
    }

    private static Color ColorResource(string key) => (Color)Application.Current.Resources[key];
}
