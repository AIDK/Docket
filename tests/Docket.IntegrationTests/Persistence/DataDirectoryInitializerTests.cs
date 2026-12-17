using Docket.Core.Storage;
using Docket.Infrastructure.Storage;

namespace Docket.IntegrationTests.Persistence;

public sealed class DataDirectoryInitializerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "docket-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void EnsureCreated_MissingFolders_CreatesAll()
    {
        var paths = new DataPaths(Path.Combine(_root, "data"));

        DataDirectoryInitializer.EnsureCreated(paths);

        Assert.All(paths.AllDirectories, d => Assert.True(Directory.Exists(d)));
    }

    [Fact]
    public void EnsureCreated_ExistingFiles_AreLeftUntouched()
    {
        var paths = new DataPaths(Path.Combine(_root, "data"));
        DataDirectoryInitializer.EnsureCreated(paths);
        var marker = Path.Combine(paths.EmailsDirectory, "keep.txt");
        File.WriteAllText(marker, "keep");

        DataDirectoryInitializer.EnsureCreated(paths);

        Assert.Equal("keep", File.ReadAllText(marker));
    }
}
