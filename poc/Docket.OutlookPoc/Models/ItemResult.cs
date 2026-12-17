namespace Docket.OutlookPoc.Models;

internal sealed class ItemResult
{
    public required int Index { get; init; }
    public string DescriptorName { get; set; } = "";
    public long? DescriptorSize { get; set; }

    /// <summary>Per-tymed answer of QueryGetData for FileContents at this index, e.g. "ISTORAGE=yes, ISTREAM=no".</summary>
    public string TymedSupport { get; set; } = "";

    public string? TymedReceived { get; set; }
    public string? SavedPath { get; set; }
    public long BytesSaved { get; set; }
    public long FetchMs { get; set; }
    public bool HasCompoundFileHeader { get; set; }
    public string? FetchError { get; set; }

    public MsgInfo? Msg { get; set; }
    public string? ParseError { get; set; }
    public long ParseMs { get; set; }

    public bool Saved => FetchError is null && SavedPath is not null && BytesSaved > 0;
    public bool Parsed => Msg is not null && ParseError is null;
}
