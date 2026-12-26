using System.Windows;
using Microsoft.Win32;

namespace Docket.Desktop.Presentation;

/// <summary>The standard Windows "Open" dialog, any file type, several files at once.</summary>
public sealed class WindowsFilePicker : IFilePicker
{
    public IReadOnlyList<string> PickFiles(string title)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = "All files (*.*)|*.*",
            Multiselect = true,
            CheckFileExists = true,
        };
        return dialog.ShowDialog(Application.Current?.MainWindow) == true ? dialog.FileNames : [];
    }

    public string? PickFile(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, Multiselect = false, CheckFileExists = true };
        return dialog.ShowDialog(Application.Current?.MainWindow) == true ? dialog.FileName : null;
    }
}
