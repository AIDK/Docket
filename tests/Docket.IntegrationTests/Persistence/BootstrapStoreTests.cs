using Docket.Core.Storage;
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
    public void CreateDefault_WithRootOverride_UsesOverrideFolder()
        => Assert.Equal(DefaultData, BootstrapStore.CreateDefault(_root).GetDataDirectory());

    [Fact]
    public void CreateDefault_WithRelativeOverride_Throws()
        => Assert.Throws<ArgumentException>(() => BootstrapStore.CreateDefault("relative\\folder"));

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
    public void GetDataDirectory_CorruptFile_Throws()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(BootstrapFile, "{ not json");

        Assert.Throws<BootstrapFileException>(() => new BootstrapStore(BootstrapFile, DefaultData).GetDataDirectory());
    }

    [Fact]
    public void GetDataDirectory_FileLockedByAnotherProcess_Throws()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(BootstrapFile, "{}");
        using var locked = new FileStream(BootstrapFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Throws<BootstrapFileException>(() => new BootstrapStore(BootstrapFile, DefaultData).GetDataDirectory());
    }

    [Fact]
    public void GetDataDirectory_FileWithoutPath_ReturnsDefault()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(BootstrapFile, "{}");

        Assert.Equal(DefaultData, new BootstrapStore(BootstrapFile, DefaultData).GetDataDirectory());
    }

    [Fact]
    public void GetDataDirectory_RelativePathInFile_Throws()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(BootstrapFile, "{\"DataDirectory\":\"relative\\\\path\"}");

        Assert.Throws<BootstrapFileException>(() => new BootstrapStore(BootstrapFile, DefaultData).GetDataDirectory());
    }

    [Fact]
    public void SetDataDirectory_RelativePath_Throws()
        => Assert.Throws<ArgumentException>(() => new BootstrapStore(BootstrapFile, DefaultData).SetDataDirectory("relative"));
}
