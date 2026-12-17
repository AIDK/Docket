namespace Docket.Core.Entities;

/// <summary>How the reminder date is derived from the due date.</summary>
public enum ReminderPreference
{
    OnDueDate = 0,
    OneDayBefore = 1,
    ThreeDaysBefore = 3,
    SevenDaysBefore = 7,
    Custom = 100,
}
