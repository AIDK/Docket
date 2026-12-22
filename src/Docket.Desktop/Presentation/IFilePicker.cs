namespace Docket.Desktop.Presentation;

/// <summary>Lets the person choose files to attach. A seam so view models never touch a window.</summary>
public interface IFilePicker
{
    /// <summary>The chosen file paths, or an empty list when the person cancelled.</summary>
    IReadOnlyList<string> PickFiles(string title);
}
