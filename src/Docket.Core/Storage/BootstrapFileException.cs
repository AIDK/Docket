namespace Docket.Core.Storage;

/// <summary>The bootstrap file exists but cannot be used. Starting on the default folder instead would hide the person's real data behind an empty database.</summary>
public sealed class BootstrapFileException : Exception
{
    public BootstrapFileException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
