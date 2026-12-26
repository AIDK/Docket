using System.Xml.Linq;
using Docket.Infrastructure.Startup;

namespace Docket.IntegrationTests.Startup;

public sealed class StartupTaskXmlTests
{
    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    private static XElement Parse(string xml) => XDocument.Parse(xml).Root!;

    [Fact]
    public void ReadCommand_TaskBuiltByBuild_ReturnsTheProgramPath()
        => Assert.Equal(@"C:\Apps\Docket\Docket.exe", StartupTaskXml.ReadCommand(StartupTaskXml.Build(@"PC\Dana", @"C:\Apps\Docket\Docket.exe", true)));

    [Theory]
    [InlineData("")]
    [InlineData("ERROR: The system cannot find the file specified.")]
    [InlineData("<Task xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Broken")]
    [InlineData("<Task xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"><Actions/></Task>")]
    public void ReadCommand_NoReadableCommand_ReturnsNull(string xml)
        => Assert.Null(StartupTaskXml.ReadCommand(xml));

    [Fact]
    public void Build_StartsDocketAtLogonForThisUserOnly()
    {
        var task = Parse(StartupTaskXml.Build(@"PC\Dana", @"C:\Apps\Docket\Docket.exe", startMinimised: false));

        var logon = task.Element(Ns + "Triggers")!.Element(Ns + "LogonTrigger")!;
        Assert.Equal(@"PC\Dana", logon.Element(Ns + "UserId")!.Value);
        Assert.Equal($"PT{StartupTaskXml.LogonDelaySeconds}S", logon.Element(Ns + "Delay")!.Value);
        Assert.Equal(@"C:\Apps\Docket\Docket.exe", task.Descendants(Ns + "Command").Single().Value);
    }

    [Fact]
    public void Build_NeverRequestsElevation()
    {
        var principal = Parse(StartupTaskXml.Build(@"PC\Dana", @"C:\Apps\Docket.exe", false)).Descendants(Ns + "Principal").Single();

        Assert.Equal("LeastPrivilege", principal.Element(Ns + "RunLevel")!.Value);
        Assert.Equal("InteractiveToken", principal.Element(Ns + "LogonType")!.Value);
    }

    [Fact]
    public void Build_Minimised_PassesTheArgument()
    {
        var withArgument = Parse(StartupTaskXml.Build(@"PC\Dana", @"C:\Apps\Docket.exe", startMinimised: true));
        var without = Parse(StartupTaskXml.Build(@"PC\Dana", @"C:\Apps\Docket.exe", startMinimised: false));

        Assert.Equal("--minimised", withArgument.Descendants(Ns + "Arguments").Single().Value);
        Assert.Empty(without.Descendants(Ns + "Arguments"));
    }

    [Fact]
    public void Build_SettingsAllowALongRunningProgramOnBattery()
    {
        var settings = Parse(StartupTaskXml.Build(@"PC\Dana", @"C:\Apps\Docket.exe", false)).Element(Ns + "Settings")!;

        Assert.Equal("PT0S", settings.Element(Ns + "ExecutionTimeLimit")!.Value);
        Assert.Equal("false", settings.Element(Ns + "DisallowStartIfOnBatteries")!.Value);
        Assert.Equal("false", settings.Element(Ns + "StopIfGoingOnBatteries")!.Value);
        Assert.Equal("IgnoreNew", settings.Element(Ns + "MultipleInstancesPolicy")!.Value);
    }

    [Fact]
    public void Build_PathsWithSpecialCharacters_AreEscaped()
    {
        var xml = StartupTaskXml.Build(@"PC\Dana & Co", @"C:\Apps\A&B <x>\Docket.exe", false);

        var task = Parse(xml); // would throw if the XML were malformed
        Assert.Equal(@"C:\Apps\A&B <x>\Docket.exe", task.Descendants(Ns + "Command").Single().Value);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-16\"?>", xml);
    }
}
