using Docket.Core.Storage;

namespace Docket.UnitTests.Storage;

public class DataPathsTests
{
    private static string AbsoluteRoot => Path.Combine(Path.GetTempPath(), "DocketData");

    [Fact]
    public void Constructor_AbsolutePath_BuildsStandardLayout()
    {
        var paths = new DataPaths(AbsoluteRoot);

        Assert.Equal(Path.Combine(AbsoluteRoot, "Database", "reminders.db"), paths.DatabaseFile);
        Assert.Equal(Path.Combine(AbsoluteRoot, "Emails"), paths.EmailsDirectory);
        Assert.Equal(Path.Combine(AbsoluteRoot, "Staging"), paths.StagingDirectory);
        Assert.Equal(Path.Combine(AbsoluteRoot, "Backups"), paths.BackupsDirectory);
        Assert.Equal(Path.Combine(AbsoluteRoot, "Logs"), paths.LogsDirectory);
        Assert.Equal(Path.Combine(AbsoluteRoot, "Vat"), paths.VatDirectory);
    }

    [Fact]
    public void AllDirectories_ContainsRootAndSixSubfolders()
        => Assert.Equal(7, new DataPaths(AbsoluteRoot).AllDirectories.Count);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("relative/path")]
    public void Constructor_EmptyOrRelative_Throws(string value)
        => Assert.Throws<ArgumentException>(() => new DataPaths(value));

    [Fact]
    public void Constructor_PathWithDotSegments_IsNormalised()
    {
        var paths = new DataPaths(Path.Combine(AbsoluteRoot, "a", "..", "b"));
        Assert.Equal(Path.Combine(AbsoluteRoot, "b"), paths.Root);
    }
}
