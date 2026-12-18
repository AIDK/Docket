using Docket.Core.Import;
using Docket.Desktop.Navigation;
using Docket.Desktop.ViewModels;
using Microsoft.Extensions.Logging;

namespace Docket.Desktop.Presentation;

/// <summary>
/// Where emails dropped anywhere in the window, or chosen with the Import Email button, go. Reading the drop and registering
/// stay in <see cref="ImportViewModel"/>; this shows its page afterwards so the person can set the due date.
/// </summary>
public sealed class EmailDropService
{
    private readonly ImportViewModel _import;
    private readonly INavigationService _navigation;

    private readonly IConfirmationService _confirmation;
    private readonly ILogger<EmailDropService> _logger;

    public EmailDropService(ImportViewModel import, INavigationService navigation, IConfirmationService confirmation, ILogger<EmailDropService> logger)
    {
        _import = import;
        _navigation = navigation;
        _confirmation = confirmation;
        _logger = logger;
    }

    /// <summary>Emails that were read and are waiting for a due date on the Import page.</summary>
    public int WaitingCount => _import.WaitingCount;


    public Task ShowImportPageAsync() => _navigation.NavigateToAsync(PageId.Import);

    public bool CanAcceptDrop => _import.CanAcceptDrop;

    /// <summary>Registers .msg files chosen with the Import Email button, then shows the registration page. False if something went wrong (already logged).</summary>
    public Task<bool> ImportFilesAsync(IReadOnlyList<string> paths)
        => RunAsync(() => _import.HandleFilesAsync(paths));

    /// <summary>An email dropped on the window. False if something went wrong (already logged).</summary>
    public Task<bool> HandleAsync(DroppedData data)
        => RunAsync(() => _import.HandleDropAsync(data));

    // Called from event handlers (async void), so nothing may escape: log it and report failure.
    private async Task<bool> RunAsync(Func<Task<bool>> handle)
    {
        try
        {
            // A refused drop (busy, saving, being reset) changes nothing, so it must not move the person anywhere.
            if (await handle())
                await ShowImportIfAnythingToDoAsync();
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Handling a dropped or chosen email failed.");
            return false;
        }
    }

    private async Task ShowImportIfAnythingToDoAsync()
    {
        if (!_import.HasResults && _import.Registration is null)
            return;

        // Do not throw away what the person is typing (an open reminder, the settings form) without asking.
        if (_navigation.Current is { HasUnsavedWork: true } && !_confirmation.Confirm(
                "Email read",
                "Docket has read the email and needs a due date for it on the Import page. Changes you have not saved on this page will be lost if you go there now.",
                "Go to the Import page"))
        {
            // The dashboard banner leads back to the Import page; refresh the page that stayed open.
            if (_navigation.Current is { } current)
                await current.OnRemindersChangedAsync();
            return;
        }

        await _navigation.NavigateToAsync(PageId.Import);
    }
}
