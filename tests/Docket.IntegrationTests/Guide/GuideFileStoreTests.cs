using System.Text;
using Docket.Infrastructure.Guide;
using Microsoft.Extensions.Logging.Abstractions;

namespace Docket.IntegrationTests.Guide;

public sealed class GuideFileStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "docket-guide-" + Guid.NewGuid().ToString("N"), "Guide");

    private GuideFileStore Store() => new(_folder, NullLogger<GuideFileStore>.Instance);
    private static Func<Stream> Content(string text) => () => new MemoryStream(Encoding.UTF8.GetBytes(text));

    public void Dispose()
    {
        var parent = Path.GetDirectoryName(_folder)!;
        if (Directory.Exists(parent))
            Directory.Delete(parent, recursive: true);
    }

    [Fact]
    public async Task EnsureAsync_NoFileYet_WritesGuideNamedAfterVersion()
    {
        var path = await Store().EnsureAsync("1.2.0", Content("<html>one</html>"));

        Assert.Equal(Path.Combine(_folder, "how-to-1.2.0.html"), path);
        Assert.Equal("<html>one</html>", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task EnsureAsync_SameContentTwice_DoesNotRewriteTheFile()
    {
        var store = Store();
        var path = await store.EnsureAsync("1.2.0", Content("same"));
        var first = File.GetLastWriteTimeUtc(path);
        File.SetLastWriteTimeUtc(path, first.AddHours(-1));
        var marked = File.GetLastWriteTimeUtc(path);

        await store.EnsureAsync("1.2.0", Content("same"));

        Assert.Equal(marked, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public async Task EnsureAsync_FileWasChangedOnDisk_RestoresTheBundledContent()
    {
        var store = Store();
        var path = await store.EnsureAsync("1.2.0", Content("original"));
        await File.WriteAllTextAsync(path, "tampered");

        await store.EnsureAsync("1.2.0", Content("original"));

        Assert.Equal("original", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task EnsureAsync_NewVersion_WritesNewFileAndRemovesOlderCopies()
    {
        var store = Store();
        var old = await store.EnsureAsync("1.1.0", Content("old"));

        var current = await store.EnsureAsync("1.2.0", Content("new"));

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(current));
    }

    [Fact]
    public async Task EnsureAsync_OtherFilesInFolder_AreLeftAlone()
    {
        Directory.CreateDirectory(_folder);
        var other = Path.Combine(_folder, "notes.txt");
        await File.WriteAllTextAsync(other, "keep");

        await Store().EnsureAsync("1.2.0", Content("x"));

        Assert.True(File.Exists(other));
    }

    [Theory]
    [InlineData("..\\..\\evil")]
    [InlineData("1.0/../../x")]
    [InlineData("a:b*c?")]
    public async Task EnsureAsync_VersionWithPathCharacters_StaysInsideTheFolder(string version)
    {
        var path = await Store().EnsureAsync(version, Content("x"));

        Assert.Equal(_folder, Path.GetDirectoryName(path));
        Assert.StartsWith("how-to-", Path.GetFileName(path));
    }

    [Fact]
    public async Task EnsureAsync_EmptyContent_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store().EnsureAsync("1.0", Content("")));
    }

    [Fact]
    public async Task EnsureAsync_BlankVersion_UsesCurrent()
    {
        var path = await Store().EnsureAsync("  ", Content("x"));

        Assert.Equal("how-to-current.html", Path.GetFileName(path));
    }

    [Fact]
    public async Task EnsureAsync_TwoCallsAtOnce_BothSucceedAndLeaveNoTemporaryFiles()
    {
        var store = Store();

        var paths = await Task.WhenAll(store.EnsureAsync("1.2.0", Content("same")), store.EnsureAsync("1.2.0", Content("same")));

        Assert.Equal(paths[0], paths[1]);
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
    }

    [Fact]
    public async Task EnsureAsync_LeftoverTemporaryFile_IsRemoved()
    {
        Directory.CreateDirectory(_folder);
        var leftover = Path.Combine(_folder, "how-to-1.0.html.abc.tmp");
        await File.WriteAllTextAsync(leftover, "x");

        await Store().EnsureAsync("1.2.0", Content("x"));

        Assert.False(File.Exists(leftover));
    }

    [Fact]
    public void Constructor_RelativeFolder_Throws()
    {
        Assert.Throws<ArgumentException>(() => new GuideFileStore("Guide", NullLogger<GuideFileStore>.Instance));
    }
}
