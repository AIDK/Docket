namespace Docket.Core.Vat;

/// <summary>One customer of the VAT workbook: code and name only. Amounts are never read.</summary>
public sealed record VatCustomer(string Code, string Name);
