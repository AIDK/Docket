using Docket.Core.Entities;
using Docket.Desktop.Presentation;

namespace Docket.Desktop.ViewModels;

/// <summary>One line of a repeating reminder's history: the date it was due and whether it was done or missed.</summary>
public sealed class OccurrenceItemViewModel
{
    public OccurrenceItemViewModel(RecurrenceOccurrence occurrence)
    {
        Date = ReminderText.LongDate(occurrence.DueDate);
        IsMissed = occurrence.Outcome == OccurrenceOutcome.Missed;
        Outcome = IsMissed ? "Missed" : "Done";
    }

    public string Date { get; }
    public string Outcome { get; }
    public bool IsMissed { get; }
}
