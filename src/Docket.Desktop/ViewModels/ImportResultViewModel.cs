using System.Globalization;
using Docket.Core.Import;

namespace Docket.Desktop.ViewModels;

public enum ImportOutcome
{
    Ready,
    Duplicate,
    Failed,
}

/// <summary>One dragged email as shown on the Import page.</summary>
public sealed class ImportResultViewModel
{
    public ImportResultViewModel(ImportItemResult result)
    {
        Result = result;
        var email = result.Email;

        Title = SafeFileName.ForDisplay(email?.Subject ?? result.SourceName);
        Outcome = result.Failure is not null ? ImportOutcome.Failed
            : result.Duplicate is not null ? ImportOutcome.Duplicate
            : ImportOutcome.Ready;

        if (email is not null)
        {
            var sender = SafeFileName.ForDisplay(email.SenderName ?? email.SenderEmail ?? "Unknown sender");
            var received = email.ReceivedUtc is { } utc
                ? utc.ToLocalTime().ToString("d MMMM yyyy, HH:mm", CultureInfo.CurrentCulture)
                : "date unknown";
            Detail = $"{sender}  ·  received {received}";
            Attachments = [.. email.Attachments.Select(a => SafeFileName.ForDisplay(a.IsInline ? $"{a.FileName} (inline)" : a.FileName))];
        }
        else
        {
            Detail = string.Empty;
            Attachments = [];
        }

        Status = Outcome switch
        {
            ImportOutcome.Failed => result.Failure!.Message,
            ImportOutcome.Duplicate => DuplicateText(result.Duplicate!),
            _ => $"Ready to register. {AttachmentCountText(email!.Attachments.Count)}",
        };
    }

    public ImportItemResult Result { get; }
    public string Title { get; }
    public string Detail { get; }
    public ImportOutcome Outcome { get; }
    public string Status { get; }
    public IReadOnlyList<string> Attachments { get; }
    public bool HasAttachments => Attachments.Count > 0;

    private static string AttachmentCountText(int count) => count switch
    {
        0 => "No attachments.",
        1 => "1 attachment.",
        _ => $"{count} attachments.",
    };

    private static string DuplicateText(DuplicateMatch match) => match.Reason switch
    {
        DuplicateReason.SameMessageId => "Already registered: Outlook's message id matches an email you registered earlier.",
        DuplicateReason.SameSubjectSenderAndDate => "Already registered: same subject, sender and time as an email you registered earlier.",
        _ => "Already registered: this is the same file as an email you registered earlier.",
    };
}
