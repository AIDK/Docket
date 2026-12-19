using System.Windows;
using System.Windows.Media;
using Docket.Core.Appearance;

namespace Docket.Desktop.Presentation;

/// <summary>
/// Replaces the accent brushes in the application resources. Views use these brushes through DynamicResource, so every
/// open window follows at once. Status colours, text colours, the logo and the title bar are never touched.
/// The brush keys keep their original "Teal" names; they now mean "the accent".
/// </summary>
public sealed class ThemeService : IThemeService
{
    public void Apply(AccentChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        var resources = Application.Current.Resources;

        // The button shadow takes a Color (an effect cannot take a brush), so the colour itself is replaced as well.
        resources["TealColor"] = ParseColor(choice.Accent);
        Set(resources, "TealBrush", choice.Accent);
        Set(resources, "TealDarkBrush", choice.AccentDark);
        Set(resources, "MintStrokeBrush", choice.Stroke);
        Set(resources, "PanelBrush", choice.Panel);
        Set(resources, "HeaderBandBrush", choice.HeaderBand);
        Set(resources, "RowHoverBrush", choice.RowHover);

        var sidebar = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        sidebar.GradientStops.Add(new GradientStop(ParseColor(choice.SidebarTop), 0));
        sidebar.GradientStops.Add(new GradientStop(ParseColor(choice.SidebarBottom), 1));
        sidebar.Freeze();
        resources["SidebarBrush"] = sidebar;
    }

    private static void Set(ResourceDictionary resources, string key, string hex)
    {
        var brush = new SolidColorBrush(ParseColor(hex));
        brush.Freeze();
        resources[key] = brush;
    }

    private static Color ParseColor(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
}
