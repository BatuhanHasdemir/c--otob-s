namespace BusTicket.Web.Ui;

/// <summary>
/// A company's two-letter mark and colour in trip lists and tickets. Both come from the company name, so a company
/// looks the same on every page and in every session without storing anything.
/// </summary>
public static class CompanyMark
{
    /// <example>"Anadolu Ekspres" → "AE", "Metro" → "ME"</example>
    public static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var letters = words.Length switch
        {
            0 => "?",
            1 => words[0][..Math.Min(2, words[0].Length)],
            _ => $"{words[0][0]}{words[1][0]}",
        };
        return letters.ToUpper(Display.Turkish);
    }

    /// <summary>
    /// Hue (0-359) of the company's colour. FNV-1a over the name: stable across runs, unlike
    /// <see cref="string.GetHashCode()"/>, which is randomised per process.
    /// </summary>
    public static int Hue(string name)
    {
        var hash = 2166136261u;
        foreach (var character in name)
        {
            hash = unchecked((hash ^ character) * 16777619u);
        }

        return (int)(hash % 360);
    }

    /// <summary>
    /// The six trip colours of the stylesheet (phase 18), each a <c>--hue-*</c> token with a morning and a night value.
    /// </summary>
    public static IReadOnlyList<string> TripColours { get; } = ["lagoon", "leaf", "sun", "coral", "rose", "violet"];

    /// <summary>
    /// The company's colour: one of the six trip colours, picked by its hue. Since 360 is a multiple of six, this is
    /// the FNV-1a of the name modulo six.
    /// </summary>
    public static string Colour(string name) => TripColours[Hue(name) % TripColours.Count];

    /// <summary>
    /// The inline style that gives an element the company's colour as its tone: its badge, and in a trip row or on the
    /// trip page also its route line (phase 18).
    /// </summary>
    public static string ToneStyle(string name) => $"--tone:var(--hue-{Colour(name)})";
}
