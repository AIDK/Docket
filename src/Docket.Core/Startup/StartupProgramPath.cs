namespace Docket.Core.Startup;

/// <summary>Compares the program a sign-in task starts with the program that is running now.</summary>
public static class StartupProgramPath
{
    /// <summary>
    /// True when both name the same file: ignoring case, surrounding quotes and spaces, forward or back slashes and a trailing
    /// separator. An empty or missing path never matches, so an unreadable task is replaced rather than trusted.
    /// </summary>
    public static bool IsSame(string? registered, string? running)
    {
        var a = Normalise(registered);
        var b = Normalise(running);
        return a.Length > 0 && b.Length > 0 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalise(string? path)
        => (path ?? string.Empty).Trim().Trim('"').Trim().Replace('/', '\\').TrimEnd('\\');
}
