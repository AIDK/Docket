using Docket.Core.Import;

namespace Docket.UnitTests.Import;

public sealed class ExecutableFilesTests
{
    [Theory]
    [InlineData("setup.exe", true)]
    [InlineData("SETUP.EXE", true)]
    [InlineData("invoice.pdf.exe", true)]
    [InlineData("run.bat", true)]
    [InlineData("sheet.xlsm", true)]
    [InlineData("pay.url", true)]
    [InlineData("macro.dotm", true)]
    [InlineData("addin.xll", true)]
    [InlineData("invoice.html", true)]
    [InlineData("a.exe.", true)]
    [InlineData("a.exe ", true)]
    [InlineData("invoice.pdf", false)]
    [InlineData("exe", false)]
    [InlineData("notes.txt.pdf", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsRisky_FileName_ReturnsExpected(string? name, bool expected)
        => Assert.Equal(expected, ExecutableFiles.IsRisky(name));
}
