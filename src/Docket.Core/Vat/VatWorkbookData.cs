namespace Docket.Core.Vat;

/// <summary>What was read from the VAT workbook: the period and the customers listed for it.</summary>
/// <param name="Period">The period as text, for example "202611".</param>
/// <param name="Customers">Customers whose period equals <paramref name="Period"/>, in sheet order, one per code.</param>
/// <param name="IncompleteRows">Rows of the period that were left out because the code or the name was empty, or the code was repeated.</param>
public sealed record VatWorkbookData(string Period, IReadOnlyList<VatCustomer> Customers, int IncompleteRows);
