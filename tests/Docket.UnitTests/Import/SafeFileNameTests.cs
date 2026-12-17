using Docket.Core.Import;

namespace Docket.UnitTests.Import;

public class SafeFileNameTests
{
    [Theory]
    [InlineData("invoice.pdf", "invoice.pdf")]
    [InlineData("..\\..\\Windows\\evil.exe", "evil.exe")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("a<b>c:d\"e|f?g*h.txt", "a_b_c_d_e_f_g_h.txt")]
    [InlineData("name with trailing dots...", "name with trailing dots")]
    [InlineData("tab\tand\u0001control.txt", "tab_and_control.txt")]
    [InlineData("report\u202Efdp.exe", "report_fdp.exe")]
    public void Sanitize_HostileOrInvalidNames_ReturnsSafeSegment(string input, string expected)
        => Assert.Equal(expected, SafeFileName.Sanitize(input, "fallback"));

    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("COM1.pdf", "_COM1.pdf")]
    [InlineData("lpt9", "_lpt9")]
    public void Sanitize_ReservedDeviceName_IsPrefixed(string input, string expected)
        => Assert.Equal(expected, SafeFileName.Sanitize(input, "fallback"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("...")]
    [InlineData("\\")]
    public void Sanitize_EmptyOrMeaningless_ReturnsFallback(string? input)
        => Assert.Equal("fallback.bin", SafeFileName.Sanitize(input, "fallback.bin"));

    [Fact]
    public void Sanitize_VeryLongName_IsTruncatedKeepingExtension()
    {
        var result = SafeFileName.Sanitize(new string('a', 400) + ".pdf", "fallback", maxLength: 100);

        Assert.Equal(100, result.Length);
        Assert.EndsWith(".pdf", result);
    }

    [Fact]
    public void MakeUnique_RepeatedNames_AddsCounterCaseInsensitively()
    {
        var used = new HashSet<string>();

        Assert.Equal("a.pdf", SafeFileName.MakeUnique("a.pdf", used));
        Assert.Equal("A (2).PDF", SafeFileName.MakeUnique("A.PDF", used));
        Assert.Equal("a (3).pdf", SafeFileName.MakeUnique("a.pdf", used));
    }

    [Fact]
    public void CombineUnder_TraversalSegment_Throws()
    {
        var root = Path.Combine(Path.GetTempPath(), "docket-root");

        Assert.Throws<InvalidOperationException>(() => SafeFileName.CombineUnder(root, "..", "outside.txt"));
        Assert.StartsWith(root, SafeFileName.CombineUnder(root, "sub", "file.txt"));
    }
}
