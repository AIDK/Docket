using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Docket.OutlookPoc.Models;
using Docket.OutlookPoc.Ole;
using Docket.OutlookPoc.Report;
using DragEventArgs = System.Windows.DragEventArgs;

namespace Docket.OutlookPoc;

public partial class MainWindow : Window
{
    private static readonly SolidColorBrush Idle = new(Color.FromRgb(0xB8, 0xAF, 0x9A));
    private static readonly SolidColorBrush Hot = new(Color.FromRgb(0xC4, 0x67, 0x3A));

    private readonly EnvironmentInfo _environment = EnvironmentInfo.Capture();
    private readonly List<DropResult> _drops = [];
    private readonly string _runFolder;
    private string FindingsPath => Path.Combine(_runFolder, "findings.md");

    public MainWindow()
    {
        InitializeComponent();

        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "DocketPoc");
        _runFolder = Path.Combine(root, $"run-{DateTime.Now:yyyyMMdd-HHmmss}");
        Directory.CreateDirectory(_runFolder);

        if (_environment.IsElevated)
        {
            WarningBanner.Visibility = Visibility.Visible;
            WarningText.Text = "This program is running as administrator. Windows blocks drag and drop from a normal (non-elevated) Outlook into it. Close it and start it again normally.";
        }
        else if (_environment.OutlookProcesses.Contains("New Outlook (olk.exe)") && !_environment.OutlookProcesses.Any(p => p.StartsWith("Classic", StringComparison.Ordinal)))
        {
            WarningBanner.Visibility = Visibility.Visible;
            WarningText.Text = "Only New Outlook seems to be running. Docket needs Classic Outlook (OUTLOOK.EXE). Dragging from New Outlook is still worth one test: it should show no file descriptors.";
        }

        StatusText.Text = $"Output folder: {_runFolder}";
        WriteFindings();
    }

    private void DropZone_DragEnter(object sender, DragEventArgs e) => HandleDrag(e, hot: true);

    private void DropZone_DragOver(object sender, DragEventArgs e) => HandleDrag(e, hot: true);

    private void DropZone_DragLeave(object sender, DragEventArgs e) => DropZone.BorderBrush = Idle;

    private void HandleDrag(DragEventArgs e, bool hot)
    {
        // Accept everything on purpose: the point of the PoC is to inspect whatever the source offers.
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
        DropZone.BorderBrush = hot ? Hot : Idle;
    }

    private void DropZone_Drop(object sender, DragEventArgs e)
    {
        DropZone.BorderBrush = Idle;
        e.Handled = true;
        e.Effects = DragDropEffects.Copy;

        DropResult result;
        try
        {
            result = DropProcessor.Process(e.Data, _runFolder, _drops.Count + 1, ScenarioBox.Text.Trim());
        }
        catch (Exception ex)
        {
            AppendLog($"Drop failed before any result was produced: {ex.GetType().Name} (HRESULT 0x{ex.HResult:X8}): {ex.Message}\n");
            StatusText.Text = "The drop failed. See the log.";
            return;
        }

        _drops.Add(result);
        AppendLog(FindingsWriter.BuildDrop(result, includeMetadata: true));
        WriteFindings();

        var saved = result.Items.Count(i => i.Saved);
        var parsed = result.Items.Count(i => i.Parsed);
        StatusText.Text = $"Drop {result.Number}: {result.Descriptors.Count} descriptor(s), {saved} saved, {parsed} parsed. findings.md updated in {_runFolder}";
    }

    private void WriteFindings()
    {
        try
        {
            File.WriteAllText(FindingsPath, FindingsWriter.BuildFull(_environment, _drops, IncludeMetadataBox.IsChecked == true));
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Could not write findings.md: {ex.GetType().Name}: {ex.Message}";
        }
    }

    private void AppendLog(string text)
    {
        LogBox.AppendText(text + Environment.NewLine);
        LogBox.ScrollToEnd();
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        WriteFindings();
        Process.Start(new ProcessStartInfo { FileName = _runFolder, UseShellExecute = true });
    }

    private void IncludeMetadataBox_Changed(object sender, RoutedEventArgs e) => WriteFindings();

    private void ClearButton_Click(object sender, RoutedEventArgs e) => LogBox.Clear();
}
