using Docket.Core.Import;

namespace Docket.Infrastructure.Import;

/// <summary>One dragged item after the copy step: either a staged .msg file or a failure.</summary>
internal sealed record DroppedItem(Guid Id, string SourceName, string? MsgPath, ImportFailure? Failure);
