namespace Docket.Desktop.Presentation;

/// <summary>Opens the bundled How To guide. A seam so view models never touch the file system or the shell.</summary>
public interface IGuideOpener
{
    /// <summary>Null when the guide was opened; otherwise a plain-language reason it could not be.</summary>
    Task<string?> OpenAsync();
}
