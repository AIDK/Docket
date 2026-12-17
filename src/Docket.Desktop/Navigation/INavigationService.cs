using Docket.Desktop.ViewModels;

namespace Docket.Desktop.Navigation;

public interface INavigationService
{
    PageId CurrentId { get; }
    PageViewModel? Current { get; }

    /// <summary>Raised after the new page's view model exists and has finished loading.</summary>
    event EventHandler? Navigated;

    Task NavigateToAsync(PageId id, CancellationToken cancellationToken = default);
}
