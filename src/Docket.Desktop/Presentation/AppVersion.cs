using System.Reflection;

namespace Docket.Desktop.Presentation;

/// <summary>The version of the running exe, set by &lt;Version&gt; in Docket.Desktop.csproj.</summary>
public static class AppVersion
{
    public static string Text { get; } = Read();

    private static string Read()
    {
        var info = typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        // The SDK appends "+<commit>" to the informational version; the label shows only the number.
        var number = info?.Split('+')[0];
        return $"Docket version {(string.IsNullOrWhiteSpace(number) ? "unknown" : number)}";
    }
}
