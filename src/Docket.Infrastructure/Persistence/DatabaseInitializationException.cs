namespace Docket.Infrastructure.Persistence;

/// <summary>Thrown when the database cannot be opened or migrated. The message is safe to show to the user.</summary>
public sealed class DatabaseInitializationException : Exception
{
    public DatabaseInitializationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
