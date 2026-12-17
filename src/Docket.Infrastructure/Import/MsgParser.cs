using Docket.Core.Import;
using Docket.Infrastructure.Text;
using MsgReader.Outlook;
using Msg = MsgReader.Outlook.Storage;

namespace Docket.Infrastructure.Import;

/// <summary>Reads metadata from a .msg with MsgReader and extracts every attachment (copies; the .msg is never modified).</summary>
internal sealed class MsgParser
{
    private const int MaxBodyChars = 500_000;
    private const int MaxSubjectChars = 998;

    public MsgParser()
    {
        EncodingRegistration.Register(); // idempotent; without it parsing fails (M1)
    }

    /// <exception cref="EmailImportException">The file is not a readable Outlook message.</exception>
    public ParsedEmail Parse(string msgPath, string attachmentsDirectory, CancellationToken cancellationToken)
    {
        try
        {
            // Own the stream: when MsgReader's constructor throws on a damaged file it can leave its own file handle
            // open on Windows, which would block deleting the staging folder (found by the Windows test run).
            using var file = new FileStream(msgPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var message = new Msg.Message(file, FileAccess.Read, true);

            var attachments = ExtractAttachments(message, attachmentsDirectory, cancellationToken);

            var (senderName, senderEmail) = ReadSender(message);
            var received = message.ReceivedOn ?? message.SentOn;
            var body = message.BodyText;
            if (body is { Length: > MaxBodyChars })
                body = body[..MaxBodyChars];

            var subject = string.IsNullOrWhiteSpace(message.Subject) ? "(no subject)" : message.Subject.Trim();
            if (subject.Length > MaxSubjectChars)
                subject = subject[..MaxSubjectChars];

            return new ParsedEmail(
                subject,
                senderName,
                senderEmail,
                ReadRecipients(message),
                received is null ? null : DuplicateKeys.TruncateToSecond(received.Value.UtcDateTime),
                body,
                ReadMessageId(message),
                attachments);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not EmailImportException and not UnauthorizedAccessException
                                   && (ex is not IOException || ex is EndOfStreamException))
        {
            throw new EmailImportException(
                ImportErrorKind.UnreadableMessage,
                "Docket could not read this email. The message may be damaged, encrypted or in an unsupported format.",
                ex);
        }
    }

    private static (string? Name, string? Email) ReadSender(Msg.Message message)
    {
        var email = message.Sender?.Email;
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@', StringComparison.Ordinal))
        {
            // Internal Exchange senders carry an X.500 address; the transport header has the SMTP one.
            var fromHeader = message.Headers?.From?.Address;
            if (!string.IsNullOrWhiteSpace(fromHeader))
                email = fromHeader;
        }

        // An Exchange distinguished name ("/O=EXCHANGELABS/...") is not an address; better none than a misleading one.
        if (email is not null && !email.Contains('@', StringComparison.Ordinal))
            email = null;

        var name = message.Sender?.DisplayName;
        return (string.IsNullOrWhiteSpace(name) ? null : name.Trim(), DuplicateKeys.NormalizeEmail(email));
    }

    private static List<string> ReadRecipients(Msg.Message message)
        => message.Recipients
            .Where(r => r.Type is RecipientType.To or RecipientType.Cc)
            .Select(r => r.Email)
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string? ReadMessageId(Msg.Message message)
    {
        var fromHeaders = DuplicateKeys.NormalizeMessageId(message.Headers?.MessageId);
        if (fromHeaders is not null)
            return fromHeaders;

        try
        {
            // PR_INTERNET_MESSAGE_ID, for messages stored without transport headers.
            return DuplicateKeys.NormalizeMessageId(message.GetMapiProperty("1035") as string);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private static List<ParsedAttachment> ExtractAttachments(Msg.Message message, string directory, CancellationToken cancellationToken)
    {
        var result = new List<ParsedAttachment>();
        if (message.Attachments.Count == 0)
            return result;

        Directory.CreateDirectory(directory);
        var used = new HashSet<string>();
        var position = 0;

        foreach (var attachment in message.Attachments)
        {
            cancellationToken.ThrowIfCancellationRequested();
            position++;

            switch (attachment)
            {
                case Msg.Attachment file:
                {
                    var stored = UniqueName(file.FileName, $"attachment-{position}", used);
                    var path = Docket.Core.Import.SafeFileName.CombineUnder(directory, stored);
                    var data = file.Data ?? [];
                    File.WriteAllBytes(path, data);
                    result.Add(new ParsedAttachment(
                        Truncate(file.FileName, 500) ?? stored, stored, file.MimeType, data.LongLength, file.IsInline, file.ContentId));
                    break;
                }

                case Msg.Message nested:
                {
                    var original = string.IsNullOrWhiteSpace(nested.FileName)
                        ? $"{nested.Subject ?? "attached message"}.msg"
                        : nested.FileName;
                    var stored = UniqueName(EnsureMsgExtension(original), $"attachment-{position}.msg", used);
                    var path = Docket.Core.Import.SafeFileName.CombineUnder(directory, stored);
                    using (var output = File.Create(path))
                        nested.Save(output);
                    result.Add(new ParsedAttachment(
                        Truncate(original, 500) ?? stored, stored, "application/vnd.ms-outlook", new FileInfo(path).Length, false, null));
                    break;
                }
            }
        }

        return result;
    }

    private static string UniqueName(string? original, string fallback, HashSet<string> used)
        => Docket.Core.Import.SafeFileName.MakeUnique(Docket.Core.Import.SafeFileName.Sanitize(original, fallback), used);

    private static string EnsureMsgExtension(string name)
        => name.EndsWith(".msg", StringComparison.OrdinalIgnoreCase) ? name : name + ".msg";

    private static string? Truncate(string? value, int max)
        => value is { Length: > 0 } ? (value.Length <= max ? value : value[..max]) : null;
}
