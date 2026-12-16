namespace BusTicket.Web.Tests;

/// <summary>
/// The seat map's colours in wwwroot/css/app.css (Components/SeatMap.razor, Purchase/SeatSelection.cs). A taken seat is
/// filled with its passenger's colour, pink for a woman and blue for a man (--seat-taken only if the gender were
/// missing). Pale tints of those colours left a taken seat looking free, so the fill has to stand out from a free seat
/// and the seat number has to stay readable on it, in both themes.
/// </summary>
public sealed class SeatColourTests
{
    public static TheoryData<string, string> TakenSeats => new()
    {
        { "light", "seat-female" },
        { "light", "seat-male" },
        { "light", "seat-taken" },
        { "dark", "seat-female" },
        { "dark", "seat-male" },
        { "dark", "seat-taken" },
    };

    [Theory]
    [MemberData(nameof(TakenSeats))]
    public void A_taken_seat_stands_out_from_a_free_seat(string theme, string taken)
    {
        var block = Stylesheet.Block(theme);
        var fill = Stylesheet.Colour(block, taken);
        var free = Stylesheet.Colour(block, "seat-free");

        // 3:1 is what WCAG asks of the parts of a control that show its state (non-text contrast).
        var contrast = Stylesheet.Contrast(fill, free);
        Assert.True(contrast >= 3.0, $"--{taken} {fill} next to --seat-free {free} in the {theme} theme: {contrast:0.00}:1");
    }

    [Theory]
    [MemberData(nameof(TakenSeats))]
    public void The_number_on_a_taken_seat_is_readable(string theme, string taken)
    {
        var block = Stylesheet.Block(theme);
        var fill = Stylesheet.Colour(block, taken);
        var ink = Stylesheet.Colour(block, $"{taken}-ink");

        // The seat number is normal-size text: 4.5:1.
        var contrast = Stylesheet.Contrast(ink, fill);
        Assert.True(contrast >= 4.5, $"--{taken}-ink {ink} on --{taken} {fill} in the {theme} theme: {contrast:0.00}:1");
    }
}
