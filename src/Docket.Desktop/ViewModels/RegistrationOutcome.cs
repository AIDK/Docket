namespace Docket.Desktop.ViewModels;

/// <summary>How a registration form ended.</summary>
public enum RegistrationOutcome
{
    Saved,
    Skipped,

    /// <summary>Saving found the email already registered (for example the same email queued twice), so it cannot be registered.</summary>
    Duplicate,
}
