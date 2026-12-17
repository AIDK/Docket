// Docket is a Windows-only application; this COM code is never reached on other platforms (it only compiles there so tests can run on Linux CI).
#pragma warning disable CA1416
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Docket.Core.Import;
using Docket.Core.Storage;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Import.Ole;

/// <summary>
/// Copies dragged Classic Outlook messages (FileGroupDescriptorW + FileContents, IStorage) to .msg files in the staging
/// folder. Synchronous and must run on the thread that received the drop: the data object belongs to Outlook.
/// Design and findings: ADR-002 and docs/M1_FINDINGS.md.
/// </summary>
internal sealed class OutlookDropReader
{
    private const int ChunkSize = 256 * 1024;
    private static readonly byte[] CompoundFileMagic = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];

    private readonly DataPaths _paths;
    private readonly ILogger<OutlookDropReader> _logger;

    public OutlookDropReader(DataPaths paths, ILogger<OutlookDropReader> logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public IReadOnlyList<DroppedItem> CopyToStaging(IDataObject data, long maxBytes)
    {
        IReadOnlyList<DroppedDescriptor> descriptors;
        try
        {
            descriptors = DescriptorReader.Read(data);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            _logger.LogWarning(ex, "Reading the drop descriptors failed.");
            return [Failed("(dropped item)", ImportErrorKind.OutlookReadFailed,
                "Outlook did not hand over the message. Please try dragging it again.")];
        }

        if (descriptors.Count == 0)
        {
            return [Failed("(dropped item)", ImportErrorKind.NotAnOutlookEmail,
                "This is not an email from Classic Outlook. Drag the message from the message list in Classic Outlook for Microsoft 365. New Outlook and Outlook on the web are not supported.")];
        }

        var items = new List<DroppedItem>(descriptors.Count);
        try
        {
            foreach (var descriptor in descriptors)
                items.Add(CopyOne(data, descriptor, maxBytes));
        }
        catch
        {
            // An unexpected failure part-way through: nobody will receive the items copied so far, so remove them.
            foreach (var item in items.Where(i => i.MsgPath is not null))
                DeleteQuietly(Path.GetDirectoryName(item.MsgPath!)!);
            throw;
        }

        _logger.LogInformation("Drop read: {Items} item(s), {Ready} copied.", items.Count, items.Count(i => i.MsgPath is not null));
        return items;
    }

    private DroppedItem CopyOne(IDataObject data, DroppedDescriptor descriptor, long maxBytes)
    {
        var name = string.IsNullOrWhiteSpace(descriptor.FileName) ? "(unnamed item)" : descriptor.FileName;

        // Outlook gives no size for an email. A size means a dragged attachment (M1).
        if (descriptor.Size is not null)
            return Failed(name, ImportErrorKind.AttachmentDragged, AttachmentMessage);

        var id = Guid.NewGuid();
        var directory = Path.Combine(_paths.StagingDirectory, id.ToString("N"));
        var path = Path.Combine(directory, "original.msg");

        try
        {
            Directory.CreateDirectory(directory);
            Fetch(data, descriptor.Index, path);

            var length = new FileInfo(path).Length;
            if (length > maxBytes)
            {
                DeleteQuietly(directory);
                return Failed(name, ImportErrorKind.TooLarge,
                    $"This email is larger than the {maxBytes / (1024 * 1024)} MB that Docket accepts.");
            }

            if (!HasCompoundFileMagic(path))
            {
                DeleteQuietly(directory);
                return Failed(name, ImportErrorKind.AttachmentDragged, AttachmentMessage);
            }

            _logger.LogInformation("Import {ImportId}: copied drop item {Index} ({SourceName}), {Bytes} bytes.", id, descriptor.Index, SafeFileName.ForDisplay(name), length);
            return new DroppedItem(id, name, path, null);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or NotSupportedException)
        {
            _logger.LogWarning(ex, "Import {ImportId}: copying drop item {Index} ({SourceName}) failed, HRESULT 0x{HResult:X8}.", id, descriptor.Index, SafeFileName.ForDisplay(name), ex.HResult);
            DeleteQuietly(directory);
            if (ImportErrors.IsDiskFull(ex))
                return new DroppedItem(id, name, null, ImportErrors.FromStorageException(ex));
            return Failed(name, ImportErrorKind.OutlookReadFailed,
                "Outlook did not hand over the message. Make sure Outlook and Docket are both running without administrator rights, then try again.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Import {ImportId}: copying drop item {Index} ({SourceName}) failed.", id, descriptor.Index, SafeFileName.ForDisplay(name));
            DeleteQuietly(directory);
            var failure = ImportErrors.FromStorageException(ex);
            return new DroppedItem(id, name, null, failure);
        }
    }

    private const string AttachmentMessage =
        "That looks like an attachment, not an email. Drag the email itself from the message list, not a file from inside it.";

    private static void Fetch(IDataObject data, int index, string destinationPath)
    {
        var format = new FORMATETC
        {
            cfFormat = unchecked((short)NativeMethods.RegisterClipboardFormat("FileContents")),
            ptd = IntPtr.Zero,
            dwAspect = DVASPECT.DVASPECT_CONTENT,
            lindex = index,
            tymed = TYMED.TYMED_ISTORAGE | TYMED.TYMED_ISTREAM,
        };

        data.GetData(ref format, out var medium);
        try
        {
            switch (medium.tymed)
            {
                case TYMED.TYMED_ISTORAGE:
                    CopyStorage(medium.unionmember, destinationPath);
                    break;
                case TYMED.TYMED_ISTREAM:
                    CopyStream(medium.unionmember, destinationPath);
                    break;
                default:
                    throw new NotSupportedException("Unexpected storage medium.");
            }
        }
        finally
        {
            NativeMethods.ReleaseStgMedium(ref medium);
        }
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
                Marshal.ReleaseComObject(destination);
            if (source is not null)
                Marshal.ReleaseComObject(source);
        }
    }

    private static void CopyStream(IntPtr streamPointer, string destinationPath)
    {
        IStream? stream = null;
        try
        {
            stream = (IStream)Marshal.GetObjectForIUnknown(streamPointer);
            using var file = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None);
            var buffer = new byte[ChunkSize];
            var readPointer = Marshal.AllocCoTaskMem(sizeof(int));
            try
            {
                while (true)
                {
                    stream.Read(buffer, buffer.Length, readPointer);
                    var read = Marshal.ReadInt32(readPointer);
                    if (read <= 0)
                        break;
                    file.Write(buffer, 0, read);
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(readPointer);
            }
        }
        finally
        {
            if (stream is not null)
                Marshal.ReleaseComObject(stream);
        }
    }

    private static bool HasCompoundFileMagic(string path)
    {
        using var file = File.OpenRead(path);
        var head = new byte[CompoundFileMagic.Length];
        return file.Read(head, 0, head.Length) == head.Length && head.AsSpan().SequenceEqual(CompoundFileMagic);
    }

    private static DroppedItem Failed(string name, ImportErrorKind kind, string message)
        => new(Guid.Empty, name, null, new ImportFailure(kind, message));

    private static void DeleteQuietly(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Leftovers are removed by the startup staging cleanup.
        }
    }
}
