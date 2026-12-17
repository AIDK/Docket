namespace Docket.Core.Entities;

public class Attachment
{
    public Guid Id { get; set; }
    public Guid PaymentReminderId { get; set; }

    /// <summary>Original file name as sent. Display only; never used to build a path.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>Sanitised, collision-free name used on disk.</summary>
    public string StoredFileName { get; set; } = string.Empty;

    /// <summary>Path relative to the data directory.</summary>
    public string FilePath { get; set; } = string.Empty;

    public string? ContentType { get; set; }
    public long FileSize { get; set; }
    public bool IsInline { get; set; }
    public string? ContentId { get; set; }
    public DateTime CreatedDate { get; set; }
}
