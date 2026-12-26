namespace Docket.Desktop.Presentation;

/// <summary>Lets the person choose files to attach. A seam so view models never touch a window.</summary>
public interface IFilePicker
{
    /// <summary>The chosen file paths, or an empty list when the person cancelled.</summary>
    IReadOnlyList<string> PickFiles(string title);

    /// <summary>One file, limited to a type (a Windows filter such as "Excel workbooks (*.xlsm;*.xlsx)|*.xlsm;*.xlsx"), or null when the person cancelled.</summary>
    string? PickFile(string title, string filter);
}
