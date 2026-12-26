using Docket.Core.Entities;

namespace Docket.Core.Vat;

/// <summary>Imports the VAT workbook and creates VAT reminders from it.</summary>
public interface IVatService
{
    /// <summary>
    /// Copies the workbook at <paramref name="sourcePath"/> into the data folder (the original is only read, with sharing, so it may be open in Excel)
    /// and reads the copy. Customers that already have a VAT reminder for the period (archived included) are left out.
    /// Throws <see cref="VatWorkbookException"/> with a message for the person when that is not possible.
    /// </summary>
    Task<VatImportPreview> ImportAsync(string sourcePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates one reminder per request. A customer that already has a reminder for the period is skipped (another import may have created it meanwhile).
    /// Returns the reminders created. Throws <see cref="Reminders.InvalidReminderOperationException"/> for invalid input; nothing is created then.
    /// </summary>
    Task<IReadOnlyList<PaymentReminder>> CreateRemindersAsync(string period, IReadOnlyList<VatReminderRequest> requests, ReminderPreference preference, CancellationToken cancellationToken = default);
}
