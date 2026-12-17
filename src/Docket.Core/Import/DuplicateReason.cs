namespace Docket.Core.Import;

public enum DuplicateReason
{
    /// <summary>Byte-identical file.</summary>
    SameContent,

    /// <summary>Same Internet Message-ID.</summary>
    SameMessageId,

    /// <summary>Same subject, sender and received time.</summary>
    SameSubjectSenderAndDate,
}
