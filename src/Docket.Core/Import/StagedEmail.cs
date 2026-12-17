namespace Docket.Core.Import;

/// <summary>An email that has been copied, parsed and checked, and is waiting in the staging folder for registration.</summary>
public sealed record StagedEmail(Guid Id, ParsedEmail Email, string ContentHash, string StagingDirectory, long MessageSize);
