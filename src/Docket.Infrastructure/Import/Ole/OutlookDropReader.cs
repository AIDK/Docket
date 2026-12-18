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
    private const int DvETymed = unchecked((int)0x80040069);
    private const int DvEFormatEtc = unchecked((int)0x80040064);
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

        // The descriptor's size flag is NOT used to tell attachments from emails: M1 saw no sizes for emails, but a real
        // Outlook gave them for every email (found in the M3 manual test). The content decides: only an Outlook message
        // is a compound file that MsgReader can open.
        var id = Guid.NewGuid();
        var directory = Path.Combine(_paths.StagingDirectory, id.ToString("N"));
        var path = Path.Combine(directory, "original.msg");

        if (descriptor.Size is > 0 && descriptor.Size > maxBytes)
        {
            // Trust a size only to refuse early: a larger claim is never worth copying.
            _logger.LogInformation("Import {ImportId}: drop item {Index} ({SourceName}) claims {DescriptorSize} bytes, over the limit; not copied.", id, descriptor.Index, SafeFileName.ForDisplay(name), descriptor.Size);
            return Failed(name, ImportErrorKind.TooLarge,
                $"This item is larger than the {maxBytes / (1024 * 1024)} MB that Docket accepts.");
        }

        try
        {
            Directory.CreateDirectory(directory);
            var medium = Fetch(data, descriptor.Index, path, TYMED.TYMED_ISTORAGE | TYMED.TYMED_ISTREAM, maxBytes);
            var magic = HasCompoundFileMagic(path);

            if (!magic && medium != TYMED.TYMED_ISTORAGE)
            {
                // Outlook chose a stream. A message is better asked for as a storage, so ask for exactly that once.
                try
                {
                    // Copied beside the first attempt and swapped in only on success, so a failed retry cannot corrupt what was evaluated.
                    var retryPath = path + ".storage";
                    var retryMedium = Fetch(data, descriptor.Index, retryPath, TYMED.TYMED_ISTORAGE, maxBytes);
                    File.Move(retryPath, path, overwrite: true);
                    medium = retryMedium;
                    magic = HasCompoundFileMagic(path);
                }
                catch (Exception ex) when ((ex is COMException or InvalidCastException or NotSupportedException or IOException or UnauthorizedAccessException) && !ImportErrors.IsDiskFull(ex))
                {
                    File.Delete(path + ".storage");
                    if (ex is COMException { HResult: DvETymed or DvEFormatEtc })
                    {
                        // Expected for plain files such as a PDF: Outlook has no storage form for them.
                        _logger.LogInformation("Import {ImportId}: no storage form offered (HRESULT 0x{HResult:X8}); keeping the stream result.", id, ex.HResult);
                    }
                    else
                    {
                        _logger.LogWarning(ex, "Import {ImportId}: asking for a storage instead of a stream failed, HRESULT 0x{HResult:X8}; keeping the stream result.", id, ex.HResult);
                    }
                }
            }

            var length = new FileInfo(path).Length;
            _logger.LogInformation(
                "Import {ImportId}: drop item {Index} ({SourceName}): descriptor flags 0x{Flags:X8}, descriptor size {DescriptorSize}, medium {Medium}, {Bytes} bytes copied, compound file header {Magic}.",
                id, descriptor.Index, SafeFileName.ForDisplay(name), descriptor.Flags, descriptor.Size?.ToString() ?? "none", medium, length, magic);

            if (length > maxBytes)
            {
                DeleteQuietly(directory);
                return Failed(name, ImportErrorKind.TooLarge,
                    $"This email is larger than the {maxBytes / (1024 * 1024)} MB that Docket accepts.");
            }

            if (!magic)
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
        "That does not look like an Outlook email (it may be an attachment). Drag the email itself from the message list, not a file from inside it.";

    private static TYMED Fetch(IDataObject data, int index, string destinationPath, TYMED accepted, long maxBytes)
    {
        var format = new FORMATETC
        {
            cfFormat = unchecked((short)NativeMethods.RegisterClipboardFormat("FileContents")),
            ptd = IntPtr.Zero,
            dwAspect = DVASPECT.DVASPECT_CONTENT,
            lindex = index,
            tymed = accepted,
        };

        data.GetData(ref format, out var medium);
        try
        {
            var received = medium.tymed;
            switch (medium.tymed)
            {
                case TYMED.TYMED_ISTORAGE:
                    CopyStorage(medium.unionmember, destinationPath);
                    break;
                case TYMED.TYMED_ISTREAM:
                    CopyStream(medium.unionmember, destinationPath, maxBytes);
                    break;
                default:
                    throw new NotSupportedException("Unexpected storage medium.");
            }

            return received;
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

    /// <summary>
    /// Copies a stream, but stops early when the content cannot be an email: as soon as the first bytes are not the compound-file
    /// signature (a dragged attachment), or once more than <paramref name="maxBytes"/> were written (the caller then reports TooLarge).
    /// </summary>
    private static void CopyStream(IntPtr streamPointer, string destinationPath, long maxBytes)
    {
        IStream? stream = null;
        try
        {
            stream = (IStream)Marshal.GetObjectForIUnknown(streamPointer);
            using var file = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None);
            var buffer = new byte[ChunkSize];
            long written = 0;
            var head = new byte[CompoundFileMagic.Length];
            var headLength = 0;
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
                    written += read;
                    if (written > maxBytes)
                        break;
                    if (headLength < head.Length)
                    {
                        var take = Math.Min(read, head.Length - headLength);
                        Array.Copy(buffer, 0, head, headLength, take);
                        headLength += take;
                        if (headLength == head.Length && !head.AsSpan().SequenceEqual(CompoundFileMagic))
                            break;
                    }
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
