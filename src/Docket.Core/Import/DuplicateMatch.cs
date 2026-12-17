namespace Docket.Core.Import;

/// <param name="ExistingReminderId">The reminder already registered; null when the match is another email in the same drop.</param>
public sealed record DuplicateMatch(DuplicateReason Reason, Guid? ExistingReminderId, string ExistingSubject);
