using System.Windows;

namespace Docket.Desktop.Presentation;

public sealed class MessageBoxConfirmationService : IConfirmationService
{
    // MessageBox only offers fixed button captions, so the confirm label is part of the question and the buttons are Yes/No.
    public bool Confirm(string title, string message, string confirmLabel)
    {
        var text = $"{message}\n\nChoose Yes to {confirmLabel.ToLowerInvariant()}.";
        var owner = Application.Current?.MainWindow;
        var result = owner is null
            ? MessageBox.Show(text, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
            : MessageBox.Show(owner, text, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        return result == MessageBoxResult.Yes;
    }
}
