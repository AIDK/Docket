namespace Docket.Core.Vat;

/// <summary>The result of importing the workbook: the customers that still need a reminder for the period.</summary>
/// <param name="NewCustomers">Customers of the period with no VAT reminder yet (archived ones count as existing).</param>
/// <param name="AlreadyCreated">How many customers of the period already have a reminder and were skipped.</param>
/// <param name="IncompleteRows">Rows left out because of a missing code or name, or a repeated code.</param>
public sealed record VatImportPreview(string Period, IReadOnlyList<VatCustomer> NewCustomers, int AlreadyCreated, int IncompleteRows);
