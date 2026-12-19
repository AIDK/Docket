using System.Globalization;
using System.Text.RegularExpressions;
using Docket.Core.Appearance;

namespace Docket.UnitTests.Appearance;

public class AccentPaletteTests
{
    private const string PaperHex = "FAFDFC"; // window background, Themes/Colors.xaml

    public static TheoryData<string> Ids()
    {
        var data = new TheoryData<string>();
        foreach (var c in AccentPalette.All)
            data.Add(c.Id);
        return data;
    }

    [Fact]
    public void All_HasTheSixAgreedColours()
        => Assert.Equal(["teal", "blue", "lavender", "rose", "peach", "sage"], AccentPalette.All.Select(c => c.Id));

    [Fact]
    public void All_IdsAreUnique()
        => Assert.Equal(AccentPalette.All.Count, AccentPalette.All.Select(c => c.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

    [Fact]
    public void Default_IsTeal()
        => Assert.Equal("teal", AccentPalette.Default.Id);

    [Theory]
    [MemberData(nameof(Ids))]
    public void Choice_AllColoursAreSixDigitHex(string id)
    {
        var c = AccentPalette.Resolve(id);
        foreach (var hex in new[] { c.Accent, c.AccentDark, c.Stroke, c.Panel, c.SidebarTop, c.SidebarBottom, c.HeaderBand, c.RowHover })
            Assert.Matches("^[0-9A-F]{6}$", hex);
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Choice_WhiteTextOnAccent_MeetsAaContrast(string id)
        => Assert.True(Contrast(AccentPalette.Resolve(id).Accent, "FFFFFF") >= 4.5);

    [Theory]
    [MemberData(nameof(Ids))]
    public void Choice_AccentTextOnPaper_MeetsAaContrast(string id)
        => Assert.True(Contrast(AccentPalette.Resolve(id).Accent, PaperHex) >= 4.5); // links and outline buttons

    [Theory]
    [MemberData(nameof(Ids))]
    public void Choice_AccentDarkTextOnPanel_MeetsAaContrast(string id)
    {
        var c = AccentPalette.Resolve(id);
        Assert.True(Contrast(c.AccentDark, c.Panel) >= 4.5); // text on the mint panel uses the dark accent
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Choice_AccentDark_IsDarkerThanAccent(string id)
    {
        var c = AccentPalette.Resolve(id);
        Assert.True(Luminance(c.AccentDark) < Luminance(c.Accent));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Choice_Surfaces_AreLight(string id)
    {
        var c = AccentPalette.Resolve(id);
        foreach (var hex in new[] { c.Panel, c.SidebarTop, c.SidebarBottom, c.HeaderBand, c.RowHover })
            Assert.True(Luminance(hex) > 0.75, $"{id} surface {hex} is too dark");
    }

    [Fact]
    public void Find_IsCaseInsensitive()
        => Assert.Equal("lavender", AccentPalette.Find("LAVENDER")?.Id);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("magenta")]
    public void Resolve_MissingOrUnknown_ReturnsDefault(string? id)
    {
        Assert.Same(AccentPalette.Default, AccentPalette.Resolve(id));
        Assert.False(AccentPalette.IsKnown(id));
    }

    [Fact]
    public void Default_MatchesTheColoursInColorsXaml()
    {
        // The XAML holds the teal defaults the app starts with; this keeps it from drifting away from the palette.
        var xaml = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Docket.Desktop", "Themes", "Colors.xaml"));
        var d = AccentPalette.Default;
        Assert.Equal(d.Accent, XamlColour(xaml, "TealColor"));
        Assert.Equal(d.AccentDark, XamlColour(xaml, "TealDarkColor"));
        Assert.Equal(d.Stroke, XamlColour(xaml, "MintStrokeColor"));
        Assert.Equal(d.Panel, XamlColour(xaml, "PanelColor"));
        Assert.Equal(d.SidebarTop, XamlColour(xaml, "SidebarTopColor"));
        Assert.Equal(d.SidebarBottom, XamlColour(xaml, "SidebarBottomColor"));
        Assert.Equal(d.HeaderBand, XamlColour(xaml, "HeaderBandColor"));
        Assert.Equal(d.RowHover, XamlColour(xaml, "RowHoverColor"));
        Assert.Equal(PaperHex, XamlColour(xaml, "PaperColor"));
    }

    private static string XamlColour(string xaml, string key)
    {
        var m = Regex.Match(xaml, $"x:Key=\"{key}\">#([0-9A-Fa-f]{{6}})<");
        Assert.True(m.Success, $"{key} not found in Colors.xaml");
        return m.Groups[1].Value.ToUpperInvariant();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Docket.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Docket.sln not found above the test folder.");
    }

    private static double Contrast(string a, string b)
    {
        var (hi, lo) = (Luminance(a), Luminance(b));
        if (hi < lo)
            (hi, lo) = (lo, hi);
        return (hi + 0.05) / (lo + 0.05);
    }

    private static double Luminance(string hex)
    {
        double Channel(int i)
        {
            var c = int.Parse(hex.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(0) + 0.7152 * Channel(2) + 0.0722 * Channel(4);
    }
}
