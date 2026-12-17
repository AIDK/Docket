using Docket.Infrastructure.Bootstrap;

namespace Docket.IntegrationTests.Persistence;

public sealed class BootstrapStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "docket-tests", Guid.NewGuid().ToString("N"));
    private string BootstrapFile => Path.Combine(_root, "bootstrap.json");
    private string DefaultData => Path.Combine(_root, "Data");

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void GetDataDirectory_NoFile_ReturnsDefault()
        => Assert.Equal(DefaultData, new BootstrapStore(BootstrapFile, DefaultData).GetDataDirectory());

    [Fact]
    public void SetThenGet_RoundTripsPath()
    {
        var store = new BootstrapStore(BootstrapFile, DefaultData);
        var custom = Path.Combine(_root, "elsewhere");

        store.SetDataDirectory(custom);

        Assert.Equal(custom, new BootstrapStore(BootstrapFile, DefaultData).GetDataDirectory());
        Assert.False(File.Exists(BootstrapFile + ".tmp"));
    }

    [Fact]
    public void GetDataDirectory_CorruptFile_FallsBackToDefault()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(BootstrapFile, "{ not json");

        Assert.Equal(DefaultData, new BootstrapStore(BootstrapFile, DefaultData).GetDataDirectory());
    }

    [Fact]
    public void GetDataDirectory_RelativePathInFile_FallsBackToDefault()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(BootstrapFile, "{\"DataDirectory\":\"relative\\\\path\"}");

        Assert.Equal(DefaultData, new BootstrapStore(BootstrapFile, DefaultData).GetDataDirectory());
    }

    [Fact]
    public void SetDataDirectory_RelativePath_Throws()
        => Assert.Throws<ArgumentException>(() => new BootstrapStore(BootstrapFile, DefaultData).SetDataDirectory("relative"));
}
