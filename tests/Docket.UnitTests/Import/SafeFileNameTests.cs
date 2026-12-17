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
    [InlineData("COM\u00B9.txt", "_COM\u00B9.txt")]
    public void Sanitize_ReservedDeviceName_IsPrefixed(string input, string expected)
        => Assert.Equal(expected, SafeFileName.Sanitize(input, "fallback"));

    [Theory]
    [InlineData("nul.tar.gz", "_nul.tar.gz")]
    [InlineData("CON .txt", "_CON.txt")]
    [InlineData("aux.", "_aux")]
    [InlineData("console.txt", "console.txt")]
    public void Sanitize_DeviceNameBeforeFirstDot_IsPrefixed(string input, string expected)
        => Assert.Equal(expected, SafeFileName.Sanitize(input, "fallback"));

    [Fact]
    public void Sanitize_ConsecutiveUnderscores_ArePreserved()
        => Assert.Equal("a__b.txt", SafeFileName.Sanitize("a__b.txt", "fallback"));

    [Fact]
    public void MakeUnique_NearMaximumLength_StaysWithinLimit()
    {
        var used = new HashSet<string>();
        var name = new string('a', 116) + ".pdf"; // 120 characters
        SafeFileName.MakeUnique(name, used);

        var second = SafeFileName.MakeUnique(name, used);

        Assert.True(second.Length <= 120);
        Assert.EndsWith(" (2).pdf", second);
    }

    [Fact]
    public void MakeUnique_TruncationInsideSurrogatePair_DoesNotLeaveLoneSurrogate()
    {
        var used = new HashSet<string>();
        var name = new string('a', 111) + "\U0001F600" + ".pdf"; // emoji straddles the cut for " (2).pdf"
        SafeFileName.MakeUnique(name, used);

        var second = SafeFileName.MakeUnique(name, used);

        // A lone surrogate cannot be encoded: this throws if the cut split the emoji.
        _ = new System.Text.UTF8Encoding(false, true).GetBytes(second);
        Assert.True(second.Length <= 120);
    }

    [Fact]
    public void ForDisplay_ZeroWidthNonJoiner_IsKept()
        => Assert.Equal("mi\u200Ckhahad", SafeFileName.ForDisplay("mi\u200Ckhahad"));

    [Fact]
    public void ForDisplay_RightToLeftOverrideAndControls_AreReplaced()
        => Assert.Equal("invoice\u00B7fdp.exe\u00B7", SafeFileName.ForDisplay("invoice\u202Efdp.exe\u0007"));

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
