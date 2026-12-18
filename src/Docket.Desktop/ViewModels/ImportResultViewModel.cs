using CommunityToolkit.Mvvm.ComponentModel;
using Docket.Core.Import;
using Docket.Desktop.Presentation;

namespace Docket.Desktop.ViewModels;

public enum ImportOutcome
{
    Ready,
    Duplicate,
    Failed,
    Registered,
    Skipped,
}

/// <summary>One dragged email as listed on the Import page. A ready one turns into Registered or Skipped once the person has dealt with it.</summary>
public sealed partial class ImportResultViewModel : ObservableObject
{
    public ImportResultViewModel(ImportItemResult result)
    {
        Result = result;
        var email = result.Email;

        Title = SafeFileName.ForDisplay(email?.Subject ?? result.SourceName);
        _outcome = result.Failure is not null ? ImportOutcome.Failed
            : result.Duplicate is not null ? ImportOutcome.Duplicate
            : ImportOutcome.Ready;

        if (email is not null)
        {
            var sender = SafeFileName.ForDisplay(email.SenderName ?? email.SenderEmail ?? "Unknown sender");
            Detail = email.ReceivedUtc is null
                ? $"{sender}  ·  received date unknown"
                : $"{sender}  ·  received {ReminderText.Received(email.ReceivedUtc)}";
            Attachments = [.. email.Attachments.Select(a => SafeFileName.ForDisplay(a.IsInline ? $"{a.FileName} (inline)" : a.FileName))];
        }
        else
        {
            Detail = string.Empty;
            Attachments = [];
        }

        _status = _outcome switch
        {
            ImportOutcome.Failed => result.Failure!.Message,
            ImportOutcome.Duplicate => DuplicateText(result.Duplicate!),
            _ => "Ready to register.",
        };
    }

    public ImportItemResult Result { get; }
    public string Title { get; }
    public string Detail { get; }
    public IReadOnlyList<string> Attachments { get; }
    public bool HasAttachments => Attachments.Count > 0;

    [ObservableProperty]
    private ImportOutcome _outcome;

    [ObservableProperty]
    private string _status;

    public void MarkRegistered()
    {
        Outcome = ImportOutcome.Registered;
        Status = "Registered. The reminder was saved.";
    }

    public void MarkDuplicate(string message)
    {
        Outcome = ImportOutcome.Duplicate;
        Status = message;
    }

    public void MarkSkipped()
    {
        Outcome = ImportOutcome.Skipped;
        Status = "Skipped. Nothing was saved.";
    }

    private static string DuplicateText(DuplicateMatch match) => match.Reason switch
    {
        DuplicateReason.SameMessageId => "Already registered: Outlook's message id matches an email you registered earlier.",
        DuplicateReason.SameSubjectSenderAndDate => "Already registered: same subject, sender and time as an email you registered earlier.",
        _ => "Already registered: this is the same file as an email you registered earlier.",
    };
}
