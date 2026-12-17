namespace Docket.Core.Import;

/// <summary>A failed import with a message that is safe and clear enough to show to the user as is.</summary>
public sealed record ImportFailure(ImportErrorKind Kind, string Message);
