namespace Docket.Core.Reminders;

/// <summary>An action that does not apply to the reminder's current state (for example, reopening one that is not paid). The message is safe to show.</summary>
public sealed class InvalidReminderOperationException : InvalidOperationException
{
    public InvalidReminderOperationException(string message, bool refusedByRule = false)
        : base(message)
    {
        RefusedByRule = refusedByRule;
    }

    /// <summary>True when the reminder is in a fine state but a rule refuses the request (for example, a snooze past the next occurrence), so the person must be told.</summary>
    public bool RefusedByRule { get; }
}
