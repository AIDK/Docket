using Docket.Core.Appearance;

namespace Docket.Desktop.Presentation;

/// <summary>Applies the chosen accent colour to the running app. A seam so view models never touch WPF resources.</summary>
public interface IThemeService
{
    /// <summary>Switches the accent colour of every window at once. UI thread only.</summary>
    void Apply(AccentChoice choice);
}
