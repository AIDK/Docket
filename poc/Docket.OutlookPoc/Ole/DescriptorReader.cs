using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Docket.OutlookPoc.Models;

namespace Docket.OutlookPoc.Ole;

/// <summary>Parses FILEGROUPDESCRIPTORW / FILEGROUPDESCRIPTOR (ANSI fallback) by hand.</summary>
internal static class DescriptorReader
{
    // FILEDESCRIPTORW: dwFlags(4) clsid(16) sizel(8) pointl(8) dwFileAttributes(4) 3xFILETIME(24)
    //                  nFileSizeHigh(4) nFileSizeLow(4) cFileName[260] wchar(520) = 592 bytes.
    private const int WideSize = 592;
    // FILEDESCRIPTORA has cFileName[260] char = 260 bytes -> 332 bytes.
    private const int AnsiSize = 332;
    private const int NameOffset = 72;

    private const uint FdFileSize = 0x40;

    public static (List<DescriptorInfo> Items, string Source) Read(IDataObject data)
    {
        var wide = ReadHGlobal(data, "FileGroupDescriptorW");
        if (wide is not null)
        {
            return (Parse(wide, WideSize, unicode: true), "FileGroupDescriptorW");
        }

        var ansi = ReadHGlobal(data, "FileGroupDescriptor");
        if (ansi is not null)
        {
            return (Parse(ansi, AnsiSize, unicode: false), "FileGroupDescriptor (ANSI fallback)");
        }

        return ([], "none");
    }

    private static List<DescriptorInfo> Parse(byte[] bytes, int entrySize, bool unicode)
    {
        var list = new List<DescriptorInfo>();
        if (bytes.Length < 4)
        {
            return list;
        }

        var count = BitConverter.ToUInt32(bytes, 0);
        for (var i = 0; i < count; i++)
        {
            var start = 4 + (i * entrySize);
            if (start + entrySize > bytes.Length)
            {
                break;
            }

            var flags = BitConverter.ToUInt32(bytes, start);
            var attrs = BitConverter.ToUInt32(bytes, start + 36);
            var high = BitConverter.ToUInt32(bytes, start + 64);
            var low = BitConverter.ToUInt32(bytes, start + 68);
            long? size = (flags & FdFileSize) != 0 ? ((long)high << 32) | low : null;

            string name;
            if (unicode)
            {
                name = Encoding.Unicode.GetString(bytes, start + NameOffset, 520);
            }
            else
            {
                name = Encoding.Default.GetString(bytes, start + NameOffset, 260);
            }

            var nul = name.IndexOf('\0');
            if (nul >= 0)
            {
                name = name[..nul];
            }

            list.Add(new DescriptorInfo(i, name, flags, size, attrs));
        }

        return list;
    }

    private static byte[]? ReadHGlobal(IDataObject data, string formatName)
    {
        var format = new FORMATETC
        {
            cfFormat = unchecked((short)NativeMethods.RegisterClipboardFormat(formatName)),
            ptd = IntPtr.Zero,
            dwAspect = DVASPECT.DVASPECT_CONTENT,
            lindex = -1,
            tymed = TYMED.TYMED_HGLOBAL,
        };

        try
        {
            if (data.QueryGetData(ref format) != 0)
            {
                return null;
            }

            data.GetData(ref format, out var medium);
            try
            {
                if (medium.tymed != TYMED.TYMED_HGLOBAL || medium.unionmember == IntPtr.Zero)
                {
                    return null;
                }

                var size = (int)NativeMethods.GlobalSize(medium.unionmember);
                var ptr = NativeMethods.GlobalLock(medium.unionmember);
                if (ptr == IntPtr.Zero || size <= 0)
                {
                    return null;
                }

                try
                {
                    var bytes = new byte[size];
                    Marshal.Copy(ptr, bytes, 0, size);
                    return bytes;
                }
                finally
                {
                    NativeMethods.GlobalUnlock(medium.unionmember);
                }
            }
            finally
            {
                NativeMethods.ReleaseStgMedium(ref medium);
            }
        }
        catch (COMException)
        {
            return null;
        }
    }
}
