namespace Docket.Core.Storage;

/// <summary>Well-known locations under the data directory. Pure path arithmetic; touches no disk.</summary>
public sealed class DataPaths
{
    public DataPaths(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
            throw new ArgumentException("Data directory is required.", nameof(dataDirectory));
        if (!Path.IsPathFullyQualified(dataDirectory))
            throw new ArgumentException("Data directory must be an absolute path.", nameof(dataDirectory));

        Root = Path.GetFullPath(dataDirectory);
    }

    public string Root { get; }
    public string DatabaseDirectory => Path.Combine(Root, "Database");
    public string DatabaseFile => Path.Combine(DatabaseDirectory, "reminders.db");
    public string EmailsDirectory => Path.Combine(Root, "Emails");
    /// <summary>Emails being imported. Same volume as <see cref="EmailsDirectory"/> so the final move is a rename.</summary>
    public string StagingDirectory => Path.Combine(Root, "Staging");
    /// <summary>Where stored email folders that no reminder owns are moved to at startup (never deleted automatically). Created on demand.</summary>
    public string OrphanedDirectory => Path.Combine(Root, "Orphaned");
    public string BackupsDirectory => Path.Combine(Root, "Backups");
    public string LogsDirectory => Path.Combine(Root, "Logs");
    /// <summary>Docket's own copy of the VAT workbook. Only this copy is ever read; the original is never opened for writing.</summary>
    public string VatDirectory => Path.Combine(Root, "Vat");

    public IReadOnlyList<string> AllDirectories =>
        [Root, DatabaseDirectory, EmailsDirectory, StagingDirectory, BackupsDirectory, LogsDirectory, VatDirectory];
}
