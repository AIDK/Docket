namespace Docket.Infrastructure.Startup;

/// <summary>What a program printed and the code it exited with.</summary>
public sealed record ProcessResult(int ExitCode, string Output, string Error);
