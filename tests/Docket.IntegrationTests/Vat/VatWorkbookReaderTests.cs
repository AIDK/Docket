using Docket.Core.Vat;
using Docket.Infrastructure.Vat;
using Docket.IntegrationTests.Support;
using static Docket.IntegrationTests.Support.VatWorkbookFixture;

namespace Docket.IntegrationTests.Vat;

public sealed class VatWorkbookReaderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "docket-vat-reader", Guid.NewGuid().ToString("N"));
    private readonly VatWorkbookReader _reader = new();

    public VatWorkbookReaderTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private string Path_(string name = "book.xlsm") => Path.Combine(_dir, name);

    [Fact]
    public void Read_MatchingRows_ReturnsOnlyThePeriodsCustomersInSheetOrder()
    {
        var path = Create(Path_(), "202611",
        [
            new Row("A101", "Arterial Enterprises (Pty) Ltd", "202611"),
            new Row("B202", "Old Customer", "202610"),
            new Row("C303", "Charlie Trading", "202611"),
        ]);

        var data = _reader.Read(path);

        Assert.Equal("202611", data.Period);
        Assert.Equal([new VatCustomer("A101", "Arterial Enterprises (Pty) Ltd"), new VatCustomer("C303", "Charlie Trading")], data.Customers);
        Assert.Equal(0, data.IncompleteRows);
    }

    [Fact]
    public void Read_PeriodStoredAsNumberOnBothSheets_StillMatches()
    {
        var path = Create(Path_(), "202611", [new Row("A1", "Acme", "202611", PeriodAsNumber: true), new Row("B2", "Beta", "202611")], periodAsNumber: true);

        var data = _reader.Read(path);

        Assert.Equal("202611", data.Period);
        Assert.Equal(["A1", "B2"], data.Customers.Select(c => c.Code));
    }

    [Fact]
    public void Read_SheetNamesInAnyCase_AreFound()
    {
        var path = Create(Path_(), "202611", [new Row("A1", "Acme", "202611")], controlName: "Control", scheduleName: "SCHEDULE");

        Assert.Single(_reader.Read(path).Customers);
    }

    [Fact]
    public void Read_RowsAboveTheDataRows_AreIgnored()
    {
        // The fixture puts a matching look-alike row on row 15 (above the header) and one at the very top.
        var path = Create(Path_(), "202611", [new Row("A1", "Acme", "202611")]);

        var data = _reader.Read(path);

        Assert.DoesNotContain(data.Customers, c => c.Code == "ZZ99");
        Assert.Single(data.Customers);
    }

    [Fact]
    public void Read_WhitespaceAroundValues_IsTrimmed()
    {
        var path = Create(Path_(), " 202611 ", [new Row(" A1 ", "  Acme  ", " 202611")]);

        var data = _reader.Read(path);

        Assert.Equal("202611", data.Period);
        Assert.Equal(new VatCustomer("A1", "Acme"), Assert.Single(data.Customers));
    }

    [Fact]
    public void Read_BlankRowsRowsOfOtherPeriodsAndIncompleteRows_AreHandled()
    {
        var path = Create(Path_(), "202611",
        [
            new Row(null, null, null, null),
            new Row("A1", "Acme", "202611"),
            new Row(null, "No code", "202611"),
            new Row("C3", null, "202611"),
            new Row("A1", "Acme again", "202611"),
            new Row("D4", "Other", "202610"),
        ]);

        var data = _reader.Read(path);

        Assert.Equal(new VatCustomer("A1", "Acme"), Assert.Single(data.Customers));
        Assert.Equal(3, data.IncompleteRows);
    }

    [Fact]
    public void Read_NoRowsForThePeriod_ReturnsEmptyList()
    {
        var path = Create(Path_(), "202611", [new Row("A1", "Acme", "202610")]);

        Assert.Empty(_reader.Read(path).Customers);
    }

    [Fact]
    public void Read_AmountsAreNotPartOfTheResult()
    {
        var path = Create(Path_(), "202611", [new Row("A1", "Acme", "202611", Amount: "987654.32")]);

        var data = _reader.Read(path);

        Assert.DoesNotContain("987654", string.Join('|', data.Customers.Select(c => c.Code + c.Name)));
        Assert.Equal(["Code", "Name"], typeof(VatCustomer).GetProperties().Select(p => p.Name));
    }

    [Fact]
    public void Read_MissingControlSheet_ThrowsWithClearMessage()
    {
        var path = Create(Path_(), "202611", [], includeControl: false);

        var ex = Assert.Throws<VatWorkbookException>(() => _reader.Read(path));

        Assert.Contains("control", ex.Message);
    }

    [Fact]
    public void Read_MissingScheduleSheet_ThrowsWithClearMessage()
    {
        var path = Create(Path_(), "202611", [], includeSchedule: false);

        var ex = Assert.Throws<VatWorkbookException>(() => _reader.Read(path));

        Assert.Contains("schedule", ex.Message);
    }

    [Fact]
    public void Read_EmptyPeriod_ThrowsWithClearMessage()
    {
        var path = Create(Path_(), null, [new Row("A1", "Acme", "202611")]);

        var ex = Assert.Throws<VatWorkbookException>(() => _reader.Read(path));

        Assert.Contains("period", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Read_NotAWorkbook_ThrowsWorkbookException()
    {
        var path = Path_("fake.xlsm");
        File.WriteAllText(path, "this is not a zip file");

        Assert.Throws<VatWorkbookException>(() => _reader.Read(path));
    }

    [Fact]
    public void Read_PlainWorkbookWithoutMacros_IsAlsoAccepted()
    {
        var path = Create(Path_("plain.xlsx"), "202611", [new Row("A1", "Acme", "202611")], macroEnabled: false);

        Assert.Single(_reader.Read(path).Customers);
    }

    [Fact]
    public void Read_DoesNotChangeTheFile()
    {
        var path = Create(Path_(), "202611", [new Row("A1", "Acme", "202611")]);
        var before = File.ReadAllBytes(path);
        var stamp = File.GetLastWriteTimeUtc(path);

        _reader.Read(path);

        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));
    }
}
