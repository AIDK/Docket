using Docket.Core.Reminders;

namespace Docket.UnitTests.Reminders;

public sealed class UserInitialsTests
{
    [Theory]
    [InlineData("Andries de Wet", "AW")]
    [InlineData("Ann Marie Smith", "AS")]
    [InlineData("andries", "AN")]
    [InlineData("a", "A")]
    [InlineData("jane.doe", "JD")]
    [InlineData("  ", "")]
    [InlineData(null, "")]
    [InlineData("123 456", "")]
    public void From_VariousNames_ReturnsExpected(string? name, string expected)
        => Assert.Equal(expected, UserInitials.From(name));
}
