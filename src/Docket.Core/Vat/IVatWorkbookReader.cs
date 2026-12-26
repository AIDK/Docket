namespace Docket.Core.Vat;

/// <summary>Reads the customer list for the current period from a copy of the VAT workbook. Never changes the file and never runs macros.</summary>
public interface IVatWorkbookReader
{
    /// <exception cref="VatWorkbookException">The file is not a usable workbook, a sheet or the period is missing.</exception>
    VatWorkbookData Read(string path);
}
