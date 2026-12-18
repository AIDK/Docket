namespace Docket.Core.Startup;

/// <summary>Starts Docket when the person signs in to Windows. Implemented with a per-user scheduled task.</summary>
public interface IStartupRegistration
{
    /// <summary>Creates or replaces the sign-in task. <paramref name="startMinimised"/> makes Docket start in the tray with no window.</summary>
    Task EnableAsync(bool startMinimised, CancellationToken cancellationToken = default);

    /// <summary>Removes the sign-in task. Does nothing if there is none.</summary>
    Task DisableAsync(CancellationToken cancellationToken = default);

    /// <summary>Whether the sign-in task exists now.</summary>
    Task<bool> IsEnabledAsync(CancellationToken cancellationToken = default);
}
