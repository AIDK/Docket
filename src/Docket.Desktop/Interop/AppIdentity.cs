using System.Runtime.InteropServices;

namespace Docket.Desktop.Interop;

/// <summary>
/// The Windows identity of the running program. Toasts, the taskbar and the notification settings page group everything
/// that shares an AppUserModelID, so Docket sets its own instead of letting Windows derive one from the file path.
/// </summary>
public static class AppIdentity
{
    public const string AppUserModelId = "Docket.App";

    /// <summary>Must run before the first window or toast is created. Returns false (and the caller logs it) if Windows refuses.</summary>
    public static bool Apply(out int hresult)
    {
        hresult = SetCurrentProcessExplicitAppUserModelID(AppUserModelId);
        return hresult >= 0;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string appId);
}
