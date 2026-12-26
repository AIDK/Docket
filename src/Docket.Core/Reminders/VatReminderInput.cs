using Docket.Core.Entities;

namespace Docket.Core.Reminders;

/// <summary>What is needed to create one VAT reminder.</summary>
public sealed record VatReminderInput(string Code, string Name, string Period, DateOnly? DueDate, ReminderPreference Preference);
