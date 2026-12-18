using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Docket.Desktop.ViewModels;

namespace Docket.Desktop.Views;

/// <summary>Code-behind only forwards table events (selection, double-click) to the view model: DataGrid cannot bind them.</summary>
public partial class ReminderListView
{
    public ReminderListView() => InitializeComponent();

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is ReminderListViewModel viewModel)
            viewModel.SetSelection(Table.SelectedItems.OfType<ReminderRowViewModel>().ToList());
    }

    private void OnRowDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is DataGridRow { Item: ReminderRowViewModel row } && DataContext is ReminderListViewModel viewModel)
        {
            viewModel.OpenCommand.Execute(row);
            e.Handled = true;
        }
    }

    /// <summary>Selects the row whose "..." button was pressed and opens the row menu, which acts on the selection.</summary>
    private void OnRowMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ReminderRowViewModel row } button)
            return;

        Table.UnselectAll(); // otherwise a multi-selection that already starts at this row would be kept
        Table.SelectedItem = row;
        var menu = (ContextMenu)FindResource("RowMenu");
        menu.IsOpen = false; // the menu is shared by all rows; close it before pointing it at another one
        menu.DataContext = DataContext;
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
        e.Handled = true;
    }
}
