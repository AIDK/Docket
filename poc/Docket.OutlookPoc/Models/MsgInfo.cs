namespace Docket.OutlookPoc.Models;

internal sealed record MsgInfo(
    string? Subject,
    string? SenderName,
    string? SenderEmail,
    int AttachmentCount,
    int InlineAttachmentCount,
    int NestedMessageCount,
    IReadOnlyList<ExtractedAttachment> Attachments);
