using System.Globalization;
using Docket.Core.Vat;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Docket.Infrastructure.Vat;

/// <summary>
/// Reads the "control" and "schedule" sheets of the VAT workbook with the Open XML SDK. This only parses the file: macros in an .xlsm
/// are never run, and the file is opened read-only. Sheet names are matched ignoring case.
/// <list type="bullet">
/// <item>control!C6 is the VAT period (the due date in C7 is not used).</item>
/// <item>schedule: the header is row 16, data starts at row 17; B is the customer code, C the name, D the period (as text).
/// Column F (the amount) is never read.</item>
/// </list>
/// </summary>
public sealed class VatWorkbookReader : IVatWorkbookReader
{
    public const string ControlSheet = "control";
    public const string ScheduleSheet = "schedule";
    public const string PeriodCell = "C6";
    public const uint FirstDataRow = 17;

    public VatWorkbookData Read(string path)
    {
        try
        {
            using var document = SpreadsheetDocument.Open(path, isEditable: false, new OpenSettings { AutoSave = false });
            var workbookPart = document.WorkbookPart ?? throw new VatWorkbookException("This file is not an Excel workbook Docket can read.");
            var shared = workbookPart.SharedStringTablePart?.SharedStringTable;

            var control = Sheet(workbookPart, ControlSheet);
            var schedule = Sheet(workbookPart, ScheduleSheet);

            var period = Normalise(CellText(control, PeriodCell, shared));
            if (period.Length == 0)
                throw new VatWorkbookException($"The VAT period is empty. Docket expects it in cell {PeriodCell} of the \"{ControlSheet}\" sheet.");

            var customers = new List<VatCustomer>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var incomplete = 0;
            var data = schedule.Worksheet?.GetFirstChild<SheetData>();
            foreach (var row in data?.Elements<Row>() ?? [])
            {
                if (row.RowIndex is null || row.RowIndex.Value < FirstDataRow)
                    continue;

                string? code = null, name = null, rowPeriod = null;
                foreach (var cell in row.Elements<Cell>())
                {
                    switch (ColumnOf(cell.CellReference?.Value))
                    {
                        case "B": code = Normalise(ValueOf(cell, shared)); break;
                        case "C": name = Normalise(ValueOf(cell, shared)); break;
                        case "D": rowPeriod = Normalise(ValueOf(cell, shared)); break;
                    }
                }

                if (!string.Equals(rowPeriod, period, StringComparison.Ordinal))
                    continue; // another period, or a blank row

                if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(name) || !seen.Add(code))
                {
                    incomplete++;
                    continue;
                }

                customers.Add(new VatCustomer(code, name));
            }

            return new VatWorkbookData(period, customers, incomplete);
        }
        catch (VatWorkbookException)
        {
            throw;
        }
        catch (Exception ex) when (ex is OpenXmlPackageException or InvalidDataException or FileFormatException or System.Xml.XmlException
                                       or IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            throw new VatWorkbookException("The file could not be read as an Excel workbook. Is it the right file, and is it complete?", ex);
        }
    }

    private static WorksheetPart Sheet(WorkbookPart workbookPart, string name)
    {
        var sheet = workbookPart.Workbook?.Sheets?.Elements<Sheet>()
            .FirstOrDefault(s => string.Equals(s.Name?.Value?.Trim(), name, StringComparison.OrdinalIgnoreCase));
        if (sheet?.Id?.Value is not { } relationship)
            throw new VatWorkbookException($"The workbook has no \"{name}\" sheet. Is this the VAT workbook?");

        return workbookPart.GetPartById(relationship) as WorksheetPart
            ?? throw new VatWorkbookException($"The \"{name}\" sheet cannot be read.");
    }

    private static string CellText(WorksheetPart sheet, string reference, SharedStringTable? shared)
    {
        var cell = sheet.Worksheet?.Descendants<Cell>().FirstOrDefault(c => string.Equals(c.CellReference?.Value, reference, StringComparison.OrdinalIgnoreCase));
        return cell is null ? string.Empty : ValueOf(cell, shared);
    }

    /// <summary>The cell as text: shared and inline strings, formula results, and numbers without a trailing ".0" (a period such as 202611 may be stored as a number).</summary>
    private static string ValueOf(Cell cell, SharedStringTable? shared)
    {
        var raw = cell.CellValue?.Text;
        var type = cell.DataType?.Value;
        if (type == CellValues.SharedString)
        {
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) || shared is null)
                return string.Empty;
            return shared.Elements<SharedStringItem>().ElementAtOrDefault(index)?.InnerText ?? string.Empty;
        }

        if (type == CellValues.InlineString)
            return cell.InlineString?.InnerText ?? string.Empty;
        if (type == CellValues.Boolean || type == CellValues.Error)
            return string.Empty;
        if (raw is null)
            return string.Empty;

        // Numbers (and the cached text result of a formula).
        if (type is null || type == CellValues.Number)
        {
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number == Math.Floor(number) && Math.Abs(number) < 1e15)
                return ((long)number).ToString(CultureInfo.InvariantCulture);
        }

        return raw;
    }

    private static string Normalise(string? value) => value?.Trim() ?? string.Empty;

    private static string ColumnOf(string? reference)
        => reference is null ? string.Empty : new string([.. reference.TakeWhile(char.IsLetter)]).ToUpperInvariant();
}
