using System.Windows;

namespace Docket.Desktop.Presentation;

public sealed class MessageBoxUserMessageService : IUserMessageService
{
    public void ShowProblem(string title, string message)
    {
        var owner = Application.Current?.MainWindow;
        if (owner is null)
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        else
            MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
