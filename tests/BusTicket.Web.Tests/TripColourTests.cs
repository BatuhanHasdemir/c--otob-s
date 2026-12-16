using System.Text.RegularExpressions;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

/// <summary>
/// The six trip colours of the home page (phase 18) in wwwroot/css/app.css, copied next to the tests (see the project
/// file). A colour missing from one theme would leave that theme's marks, icons and chips without colour; one too
/// pale would leave them unreadable.
/// </summary>
public sealed partial class TripColourTests
{
    // The colours a company can be given (Ui/CompanyMark.cs) are the ones the stylesheet must define.
    private static readonly IReadOnlyList<string> Colours = CompanyMark.TripColours;

    public static TheoryData<string> Themes => new() { "light", "dark" };

    [Theory]
    [MemberData(nameof(Themes))]
    public void Each_theme_defines_all_six_colours(string theme)
    {
        var defined = HueTokens(Stylesheet.Block(theme)).Keys.Order();

        Assert.Equal(Colours.Order(), defined);
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void Every_colour_stands_out_from_the_theme_s_surface(string theme)
    {
        var block = Stylesheet.Block(theme);
        var surface = Stylesheet.Colour(block, "surface");

        // 3:1 is what WCAG asks of marks and icons; text in a trip colour is mixed with the ink and reads better still.
        Assert.All(HueTokens(block), hue =>
            Assert.True(Stylesheet.Contrast(hue.Value, surface) >= 3.0,
                $"--hue-{hue.Key} {hue.Value} on {surface} in the {theme} theme: {Stylesheet.Contrast(hue.Value, surface):0.00}:1"));
    }

    [Fact]
    public void The_two_themes_do_not_share_their_colours()
    {
        // The night needs lit colours of its own; the morning's would sink into the black.
        var light = HueTokens(Stylesheet.Block("light"));
        var dark = HueTokens(Stylesheet.Block("dark"));

        Assert.All(Colours, colour => Assert.NotEqual(light[colour], dark[colour], StringComparer.OrdinalIgnoreCase));
    }

    private static Dictionary<string, string> HueTokens(string block) =>
        HuePattern().Matches(block).ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

    [GeneratedRegex(@"--hue-([a-z]+):\s*(#[0-9a-fA-F]{6});")]
    private static partial Regex HuePattern();
}
