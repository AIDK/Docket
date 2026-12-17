using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Docket.Infrastructure.Import.Ole;

internal static class NativeMethods
{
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

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern UIntPtr GlobalSize(IntPtr hMem);
}
