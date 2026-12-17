namespace Docket.Core.Import;

/// <summary>An attachment already extracted to the staging folder.</summary>
/// <param name="FileName">Name as sent. Display only; never used to build a path.</param>
/// <param name="StoredFileName">Sanitised, collision-free name used on disk.</param>
public sealed record ParsedAttachment(
    string FileName,
    string StoredFileName,
    string? ContentType,
    long Size,
    bool IsInline,
    string? ContentId);
