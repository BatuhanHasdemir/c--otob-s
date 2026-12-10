using System.Globalization;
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
        var defined = HueTokens(Block(theme)).Keys.Order();

        Assert.Equal(Colours.Order(), defined);
    }

    [Theory]
    [MemberData(nameof(Themes))]
    public void Every_colour_stands_out_from_the_theme_s_surface(string theme)
    {
        var block = Block(theme);
        var surface = Token(block, "surface");

        // 3:1 is what WCAG asks of marks and icons; text in a trip colour is mixed with the ink and reads better still.
        Assert.All(HueTokens(block), hue =>
            Assert.True(Contrast(hue.Value, surface) >= 3.0,
                $"--hue-{hue.Key} {hue.Value} on {surface} in the {theme} theme: {Contrast(hue.Value, surface):0.00}:1"));
    }

    [Fact]
    public void The_two_themes_do_not_share_their_colours()
    {
        // The night needs lit colours of its own; the morning's would sink into the black.
        var light = HueTokens(Block("light"));
        var dark = HueTokens(Block("dark"));

        Assert.All(Colours, colour => Assert.NotEqual(light[colour], dark[colour], StringComparer.OrdinalIgnoreCase));
    }

    private static string Block(string theme)
    {
        var css = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "app.css"));
        var opening = theme == "light" ? ":root {" : "html[data-theme=\"dark\"] {";
        var start = css.IndexOf(opening, StringComparison.Ordinal);
        Assert.True(start >= 0, $"No {opening} block in app.css");

        var end = css.IndexOf("\n}", start, StringComparison.Ordinal);
        return css[start..end];
    }

    private static Dictionary<string, string> HueTokens(string block) =>
        HuePattern().Matches(block).ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

    private static string Token(string block, string name)
    {
        var match = Regex.Match(block, $@"--{name}:\s*(#[0-9a-fA-F]{{6}});");
        Assert.True(match.Success, $"No --{name} colour in the block");
        return match.Groups[1].Value;
    }

    private static double Contrast(string a, string b)
    {
        var (first, second) = (Luminance(a), Luminance(b));
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    private static double Luminance(string hex)
    {
        double Channel(int offset)
        {
            var value = int.Parse(hex.AsSpan(1 + offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(0) + 0.7152 * Channel(2) + 0.0722 * Channel(4);
    }

    [GeneratedRegex(@"--hue-([a-z]+):\s*(#[0-9a-fA-F]{6});")]
    private static partial Regex HuePattern();
}
