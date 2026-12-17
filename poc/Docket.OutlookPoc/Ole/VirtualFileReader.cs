using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Docket.OutlookPoc.Models;
using IComStream = System.Runtime.InteropServices.ComTypes.IStream;

namespace Docket.OutlookPoc.Ole;

/// <summary>Fetches one FileContents item (by lindex) and writes it to disk, whatever medium Outlook uses.</summary>
internal static class VirtualFileReader
{
    private const int ChunkSize = 1024 * 256;
    private static readonly byte[] CompoundFileMagic = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];

    public static void FetchToFile(IDataObject data, int index, string destinationPath, ItemResult result)
    {
        var cf = unchecked((short)NativeMethods.RegisterClipboardFormat("FileContents"));
        result.TymedSupport = DescribeSupport(data, cf, index);

        var format = new FORMATETC
        {
            cfFormat = cf,
            ptd = IntPtr.Zero,
            dwAspect = DVASPECT.DVASPECT_CONTENT,
            lindex = index,
            tymed = TYMED.TYMED_ISTORAGE | TYMED.TYMED_ISTREAM | TYMED.TYMED_HGLOBAL,
        };

        var sw = Stopwatch.StartNew();
        STGMEDIUM medium = default;
        var haveMedium = false;
        try
        {
            data.GetData(ref format, out medium);
            haveMedium = true;
            result.TymedReceived = medium.tymed.ToString();

            switch (medium.tymed)
            {
                case TYMED.TYMED_ISTORAGE:
                    CopyStorage(medium.unionmember, destinationPath);
                    break;
                case TYMED.TYMED_ISTREAM:
                    CopyStream(medium.unionmember, destinationPath);
                    break;
                case TYMED.TYMED_HGLOBAL:
                    CopyHGlobal(medium.unionmember, destinationPath);
                    break;
                default:
                    throw new NotSupportedException($"Unexpected medium {medium.tymed}.");
            }

            result.SavedPath = destinationPath;
            result.BytesSaved = new FileInfo(destinationPath).Length;
            result.HasCompoundFileHeader = StartsWithCompoundFileMagic(destinationPath);
        }
        catch (Exception ex)
        {
            result.FetchError = $"{ex.GetType().Name} (HRESULT 0x{ex.HResult:X8}): {ex.Message}";
        }
        finally
        {
            if (haveMedium)
            {
                NativeMethods.ReleaseStgMedium(ref medium);
            }

            sw.Stop();
            result.FetchMs = sw.ElapsedMilliseconds;
        }
    }

    private static string DescribeSupport(IDataObject data, short cf, int index)
    {
        var parts = new List<string>();
        foreach (var tymed in new[] { TYMED.TYMED_ISTORAGE, TYMED.TYMED_ISTREAM, TYMED.TYMED_HGLOBAL })
        {
            var probe = new FORMATETC
            {
                cfFormat = cf,
                ptd = IntPtr.Zero,
                dwAspect = DVASPECT.DVASPECT_CONTENT,
                lindex = index,
                tymed = tymed,
            };

            string answer;
            try
            {
                var hr = data.QueryGetData(ref probe);
                answer = hr == 0 ? "yes" : $"no (0x{hr:X8})";
            }
            catch (Exception ex)
            {
                answer = $"error ({ex.GetType().Name})";
            }

            parts.Add($"{tymed.ToString().Replace("TYMED_", "")}={answer}");
        }

        return string.Join(", ", parts);
    }

    private static void CopyStorage(IntPtr storagePointer, string destinationPath)
    {
        IStorage? source = null;
        IStorage? destination = null;
        try
        {
            source = (IStorage)Marshal.GetObjectForIUnknown(storagePointer);
            NativeMethods.StgCreateDocfile(
                destinationPath,
                NativeMethods.StgmCreate | NativeMethods.StgmReadWrite | NativeMethods.StgmShareExclusive,
                0,
                out destination);
            source.CopyTo(0, null, IntPtr.Zero, destination);
            destination.Commit(0);
        }
        finally
        {
            // Release the destination first so the file is flushed and closed before anything reads it.
            if (destination is not null)
            {
                Marshal.ReleaseComObject(destination);
            }

            if (source is not null)
            {
                Marshal.ReleaseComObject(source);
            }
        }
    }

    private static void CopyStream(IntPtr streamPointer, string destinationPath)
    {
        IComStream? stream = null;
        try
        {
            stream = (IComStream)Marshal.GetObjectForIUnknown(streamPointer);
            using var file = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None);
            var buffer = new byte[ChunkSize];
            var readPtr = Marshal.AllocCoTaskMem(sizeof(int));
            try
            {
                while (true)
                {
                    stream.Read(buffer, buffer.Length, readPtr);
                    var read = Marshal.ReadInt32(readPtr);
                    if (read <= 0)
                    {
                        break;
                    }

                    file.Write(buffer, 0, read);
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(readPtr);
            }
        }
        finally
        {
            if (stream is not null)
            {
                Marshal.ReleaseComObject(stream);
            }
        }
    }

    private static void CopyHGlobal(IntPtr hGlobal, string destinationPath)
    {
        var size = (int)NativeMethods.GlobalSize(hGlobal);
        var ptr = NativeMethods.GlobalLock(hGlobal);
        if (ptr == IntPtr.Zero)
        {
            throw new InvalidOperationException("GlobalLock failed.");
        }

        try
        {
            var bytes = new byte[size];
            Marshal.Copy(ptr, bytes, 0, size);
            File.WriteAllBytes(destinationPath, bytes);
        }
        finally
        {
            NativeMethods.GlobalUnlock(hGlobal);
        }
    }

    private static bool StartsWithCompoundFileMagic(string path)
    {
        using var f = File.OpenRead(path);
        var head = new byte[CompoundFileMagic.Length];
        return f.Read(head, 0, head.Length) == head.Length && head.AsSpan().SequenceEqual(CompoundFileMagic);
    }
}
