namespace Docket.Core.Import;

/// <summary>Outcome for one dragged item: ready to register, a duplicate, or a failure. Exactly one of the three is set.</summary>
public sealed class ImportItemResult
{
    private ImportItemResult(string sourceName)
    {
        SourceName = sourceName;
    }

    /// <summary>The name Outlook gave the item (usually the subject). Display only.</summary>
    public string SourceName { get; }

    public StagedEmail? Staged { get; private init; }
    public ParsedEmail? Email { get; private init; }
    public DuplicateMatch? Duplicate { get; private init; }
    public ImportFailure? Failure { get; private init; }

    public bool IsReady => Staged is not null;

    public static ImportItemResult Ready(string sourceName, StagedEmail staged)
        => new(sourceName) { Staged = staged, Email = staged.Email };

    public static ImportItemResult IsDuplicate(string sourceName, ParsedEmail email, DuplicateMatch match)
        => new(sourceName) { Email = email, Duplicate = match };

    public static ImportItemResult Failed(string sourceName, ImportFailure failure)
        => new(sourceName) { Failure = failure };
}
