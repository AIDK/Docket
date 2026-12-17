namespace Docket.Core.Import;

/// <summary>Thrown by the import service when an operation fails for a reason the user can be told about.</summary>
public sealed class EmailImportException : Exception
{
    public EmailImportException(ImportErrorKind kind, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
    }

    public ImportErrorKind Kind { get; }

    public ImportFailure ToFailure() => new(Kind, Message);
}
