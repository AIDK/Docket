using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Docket.OutlookPoc.Ole;

internal static class NativeMethods
{
    public const int CfHdrop = 15;

    // STGM flags for the destination compound file.
    public const uint StgmReadWrite = 0x00000002;
    public const uint StgmShareExclusive = 0x00000010;
    public const uint StgmCreate = 0x00001000;

    [DllImport("ole32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    public static extern void StgCreateDocfile(
        [MarshalAs(UnmanagedType.LPWStr)] string pwcsName, uint grfMode, uint reserved, out IStorage ppstgOpen);

    [DllImport("ole32.dll")]
    public static extern void ReleaseStgMedium(ref STGMEDIUM pmedium);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint RegisterClipboardFormat(string lpszFormat);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClipboardFormatName(uint format, StringBuilder lpszFormatName, int cchMaxCount);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern UIntPtr GlobalSize(IntPtr hMem);

    public static string FormatName(int cf)
    {
        // Registered formats (0xC000..0xFFFF) have names; standard ones are mapped by hand.
        if (cf >= 0xC000)
        {
            var sb = new StringBuilder(256);
            return GetClipboardFormatName((uint)cf, sb, sb.Capacity) > 0 ? sb.ToString() : $"(registered {cf})";
        }

        return cf switch
        {
            1 => "CF_TEXT",
            2 => "CF_BITMAP",
            3 => "CF_METAFILEPICT",
            7 => "CF_OEMTEXT",
            8 => "CF_DIB",
            13 => "CF_UNICODETEXT",
            14 => "CF_ENHMETAFILE",
            15 => "CF_HDROP",
            16 => "CF_LOCALE",
            17 => "CF_DIBV5",
            _ => $"(standard {cf})",
        };
    }
}
