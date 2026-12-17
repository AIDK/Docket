using System.Windows;
using System.Windows.Media;
using Docket.Desktop.Interop;

namespace Docket.Desktop;

public partial class MainWindow
{
    public MainWindow() => InitializeComponent();

    // View-only concern: colour the native title bar with the Ledger palette once the window handle exists.
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowCaptionColors.Apply(this, ColorResource("PaperColor"), ColorResource("InkColor"), ColorResource("RuleColor"));
    }

    private static Color ColorResource(string key) => (Color)Application.Current.Resources[key];
}
