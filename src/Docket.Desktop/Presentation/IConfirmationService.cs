namespace Docket.Desktop.Presentation;

/// <summary>Asks the person to confirm something that cannot be undone. A seam so view models never touch a window.</summary>
public interface IConfirmationService
{
    /// <summary>True if the person chose the confirm button.</summary>
    bool Confirm(string title, string message, string confirmLabel);
}
