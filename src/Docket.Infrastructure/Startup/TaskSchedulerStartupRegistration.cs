using System.Text;
using Docket.Core.Startup;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Startup;

/// <summary>
/// Starts Docket at sign-in through a per-user Task Scheduler task (ADR-003), driven by the built-in <c>schtasks.exe</c>:
/// no extra package and no administrator rights. Logs the task name and the program path, never anything else.
/// </summary>
public sealed class TaskSchedulerStartupRegistration(
    string executablePath,
    string userName,
    IProcessRunner runner,
    ILogger<TaskSchedulerStartupRegistration> logger) : IStartupRegistration
{
    public const string TaskName = "Docket";

    private const string SchTasks = "schtasks.exe";

    // The start-up check runs in the background while Settings may be saving: one change to the task at a time.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task EnableAsync(bool startMinimised, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnableCoreAsync(startMinimised, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task EnableCoreAsync(bool startMinimised, CancellationToken cancellationToken)
    {
        RequireOwnProgram();

        // schtasks reads the definition from a file; it must be UTF-16 to match the declaration.
        var file = Path.Combine(Path.GetTempPath(), $"docket-startup-{Guid.NewGuid():N}.xml");
        try
        {
            await File.WriteAllTextAsync(file, StartupTaskXml.Build(userName, executablePath, startMinimised), Encoding.Unicode, cancellationToken).ConfigureAwait(false);
            var result = await RunAsync(["/Create", "/TN", TaskName, "/XML", file, "/F"], cancellationToken).ConfigureAwait(false);
            if (result.ExitCode != 0)
                throw Failure("Windows would not create the start-up task", result);
        }
        finally
        {
            TryDelete(file);
        }

        logger.LogInformation("Start-up task '{TaskName}' enabled for {Executable} (minimised: {Minimised}).", TaskName, executablePath, startMinimised);
    }

    public async Task DisableAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await DisableCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task DisableCoreAsync(CancellationToken cancellationToken)
    {
        // Delete first and look only if that failed: schtasks' "not found" wording is translated, so the exit code of a
        // second query is what tells "there was no task" (fine) from "the task is still there" (an error).
        var result = await RunAsync(["/Delete", "/TN", TaskName, "/F"], cancellationToken).ConfigureAwait(false);
        if (result.ExitCode == 0)
        {
            logger.LogInformation("Start-up task '{TaskName}' removed.", TaskName);
            return;
        }

        if (await IsEnabledAsync(cancellationToken).ConfigureAwait(false))
            throw Failure("Windows would not remove the start-up task", result);

        logger.LogInformation("Start-up task '{TaskName}' was not there; nothing to remove.", TaskName);
    }

    public async Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default)
    {
        // Exit code 0 when the task exists. Any other result (not found, or the query itself failing) counts as not enabled.
        var result = await RunAsync(["/Query", "/TN", TaskName], cancellationToken).ConfigureAwait(false);
        return result.ExitCode == 0;
    }

    public async Task<StartupRepairOutcome> EnsureCurrentAsync(bool enabledInSettings, bool startMinimised, CancellationToken cancellationToken = default)
    {
        // Only when the saved setting is on: a copy of Docket run with its own data folder (a test or Debug build) must never
        // take over a task the person turned off, or one that belongs to the installed copy.
        // Also nothing to do when run through "dotnet Docket.dll" (a developer's run): that could never be a valid task.
        if (!enabledInSettings || !IsOwnProgram())
            return StartupRepairOutcome.NotEnabled;

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var query = await RunAsync(["/Query", "/TN", TaskName, "/XML"], cancellationToken).ConfigureAwait(false);
            var exists = query.ExitCode == 0;

            // An unreadable definition (null) counts as different, so it is replaced rather than trusted.
            var registered = exists ? StartupTaskXml.ReadCommand(query.Output) : null;
            if (exists && StartupProgramPath.IsSame(registered, executablePath))
                return StartupRepairOutcome.AlreadyCurrent;

            logger.LogWarning(
                "Start-up task '{TaskName}' {State}; recreating it for {Executable} (before: {Before}).",
                TaskName,
                exists ? "starts a different program" : $"was not found (schtasks exit code {query.ExitCode}: {FirstLine(query.Error) ?? FirstLine(query.Output) ?? "no message"}) although Start with Windows is on",
                executablePath,
                registered ?? "none");
            await EnableCoreAsync(startMinimised, cancellationToken).ConfigureAwait(false);
            return StartupRepairOutcome.Repaired;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool IsOwnProgram()
        => !string.IsNullOrWhiteSpace(executablePath) &&
           !Path.GetFileNameWithoutExtension(executablePath).Equals("dotnet", StringComparison.OrdinalIgnoreCase);

    private void RequireOwnProgram()
    {
        // Run through "dotnet Docket.dll" the program is dotnet.exe, which would start nothing useful at sign-in.
        if (!IsOwnProgram())
        {
            throw new StartupException("Docket can only start with Windows when it is run from its own program file (Docket.exe).");
        }
    }

    private async Task<ProcessResult> RunAsync(string[] arguments, CancellationToken cancellationToken)
    {
        try
        {
            return await runner.RunAsync(SchTasks, arguments, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Running {Program} {Verb} failed.", SchTasks, arguments[0]);
            throw new StartupException("Windows Task Scheduler could not be reached.", ex);
        }
    }

    private StartupException Failure(string summary, ProcessResult result)
    {
        var detail = FirstLine(result.Error) ?? FirstLine(result.Output) ?? $"exit code {result.ExitCode}";
        logger.LogError("{Summary}: exit code {ExitCode}. schtasks said: {Detail}", summary, result.ExitCode, detail);
        return new StartupException($"{summary} ({detail}).");
    }

    private static string? FirstLine(string text)
        => text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();

    private void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete the temporary file {File}.", file);
        }
    }
}
