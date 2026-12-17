using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Docket.OutlookPoc.Report;

internal sealed record EnvironmentInfo(
    string Os,
    string Runtime,
    bool IsElevated,
    IReadOnlyList<string> OutlookProcesses)
{
    public static EnvironmentInfo Capture()
    {
        bool elevated;
        using (var identity = WindowsIdentity.GetCurrent())
        {
            elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        var outlook = new List<string>();
        foreach (var (process, label) in new[] { ("OUTLOOK", "Classic Outlook (OUTLOOK.EXE)"), ("olk", "New Outlook (olk.exe)"), ("HxOutlook", "Mail and Calendar (HxOutlook.exe)") })
        {
            var found = Process.GetProcessesByName(process);
            if (found.Length > 0)
            {
                outlook.Add(label);
            }

            foreach (var p in found)
            {
                p.Dispose();
            }
        }

        return new EnvironmentInfo(
            RuntimeInformation.OSDescription,
            RuntimeInformation.FrameworkDescription,
            elevated,
            outlook);
    }
}
