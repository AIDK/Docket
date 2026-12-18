namespace Docket.Infrastructure.Import.Ole;

/// <summary>One entry of FileGroupDescriptorW. <see cref="Size"/> is null when Outlook gave none. Real Classic Outlook gives one for emails too, so it is informational only (an over-limit size refuses early).</summary>
internal sealed record DroppedDescriptor(int Index, string FileName, uint Flags, long? Size);
