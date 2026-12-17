using Docket.Core.Import;

namespace Docket.UnitTests.Import;

public class DuplicateKeysTests
{
    [Theory]
    [InlineData("<Abc.123@Mail.Example>", "abc.123@mail.example")]
    [InlineData("  abc@host ", "abc@host")]
    [InlineData("<>", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void NormalizeMessageId_Variants_AreComparable(string? input, string? expected)
        => Assert.Equal(expected, DuplicateKeys.NormalizeMessageId(input));

    [Theory]
    [InlineData("Re: Invoice 42", "invoice 42")]
    [InlineData("RE: Fwd:  Invoice   42 ", "invoice 42")]
    [InlineData("AW: WG: Invoice 42", "invoice 42")]
    [InlineData("Re[2]: Invoice 42", "invoice 42")]
    [InlineData("Invoice 42", "invoice 42")]
    [InlineData("Research report", "research report")]
    [InlineData(null, "")]
    public void NormalizeSubject_ReplyPrefixesAndSpacing_AreIgnored(string? input, string expected)
        => Assert.Equal(expected, DuplicateKeys.NormalizeSubject(input));

    [Fact]
    public void NormalizeEmail_MixedCase_IsLowerCased()
        => Assert.Equal("a@b.test", DuplicateKeys.NormalizeEmail(" A@B.Test "));

    [Fact]
    public void TruncateToSecond_DropsFraction_KeepsUtcKind()
    {
        var value = new DateTime(2026, 12, 1, 8, 30, 15, DateTimeKind.Utc).AddTicks(1234567);

        var result = DuplicateKeys.TruncateToSecond(value);

        Assert.Equal(new DateTime(2026, 12, 1, 8, 30, 15, DateTimeKind.Utc), result);
        Assert.Equal(DateTimeKind.Utc, result.Kind);
    }
}
