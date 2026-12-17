namespace Docket.OutlookPoc.Models;

internal sealed class DropResult
{
    public required int Number { get; init; }
    public required DateTimeOffset StartedAt { get; init; }
    public required string Scenario { get; init; }
    public required string Folder { get; init; }
    public string DataObjectPath { get; set; } = "";
    public List<FormatInfo> Formats { get; } = [];
    public List<DescriptorInfo> Descriptors { get; } = [];
    public List<ItemResult> Items { get; } = [];
    public List<string> Notes { get; } = [];
    public long TotalMs { get; set; }
}
