using System.Text;

namespace Docket.OutlookPoc;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        // .NET does not know Windows-1252 and other legacy code pages unless this is registered.
        // MsgReader needs them for ANSI MSG properties and RTF; without it every parse failed in the first test run.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        base.OnStartup(e);
    }
}
