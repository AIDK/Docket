using Docket.Core.Entities;

namespace Docket.Core.Vat;

/// <summary>One reminder to create from the review screen.</summary>
public sealed record VatReminderRequest(string Code, string Name, DateOnly? DueDate);
