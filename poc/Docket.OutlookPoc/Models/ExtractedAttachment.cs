namespace Docket.OutlookPoc.Models;

internal sealed record ExtractedAttachment(
    string OriginalName,
    string SavedAs,
    long Bytes,
    bool IsInline,
    bool IsNestedMessage,
    bool IsExecutableExtension,
    string? Error);
