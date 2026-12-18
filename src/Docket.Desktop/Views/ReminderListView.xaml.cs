using System.Windows.Controls;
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
}
