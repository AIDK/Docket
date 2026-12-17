namespace Docket.OutlookPoc.Models;

/// <summary>One FILEDESCRIPTORW entry (only the fields that matter here).</summary>
internal sealed record DescriptorInfo(int Index, string FileName, uint Flags, long? Size, uint Attributes);
