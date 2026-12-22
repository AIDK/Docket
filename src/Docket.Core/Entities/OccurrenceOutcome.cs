namespace Docket.Core.Entities;

/// <summary>What happened to one occurrence of a recurring reminder.</summary>
public enum OccurrenceOutcome
{
    Done = 0,

    /// <summary>The next occurrence arrived before this one was marked done.</summary>
    Missed = 1,
}
