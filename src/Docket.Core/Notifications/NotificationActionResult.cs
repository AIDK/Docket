namespace Docket.Core.Notifications;

/// <summary>The outcome of a button pressed on a notification. <see cref="Message"/> is safe to show to the person.</summary>
/// <param name="Outcome">What happened.</param>
public sealed record NotificationActionResult(NotificationActionOutcome Outcome, string Message);
