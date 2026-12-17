using Docket.Desktop.ViewModels;

namespace Docket.Desktop.Navigation;

public sealed class NavigationService : INavigationService
{
    private readonly Func<PageId, PageViewModel> _createPage;
    private int _requestCounter;

    /// <param name="createPage">Builds the page view model for an id. Supplied by the composition root, so this class has no container access.</param>
    public NavigationService(Func<PageId, PageViewModel> createPage)
    {
        _createPage = createPage;
    }

    public PageId CurrentId { get; private set; }
    public PageViewModel? Current { get; private set; }

    public event EventHandler? Navigated;

    public async Task NavigateToAsync(PageId id, CancellationToken cancellationToken = default)
    {
        var request = ++_requestCounter; // every click supersedes any navigation still loading

        // Choosing the page that is already shown keeps it as it is (unsaved edits, scroll position).
        if (Current is not null && id == CurrentId)
            return;

        var page = _createPage(id);
        await page.OnNavigatedToAsync(cancellationToken);

        // A later click may have started a newer navigation while this page was loading; the newest click wins.
        if (request != _requestCounter)
            return;

        CurrentId = id;
        Current = page;
        Navigated?.Invoke(this, EventArgs.Empty);
    }
}
