namespace Docket.Infrastructure.Import.Ole;

/// <summary>One entry of FileGroupDescriptorW. <see cref="Size"/> is null when Outlook gave none (always the case for emails, M1).</summary>
internal sealed record DroppedDescriptor(int Index, string FileName, uint Flags, long? Size);
