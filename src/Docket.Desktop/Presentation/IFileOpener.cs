namespace Docket.Desktop.Presentation;

/// <summary>Opens a stored file with whatever program Windows uses for it. Only ever called on an explicit click.</summary>
public interface IFileOpener
{
    /// <summary>Opens a file given by its path relative to the data folder. Returns null on success, otherwise a message that is safe to show.</summary>
    Task<string?> OpenAsync(string relativePath, string displayName);
}
