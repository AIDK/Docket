using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Docket.Desktop.Interop;

/// <summary>
/// Tints the native title bar with the Docket colours (Windows 11 build 22000+). The system caption buttons,
/// snap layouts and keyboard behaviour stay native. On older Windows, or with a high-contrast theme,
/// nothing is changed and the system title bar is used.
/// </summary>
internal static class WindowCaptionColors
{
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void Apply(Window window, Color caption, Color text, Color border)
    {
        if (SystemParameters.HighContrast)
            return;

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;

        // Failure (unsupported OS) is harmless: the default title bar stays.
        Set(handle, DwmwaCaptionColor, caption);
        Set(handle, DwmwaTextColor, text);
        Set(handle, DwmwaBorderColor, border);
    }

    private static void Set(IntPtr handle, int attribute, Color color)
    {
        var colorRef = color.R | (color.G << 8) | (color.B << 16); // COLORREF is 0x00BBGGRR
        _ = DwmSetWindowAttribute(handle, attribute, ref colorRef, sizeof(int));
    }
}
