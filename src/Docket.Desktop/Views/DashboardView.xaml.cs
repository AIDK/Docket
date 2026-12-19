using System.Windows;
using Docket.Desktop.ViewModels;
using Microsoft.Win32;

namespace Docket.Desktop.Views;

/// <summary>Code-behind: highlighting the drop zone and showing the file dialog are view-only concerns. The drop itself is handled window-wide (see MainWindow).</summary>
public partial class DashboardView
{
    public DashboardView() => InitializeComponent();

    // The events keep bubbling to the window, which accepts the drop; here they only change the outline.
    private void OnDragOver(object sender, DragEventArgs e)
        => SetDropHighlight(DataContext is DashboardViewModel { CanAcceptDrop: true });

    private void OnDragLeave(object sender, DragEventArgs e) => SetDropHighlight(false);

    private void OnDropped(object sender, DragEventArgs e) => SetDropHighlight(false);

    // Thicker as well as teal while a valid item is over the zone, so the cue is not colour alone.
    private void SetDropHighlight(bool active)
    {
        DropOutline.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, active ? "TealBrush" : "MintStrokeBrush"); // a reference, so it follows a change of accent colour
        DropOutline.StrokeThickness = active ? 4 : 2;
    }

    private void OnRowDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is System.Windows.Controls.DataGridRow { Item: ReminderRowViewModel row } && DataContext is DashboardViewModel viewModel)
        {
            viewModel.OpenRowCommand.Execute(row);
            e.Handled = true;
        }
    }

    private async void OnImportClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not DashboardViewModel viewModel)
            return;

        var dialog = new OpenFileDialog
        {
            Title = "Choose saved Outlook emails",
            Filter = "Outlook email (*.msg)|*.msg",
            Multiselect = true,
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            await viewModel.ImportFilesAsync(dialog.FileNames);
    }
}
