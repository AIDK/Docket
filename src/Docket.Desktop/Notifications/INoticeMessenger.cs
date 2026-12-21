namespace Docket.Desktop.Notifications;

/// <summary>Shows a short plain notice, for example the test notice in Settings. Throws when Windows will not show it.</summary>
public interface INoticeMessenger
{
    void ShowMessage(string title, string text);
}
