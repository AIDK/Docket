namespace Docket.Core.Startup;

/// <summary>What the start-up check found, and did, about the sign-in task.</summary>
public enum StartupRepairOutcome
{
    /// <summary>Start with Windows is off and there is no task: nothing to do.</summary>
    NotEnabled,

    /// <summary>The task points at the running program: nothing to do.</summary>
    AlreadyCurrent,

    /// <summary>The task pointed somewhere else, or was missing although the setting is on, and was created again for the running program.</summary>
    Repaired,
}
