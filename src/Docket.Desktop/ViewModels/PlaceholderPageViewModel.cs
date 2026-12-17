namespace Docket.Desktop.ViewModels;

public sealed class PlaceholderPageViewModel : PageViewModel
{
    public PlaceholderPageViewModel(string title, string text)
    {
        Title = title;
        Text = text;
    }

    public override string Title { get; }
    public string Text { get; }
}
