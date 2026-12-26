using System.Text;
using Docket.Core.Startup;
using Docket.Infrastructure.Startup;
using Docket.IntegrationTests.Support;

namespace Docket.IntegrationTests.Startup;

public sealed class TaskSchedulerStartupRegistrationTests
{
    private readonly CapturingLoggerProvider _logs = new();
    private readonly FakeRunner _runner = new();

    private TaskSchedulerStartupRegistration Create(string exe = @"C:\Apps\Docket\Docket.exe")
        => new(exe, @"PC\Dana", _runner, new CapturingLogger<TaskSchedulerStartupRegistration>(_logs));

    [Fact]
    public async Task EnableAsync_CreatesTheTaskFromAnXmlFile_AndDeletesTheFileAfterwards()
    {
        await Create().EnableAsync(startMinimised: true);

        var call = Assert.Single(_runner.Calls);
        Assert.Equal("schtasks.exe", call.File);
        Assert.Equal(["/Create", "/TN", "Docket"], call.Args.Take(3));
        Assert.Equal("/F", call.Args[^1]);
        Assert.Contains("--minimised", _runner.XmlSeen);
        Assert.False(File.Exists(call.Args[4]));
    }

    [Fact]
    public async Task EnableAsync_SchtasksFails_ThrowsWithTheReasonAndLogsIt()
    {
        _runner.Next = new ProcessResult(1, "", "ERROR: Access is denied.\r\nmore");

        var ex = await Assert.ThrowsAsync<StartupException>(() => Create().EnableAsync(false));

        Assert.Contains("Access is denied", ex.Message);
        Assert.Contains(_logs.Lines, l => l.Contains("Access is denied"));
    }

    [Fact]
    public async Task EnableAsync_RunThroughTheDotnetHost_IsRefused()
    {
        await Assert.ThrowsAsync<StartupException>(() => Create(Path.Combine("dotnet-sdk", "dotnet.exe")).EnableAsync(false));
        Assert.Empty(_runner.Calls);
    }

    [Fact]
    public async Task EnableAsync_CannotStartSchtasks_ThrowsStartupException()
    {
        _runner.Throw = new InvalidOperationException("schtasks.exe could not be started.");

        await Assert.ThrowsAsync<StartupException>(() => Create().EnableAsync(false));
    }

    [Fact]
    public async Task DisableAsync_TaskExists_DeletesIt()
    {
        await Create().DisableAsync();

        Assert.Equal(["/Delete", "/TN", "Docket", "/F"], Assert.Single(_runner.Calls).Args);
    }

    [Fact]
    public async Task DisableAsync_NoTask_IsNotAnError()
    {
        _runner.ExitCodes.Enqueue(1); // delete: not found
        _runner.ExitCodes.Enqueue(1); // query: not found

        await Create().DisableAsync();

        Assert.Equal(2, _runner.Calls.Count);
    }

    [Fact]
    public async Task DisableAsync_DeleteFailsButTaskIsStillThere_Throws()
    {
        _runner.ExitCodes.Enqueue(1); // delete: refused
        _runner.ExitCodes.Enqueue(0); // query: it exists

        await Assert.ThrowsAsync<StartupException>(() => Create().DisableAsync());
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task IsEnabledAsync_FollowsTheQueryExitCode(int exitCode, bool expected)
    {
        _runner.ExitCodes.Enqueue(exitCode);

        Assert.Equal(expected, await Create().IsEnabledAsync());
    }

    private static string TaskXml(string exe) => StartupTaskXml.Build(@"PC\Dana", exe, startMinimised: true);

    [Fact]
    public async Task EnsureCurrentAsync_TaskPointsAtOldFolder_CreatesItAgainForThisProgram()
    {
        _runner.QueryXml = TaskXml(@"C:\Old\Docket\Docket.exe");

        var outcome = await Create().EnsureCurrentAsync(enabledInSettings: true, startMinimised: true);

        Assert.Equal(StartupRepairOutcome.Repaired, outcome);
        Assert.Equal(["/Query", "/Create"], _runner.Calls.Select(c => c.Args[0]));
        Assert.Contains(@"C:\Apps\Docket\Docket.exe", _runner.XmlSeen);
        Assert.Contains("--minimised", _runner.XmlSeen);
        Assert.Contains(_logs.Lines, l => l.Contains(@"C:\Old\Docket\Docket.exe") && l.Contains(@"C:\Apps\Docket\Docket.exe"));
    }

    [Fact]
    public async Task EnsureCurrentAsync_TaskAlreadyPointsAtThisProgram_ChangesNothing()
    {
        _runner.QueryXml = TaskXml(@"c:\apps\docket\docket.exe");

        var outcome = await Create().EnsureCurrentAsync(enabledInSettings: true, startMinimised: false);

        Assert.Equal(StartupRepairOutcome.AlreadyCurrent, outcome);
        Assert.Equal("/Query", Assert.Single(_runner.Calls).Args[0]);
    }

    [Fact]
    public async Task EnsureCurrentAsync_TaskMissingAndSettingOn_CreatesIt()
    {
        _runner.ExitCodes.Enqueue(1); // query: not found

        var outcome = await Create().EnsureCurrentAsync(enabledInSettings: true, startMinimised: false);

        Assert.Equal(StartupRepairOutcome.Repaired, outcome);
        Assert.Equal("/Create", _runner.Calls[^1].Args[0]);
    }

    [Fact]
    public async Task EnsureCurrentAsync_SettingOff_DoesNothingEvenIfTheTaskPointsElsewhere()
    {
        _runner.QueryXml = TaskXml(@"C:\Installed\Docket\Docket.exe");

        var outcome = await Create().EnsureCurrentAsync(enabledInSettings: false, startMinimised: false);

        Assert.Equal(StartupRepairOutcome.NotEnabled, outcome);
        Assert.Empty(_runner.Calls);
    }

    [Fact]
    public async Task EnsureCurrentAsync_RunThroughTheDotnetHost_DoesNothing()
    {
        var outcome = await Create(Path.Combine("dotnet-sdk", "dotnet.exe")).EnsureCurrentAsync(true, false);

        Assert.Equal(StartupRepairOutcome.NotEnabled, outcome);
        Assert.Empty(_runner.Calls);
    }

    [Fact]
    public async Task EnsureCurrentAsync_UnreadableDefinition_IsReplaced()
    {
        _runner.QueryXml = "not xml at all";

        var outcome = await Create().EnsureCurrentAsync(enabledInSettings: true, startMinimised: false);

        Assert.Equal(StartupRepairOutcome.Repaired, outcome);
    }

    [Fact]
    public async Task EnsureCurrentAsync_WindowsRefusesTheNewTask_Throws()
    {
        _runner.QueryXml = TaskXml(@"C:\Old\Docket\Docket.exe");
        _runner.ExitCodes.Enqueue(0); // query ok
        _runner.ExitCodes.Enqueue(1); // create refused

        await Assert.ThrowsAsync<StartupException>(() => Create().EnsureCurrentAsync(true, false));
    }

    private sealed class FakeRunner : IProcessRunner
    {
        public List<(string File, string[] Args)> Calls { get; } = [];
        public Queue<int> ExitCodes { get; } = new();
        public ProcessResult? Next { get; set; }
        public Exception? Throw { get; set; }
        public string XmlSeen { get; private set; } = "";

        /// <summary>What "schtasks /Query /XML" prints when the task exists.</summary>
        public string QueryXml { get; set; } = "";

        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            if (Throw is not null)
                throw Throw;

            Calls.Add((fileName, [.. arguments]));
            if (arguments.Count > 4 && arguments[0] == "/Create")
                XmlSeen = File.ReadAllText(arguments[4], Encoding.Unicode); // the file is deleted once the call returns

            if (arguments.Count > 3 && arguments[0] == "/Query" && arguments[3] == "/XML")
                return Task.FromResult(new ProcessResult(ExitCodes.Count > 0 ? ExitCodes.Dequeue() : 0, QueryXml, ""));

            if (Next is { } next)
                return Task.FromResult(next);

            return Task.FromResult(new ProcessResult(ExitCodes.Count > 0 ? ExitCodes.Dequeue() : 0, "", ""));
        }
    }
}
