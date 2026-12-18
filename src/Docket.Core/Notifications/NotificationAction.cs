using Docket.Core.Reminders;

namespace Docket.Core.Notifications;

/// <summary>
/// A choice made on a notification, in the form it travels through Windows: a few text values on the button that was
/// pressed. <see cref="ReminderId"/> is empty for the summary notification, which can only open Docket.
/// </summary>
public sealed record NotificationAction(NotificationActionKind Kind, Guid? ReminderId, SnoozeOption? Snooze = null)
{
    public const string ActionKey = "action";
    public const string ReminderKey = "reminder";
    public const string SnoozeInputKey = "snooze";

    private const string OpenValue = "open";
    private const string MarkPaidValue = "paid";
    private const string SnoozeValue = "snooze";

    public const string TomorrowChoice = "tomorrow";
    public const string ThreeDaysChoice = "3days";
    public const string OneWeekChoice = "1week";

    public static string ValueOf(NotificationActionKind kind) => kind switch
    {
        NotificationActionKind.Open => OpenValue,
        NotificationActionKind.MarkPaid => MarkPaidValue,
        NotificationActionKind.Snooze => SnoozeValue,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static string ChoiceOf(SnoozeOption option) => option switch
    {
        SnoozeOption.Tomorrow => TomorrowChoice,
        SnoozeOption.InThreeDays => ThreeDaysChoice,
        SnoozeOption.InOneWeek => OneWeekChoice,
        _ => throw new ArgumentOutOfRangeException(nameof(option), option, null),
    };

    /// <summary>
    /// Reads the values Windows hands back. Anything unknown or malformed gives false, so a stale or tampered notification
    /// button is ignored instead of guessed at. A missing snooze choice means "tomorrow".
    /// </summary>
    public static bool TryParse(string? action, string? reminderId, string? snoozeChoice, out NotificationAction? result)
    {
        result = null;
        Guid? id = null;
        if (!string.IsNullOrWhiteSpace(reminderId))
        {
            if (!Guid.TryParse(reminderId, out var parsed))
                return false;
            id = parsed;
        }

        switch (action)
        {
            case OpenValue:
                result = new NotificationAction(NotificationActionKind.Open, id);
                return true;
            case MarkPaidValue when id is not null:
                result = new NotificationAction(NotificationActionKind.MarkPaid, id);
                return true;
            case SnoozeValue when id is not null:
                SnoozeOption option;
                switch (snoozeChoice)
                {
                    case null or "" or TomorrowChoice:
                        option = SnoozeOption.Tomorrow;
                        break;
                    case ThreeDaysChoice:
                        option = SnoozeOption.InThreeDays;
                        break;
                    case OneWeekChoice:
                        option = SnoozeOption.InOneWeek;
                        break;
                    default:
                        return false;
                }

                result = new NotificationAction(NotificationActionKind.Snooze, id, option);
                return true;
            default:
                return false;
        }
    }
}
