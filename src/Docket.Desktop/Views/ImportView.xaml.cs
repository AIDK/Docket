using System.Windows;
using Docket.Desktop.ViewModels;

namespace Docket.Desktop.Views;

/// <summary>Code-behind only forwards the OLE drop to the view model (view-only concern).</summary>
public partial class ImportView
{
    public ImportView() => InitializeComponent();

    private void OnDragOver(object sender, DragEventArgs e)
    {
        var accept = DataContext is ImportViewModel { CanAcceptDrop: true };
        e.Effects = accept ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        SetDropHighlight(accept);
    }

    private void OnDragLeave(object sender, DragEventArgs e) => SetDropHighlight(false);

    // Thicker as well as teal while a valid item is over the zone, so the cue is not colour alone.
    private void SetDropHighlight(bool active)
    {
        DropOutline.Stroke = (System.Windows.Media.Brush)FindResource(active ? "TealBrush" : "MintStrokeBrush");
        DropOutline.StrokeThickness = active ? 4 : 2;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        SetDropHighlight(false);
        e.Handled = true;

        // WPF's DataObject implements the COM IDataObject directly (confirmed on Classic Outlook in M1).
        if (e.Data is System.Runtime.InteropServices.ComTypes.IDataObject com && DataContext is ImportViewModel viewModel)
            await viewModel.HandleDropAsync(new Docket.Core.Import.DroppedData(com));
    }
}
