namespace Docket.Core.Import;

/// <summary>Metadata read from the .msg. Message-ID and sender address are stored normalised (see <see cref="DuplicateKeys"/>).</summary>
public sealed record ParsedEmail(
    string Subject,
    string? SenderName,
    string? SenderEmail,
    IReadOnlyList<string> Recipients,
    DateTime? ReceivedUtc,
    string? Body,
    string? MessageId,
    IReadOnlyList<ParsedAttachment> Attachments);
