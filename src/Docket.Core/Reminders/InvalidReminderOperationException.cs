namespace Docket.Core.Reminders;

/// <summary>An action that does not apply to the reminder's current state (for example, reopening one that is not paid). The message is safe to show.</summary>
public sealed class InvalidReminderOperationException : InvalidOperationException
{
    public InvalidReminderOperationException(string message)
        : base(message)
    {
    }
}
