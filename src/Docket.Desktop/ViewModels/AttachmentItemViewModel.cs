using Docket.Core.Entities;
using Docket.Core.Import;

namespace Docket.Desktop.ViewModels;

/// <summary>One attachment of the open reminder, with what is needed to open it.</summary>
public sealed class AttachmentItemViewModel
{
    public AttachmentItemViewModel(Attachment attachment)
    {
        Display = SafeFileName.ForDisplay(attachment.IsInline ? $"{attachment.FileName} (inline)" : attachment.FileName);
        FileName = attachment.FileName;
        StoredFileName = attachment.StoredFileName;
        RelativePath = attachment.FilePath;
        IsRisky = ExecutableFiles.IsRisky(attachment.FileName) || ExecutableFiles.IsRisky(attachment.StoredFileName);
    }

    public string Display { get; }
    public string FileName { get; }
    public string StoredFileName { get; }
    public string RelativePath { get; }
    public bool IsRisky { get; }
}
