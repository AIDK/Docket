using Docket.Core.Startup;

namespace Docket.UnitTests.Startup;

public sealed class StartupProgramPathTests
{
    [Theory]
    [InlineData(@"C:\Apps\Docket\Docket.exe", @"C:\Apps\Docket\Docket.exe")]
    [InlineData(@"c:\apps\docket\DOCKET.EXE", @"C:\Apps\Docket\Docket.exe")]
    [InlineData("\"C:\\Apps\\Docket\\Docket.exe\"", @"C:\Apps\Docket\Docket.exe")]
    [InlineData("  C:/Apps/Docket/Docket.exe  ", @"C:\Apps\Docket\Docket.exe")]
    public void IsSame_SameFileWrittenDifferently_ReturnsTrue(string registered, string running)
        => Assert.True(StartupProgramPath.IsSame(registered, running));

    [Theory]
    [InlineData(@"C:\Old\Docket\Docket.exe", @"C:\Apps\Docket\Docket.exe")]
    [InlineData(@"C:\Apps\Docket\Docket.exe", @"D:\Apps\Docket\Docket.exe")]
    [InlineData(@"C:\Apps\Docket-v1\Docket.exe", @"C:\Apps\Docket\Docket.exe")]
    public void IsSame_DifferentFolder_ReturnsFalse(string registered, string running)
        => Assert.False(StartupProgramPath.IsSame(registered, running));

    [Theory]
    [InlineData(null, @"C:\Apps\Docket\Docket.exe")]
    [InlineData("", @"C:\Apps\Docket\Docket.exe")]
    [InlineData("   ", @"C:\Apps\Docket\Docket.exe")]
    [InlineData(@"C:\Apps\Docket\Docket.exe", null)]
    [InlineData("", "")]
    public void IsSame_EmptyOrMissing_ReturnsFalse(string? registered, string? running)
        => Assert.False(StartupProgramPath.IsSame(registered, running));
}
