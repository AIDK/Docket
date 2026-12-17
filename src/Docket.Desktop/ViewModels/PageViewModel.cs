using CommunityToolkit.Mvvm.ComponentModel;

namespace Docket.Desktop.ViewModels;

/// <summary>Base class of everything shown in the content area.</summary>
public abstract class PageViewModel : ObservableObject
{
    public abstract string Title { get; }

    /// <summary>Called before the page is shown; load data here (async, never block the UI thread).</summary>
    public virtual Task OnNavigatedToAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
