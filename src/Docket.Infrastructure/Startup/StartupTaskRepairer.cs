using Docket.Core.Settings;
using Docket.Core.Startup;
using Microsoft.Extensions.Logging;

namespace Docket.Infrastructure.Startup;

/// <summary>
/// Run once in the background after Docket has started: if the sign-in task points at an older install folder (the person
/// installed a new version somewhere else), it is created again for this program. Never throws and never blocks start-up;
/// a failure is logged and the next start tries again.
/// </summary>
public sealed class StartupTaskRepairer(
    IStartupRegistration registration,
    ISettingsService settings,
    ILogger<StartupTaskRepairer> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var saved = await settings.GetAsync(cancellationToken).ConfigureAwait(false);
            var outcome = await registration.EnsureCurrentAsync(saved.StartWithWindows, saved.StartMinimised, cancellationToken).ConfigureAwait(false);
            logger.LogInformation("Start-up task check: {Outcome}.", outcome);
        }
        catch (OperationCanceledException)
        {
            // Docket is closing.
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Checking the start-up task failed; Docket carries on and will check again at the next start.");
        }
    }
}
