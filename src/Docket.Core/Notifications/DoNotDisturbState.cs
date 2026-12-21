namespace Docket.Core.Notifications;

/// <summary>What Windows reports about Do Not Disturb / Focus. Windows has no documented way to ask, so this is a best-effort reading and never proof.</summary>
public enum DoNotDisturbState
{
    /// <summary>Windows could not be asked, or gave an answer Docket does not recognise.</summary>
    Unknown,
    Off,
    /// <summary>Do Not Disturb or Focus appears to be on, so Windows may hide notices.</summary>
    PossiblyOn,
}
