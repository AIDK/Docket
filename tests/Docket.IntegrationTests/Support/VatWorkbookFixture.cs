using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Docket.IntegrationTests.Support;

/// <summary>Builds a small macro-enabled workbook shaped like the real VAT workbook: "control" with the period in C6, "schedule" with the header on row 16.</summary>
internal static class VatWorkbookFixture
{
    public sealed record Row(string? Code, string? Name, string? Period, string? Amount = "1234.56", bool PeriodAsNumber = false);

    public static string Create(
        string path, string? period, IEnumerable<Row> rows, string controlName = "control", string scheduleName = "schedule",
        bool periodAsNumber = false, bool includeControl = true, bool includeSchedule = true, bool macroEnabled = true)
    {
        using var document = SpreadsheetDocument.Create(path, macroEnabled ? SpreadsheetDocumentType.MacroEnabledWorkbook : SpreadsheetDocumentType.Workbook);
        var workbookPart = document.AddWorkbookPart();
        workbookPart.Workbook = new Workbook(new Sheets());
        var sheets = workbookPart.Workbook.Sheets!;

        uint id = 1;
        if (includeControl)
        {
            var part = workbookPart.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            data.Append(RowOf(4, ("A4", Text("VAT module"))));
            data.Append(RowOf(6, ("B6", Text("VAT period")), ("C6", period is null ? null : periodAsNumber ? Number(period) : Text(period))));
            data.Append(RowOf(7, ("B7", Text("Due at SARS")), ("C7", Number("46000"))));
            part.Worksheet = new Worksheet(data);
            sheets.Append(new Sheet { Id = workbookPart.GetIdOfPart(part), SheetId = id++, Name = controlName });
        }

        if (includeSchedule)
        {
            var part = workbookPart.AddNewPart<WorksheetPart>();
            var data = new SheetData();
            data.Append(RowOf(1, ("B1", Text("Customer code")), ("C1", Text("Name"))));
            data.Append(RowOf(16, ("B16", Text("Code")), ("C16", Text("Customer")), ("D16", Text("Period")), ("F16", Text("Amount"))));
            // A look-alike row above the header must never be picked up.
            data.Append(RowOf(15, ("B15", Text("ZZ99")), ("C15", Text("Not a customer")), ("D15", Text(period ?? "")), ("F15", Number("1"))));
            uint r = 17;
            foreach (var row in rows)
            {
                data.Append(RowOf(r, (Ref("B", r), row.Code is null ? null : Text(row.Code)), (Ref("C", r), row.Name is null ? null : Text(row.Name)),
                    (Ref("D", r), row.Period is null ? null : row.PeriodAsNumber ? Number(row.Period) : Text(row.Period)),
                    (Ref("F", r), row.Amount is null ? null : Number(row.Amount))));
                r++;
            }

            part.Worksheet = new Worksheet(data);
            sheets.Append(new Sheet { Id = workbookPart.GetIdOfPart(part), SheetId = id, Name = scheduleName });
        }

        workbookPart.Workbook.Save();
        return path;
    }

    private static string Ref(string column, uint row) => column + row;

    private static Cell Text(string value) => new() { DataType = CellValues.InlineString, InlineString = new InlineString(new Text(value)) };

    private static Cell Number(string value) => new() { CellValue = new CellValue(value) };

    private static DocumentFormat.OpenXml.Spreadsheet.Row RowOf(uint index, params (string Reference, Cell? Cell)[] cells)
    {
        var row = new DocumentFormat.OpenXml.Spreadsheet.Row { RowIndex = index };
        foreach (var (reference, cell) in cells)
        {
            if (cell is null)
                continue;
            cell.CellReference = reference;
            row.Append(cell);
        }

        return row;
    }
}
