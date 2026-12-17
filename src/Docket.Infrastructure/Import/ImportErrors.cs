using Docket.Core.Import;

namespace Docket.Infrastructure.Import;

/// <summary>Maps file-system exceptions to the import error taxonomy.</summary>
internal static class ImportErrors
{
    private const int ErrorHandleDiskFull = 0x27;
    private const int ErrorDiskFull = 0x70;

    public static bool IsDiskFull(Exception ex)
        => ex is IOException or System.Runtime.InteropServices.COMException
           && ((ex.HResult & 0xFFFF) is ErrorDiskFull or ErrorHandleDiskFull);

    public static ImportFailure FromStorageException(Exception ex) => IsDiskFull(ex)
        ? new ImportFailure(ImportErrorKind.DiskFull, "There is not enough free disk space to import this email. Free some space and try again.")
        : new ImportFailure(ImportErrorKind.StorageFailed, "Docket could not write to its data folder. Check that the folder exists and that you have permission to write to it.");

    public static ImportFailure FromException(Exception ex) => ex switch
    {
        EmailImportException known => known.ToFailure(),
        IOException or UnauthorizedAccessException => FromStorageException(ex),
        _ => new ImportFailure(ImportErrorKind.Unexpected, "Something unexpected went wrong while importing this email. Details were written to the log."),
    };
}
