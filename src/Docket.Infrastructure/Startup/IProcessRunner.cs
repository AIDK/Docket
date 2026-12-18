namespace Docket.Infrastructure.Startup;

/// <summary>Runs a program and returns its exit code and output. A seam so the scheduled-task logic can be tested without Windows.</summary>
public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken);
}
