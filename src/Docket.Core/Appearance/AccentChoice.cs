namespace Docket.Core.Appearance;

/// <summary>
/// One selectable accent colour: a mid-tone action colour (white text on it stays readable) and the pastel surfaces around it.
/// Colours are "RRGGBB" hex strings so Core needs no UI types. The values are hand-tuned, not computed.
/// </summary>
public sealed record AccentChoice(
    string Id,
    string Name,
    string Accent,        // buttons, links, selected bar, today marker; white text on it
    string AccentDark,    // hover and pressed
    string Stroke,        // drop zone outline
    string Panel,         // selected menu item, drop zone fill
    string SidebarTop,
    string SidebarBottom,
    string HeaderBand,    // table header band
    string RowHover);
