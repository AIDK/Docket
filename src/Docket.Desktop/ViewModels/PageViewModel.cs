using CommunityToolkit.Mvvm.ComponentModel;

namespace Docket.Desktop.ViewModels;

/// <summary>Base class of everything shown in the content area.</summary>
public abstract class PageViewModel : ObservableObject
{
    public abstract string Title { get; }

    /// <summary>Called before the page is shown; load data here (async, never block the UI thread).</summary>
    public virtual Task OnNavigatedToAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>True when leaving the page could lose something the person typed (an open reminder, the settings form).</summary>
    public virtual bool HasUnsavedWork => false;

    /// <summary>Called on the UI thread while the page is shown and reminders changed somewhere else (an import, a toast button). Pages that summarise reminders reload here.</summary>
    public virtual Task OnRemindersChangedAsync() => Task.CompletedTask;
}
