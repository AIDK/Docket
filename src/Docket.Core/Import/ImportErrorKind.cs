namespace Docket.Core.Import;

/// <summary>Why an import failed. Each kind has its own plain-language message for the user.</summary>
public enum ImportErrorKind
{
    NotAnOutlookEmail,
    AttachmentDragged,
    OutlookReadFailed,
    UnreadableMessage,
    TooLarge,
    DiskFull,
    StorageFailed,
    Duplicate,
    Unexpected,
}
