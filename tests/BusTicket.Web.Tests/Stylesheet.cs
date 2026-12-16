using System.Globalization;
using System.Text.RegularExpressions;

namespace BusTicket.Web.Tests;

/// <summary>
/// The colour tokens of wwwroot/css/app.css, copied next to the tests (see the project file), and the WCAG contrast
/// between two of them.
/// </summary>
internal static class Stylesheet
{
    /// <summary>The custom properties of a theme: <c>:root</c> for "light", <c>html[data-theme="dark"]</c> for "dark".</summary>
    public static string Block(string theme)
    {
        var css = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "app.css"));
        var opening = theme == "light" ? ":root {" : "html[data-theme=\"dark\"] {";
        var start = css.IndexOf(opening, StringComparison.Ordinal);
        Assert.True(start >= 0, $"No {opening} block in app.css");

        var end = css.IndexOf("\n}", start, StringComparison.Ordinal);
        return css[start..end];
    }

    /// <summary>The <c>#rrggbb</c> value of <c>--name</c> in a theme's block.</summary>
    public static string Colour(string block, string name)
    {
        var match = Regex.Match(block, $@"--{name}:\s*(#[0-9a-fA-F]{{6}});");
        Assert.True(match.Success, $"No --{name} colour (#rrggbb) in the block");
        return match.Groups[1].Value;
    }

    /// <summary>The WCAG 2 contrast ratio of two <c>#rrggbb</c> colours, from 1 (the same) to 21 (black on white).</summary>
    public static double Contrast(string a, string b)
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
}
