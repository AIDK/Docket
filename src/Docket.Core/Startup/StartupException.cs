namespace Docket.Core.Startup;

/// <summary>Windows refused to create, change or remove the sign-in task. The message is safe to show.</summary>
public sealed class StartupException : Exception
{
    public StartupException(string message)
        : base(message)
    {
    }

    public StartupException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
