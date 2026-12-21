namespace Docket.Core.Notifications;

/// <summary>Reads the undocumented Windows quiet-hours value. Anything unexpected is <see cref="DoNotDisturbState.Unknown"/>, never a guess.</summary>
public static class DoNotDisturbParser
{
    /// <summary>0 = off, 1 = priority only, 2 = alarms only.</summary>
    public static DoNotDisturbState Parse(uint? value) => value switch
    {
        0 => DoNotDisturbState.Off,
        1 or 2 => DoNotDisturbState.PossiblyOn,
        _ => DoNotDisturbState.Unknown,
    };
}
