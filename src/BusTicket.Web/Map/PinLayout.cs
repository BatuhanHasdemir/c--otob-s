namespace BusTicket.Web.Map;

/// <summary>A label's box on screen, in the SVG's user units.</summary>
public readonly record struct LabelBox(double Left, double Top, double Right, double Bottom)
{
    /// <summary>The middle of the label's lower edge, where the HTML label is anchored.</summary>
    public ScreenPoint BottomCenter => new((Left + Right) / 2, Bottom);

    public bool Overlaps(LabelBox other, double gap) =>
        Left < other.Right + gap && other.Left < Right + gap && Top < other.Bottom + gap && other.Top < Bottom + gap;
}

/// <summary>A pin to place: its anchor on the map and the size of its label, in user units.</summary>
public sealed record PinRequest(int Id, ScreenPoint Anchor, double LabelWidth, double LabelHeight);

/// <summary>
/// Where a pin ended up: the label sits on top of a stem <see cref="Stem"/> units tall, centred on it or, when the
/// middle was taken, beside it like a flag; when <see cref="Label"/> is null there was no free place and only the
/// pin's dot is drawn.
/// </summary>
public sealed record PinPlacement(int Id, double Stem, LabelBox? Label)
{
    public bool HasLabel => Label is not null;
}

/// <summary>
/// Puts the labels of the map's pins where they do not cover each other (phase 11). Greedy: pins are placed in the
/// order given (the most important first) and each tries ever taller stems, at each height centred, then as a flag to
/// the right and to the left, until its label is clear of every label placed before it. A label that fits nowhere is
/// left out; the pin is still listed beside the map.
/// </summary>
public static class PinLayout
{
    /// <summary>The stem heights tried, shortest first.</summary>
    public static readonly double[] Stems = [14, 36, 58, 80];

    /// <summary>Space kept between two labels.</summary>
    public const double Gap = 3;

    /// <summary>How far a flag label reaches back over its stem, so the stem meets it near its end.</summary>
    public const double FlagOverlap = 12;

    /// <summary>
    /// How many user units one CSS pixel of a label takes when the map is drawn at its usual width; labels are sized in
    /// pixels (they are HTML), the map in user units.
    /// </summary>
    public const double UnitsPerPixel = 1 / 1.08;

    public static IReadOnlyList<PinPlacement> Place(IEnumerable<PinRequest> pins)
    {
        var placed = new List<LabelBox>();
        var result = new List<PinPlacement>();
        foreach (var pin in pins)
        {
            PinPlacement? placement = null;
            foreach (var box in Stems.SelectMany(stem => Candidates(pin, stem).Select(box => (stem, box))))
            {
                if (!placed.Any(other => other.Overlaps(box.box, Gap)))
                {
                    placed.Add(box.box);
                    placement = new PinPlacement(pin.Id, box.stem, box.box);
                    break;
                }
            }

            result.Add(placement ?? new PinPlacement(pin.Id, Stems[0], null));
        }

        return result;
    }

    /// <summary>The label centred on a stem of the given height.</summary>
    public static LabelBox BoxAt(PinRequest pin, double stem) => BoxFrom(pin, stem, pin.Anchor.X - pin.LabelWidth / 2);

    /// <summary>The places tried at one stem height: centred, a flag to the right, a flag to the left.</summary>
    public static IEnumerable<LabelBox> Candidates(PinRequest pin, double stem)
    {
        yield return BoxAt(pin, stem);
        yield return BoxFrom(pin, stem, pin.Anchor.X - FlagOverlap);
        yield return BoxFrom(pin, stem, pin.Anchor.X + FlagOverlap - pin.LabelWidth);
    }

    private static LabelBox BoxFrom(PinRequest pin, double stem, double left)
    {
        var bottom = pin.Anchor.Y - stem;
        return new LabelBox(left, bottom - pin.LabelHeight, left + pin.LabelWidth, bottom);
    }

    /// <summary>
    /// A label's width in user units, estimated from its text: an average glyph of the label font (12.5px, semibold)
    /// is about 0.58 of the size, plus the padding and the dot.
    /// </summary>
    public static double EstimateWidth(string text) => (text.Length * 12.5 * 0.58 + 30) * UnitsPerPixel;

    /// <summary>One line of the label font with its padding.</summary>
    public static double LabelHeight => 28 * UnitsPerPixel;
}
