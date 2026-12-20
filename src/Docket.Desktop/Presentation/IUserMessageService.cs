namespace Docket.Desktop.Presentation;

/// <summary>Tells the person something went wrong. A seam so view models never touch a window.</summary>
public interface IUserMessageService
{
    void ShowProblem(string title, string message);
}
