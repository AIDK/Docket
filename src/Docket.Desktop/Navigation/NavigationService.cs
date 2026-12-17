using Docket.Desktop.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Docket.Desktop.Navigation;

public sealed class NavigationService : INavigationService
{
    private readonly IServiceProvider _services;

    public NavigationService(IServiceProvider services)
    {
        _services = services;
    }

    public PageId CurrentId { get; private set; }
    public PageViewModel? Current { get; private set; }

    public event EventHandler? Navigated;

    public async Task NavigateToAsync(PageId id, CancellationToken cancellationToken = default)
    {
        PageViewModel page = id switch
        {
            PageId.Settings => _services.GetRequiredService<SettingsViewModel>(),
            PageId.Import => _services.GetRequiredService<ImportViewModel>(),
            _ => new PlaceholderPageViewModel(PageCatalog.TitleOf(id), PageCatalog.PlaceholderTextOf(id)),
        };

        await page.OnNavigatedToAsync(cancellationToken);

        CurrentId = id;
        Current = page;
        Navigated?.Invoke(this, EventArgs.Empty);
    }
}
