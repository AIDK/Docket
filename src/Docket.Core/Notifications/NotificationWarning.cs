namespace Docket.Core.Notifications;

/// <summary>The sentence shown on the dashboard and in Settings when Windows blocks, or may hide, Docket's notices.</summary>
public static class NotificationWarning
{
    public const string Blocked = "Windows is blocking Docket's notifications, so payment notices will not appear. Turn them on in Windows Settings under System, Notifications.";
    public const string MaybeHidden = "Do Not Disturb or Focus may be on, so Windows may hide Docket's notices. Missed notices are not lost; open Docket to see what is due.";

    /// <summary>
    /// Empty when there is nothing to warn about. The notifier setting is reliable; Do Not Disturb is only a guess, so it is worded with "may"
    /// and is never shown when the reliable setting could not be read.
    /// </summary>
    public static string Describe(bool settingKnown, bool enabled, DoNotDisturbState doNotDisturb)
    {
        if (!settingKnown)
            return string.Empty;
        if (!enabled)
            return Blocked;
        return doNotDisturb == DoNotDisturbState.PossiblyOn ? MaybeHidden : string.Empty;
    }
}
