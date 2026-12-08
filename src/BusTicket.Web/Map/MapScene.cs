using System.Globalization;
using System.Text;

namespace BusTicket.Web.Map;

/// <summary>The SVG's visible area, in user units.</summary>
public readonly record struct ViewBox(double X, double Y, double Width, double Height)
{
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"{X:0.#} {Y:0.#} {Width:0.#} {Height:0.#}");

    /// <summary>Where a point lies across the box, 0–100, for HTML laid over the SVG.</summary>
    public (double Left, double Top) Percent(ScreenPoint point) =>
        ((point.X - X) / Width * 100, (point.Y - Y) / Height * 100);
}

/// <summary>
/// The home page's map (phase 11), drawn once: every province's outline seen through <see cref="TiltedProjection"/>,
/// the whole country's outline for the slab's sides, each province's anchor point on the surface, and the paths of the
/// arcs that rise from one province to another. Everything is plain SVG path data in screen units, so the component
/// only chooses classes and the browser does the rest.
/// </summary>
public sealed class MapScene
{
    /// <summary>Tilt and camera distance of the view (see <see cref="TiltedProjection"/>).</summary>
    public const double Tilt = 50;
    public const double CameraDistance = 1900;

    /// <summary>How deep the slab looks under the surface, in screen units at its south edge.</summary>
    public const double Thickness = 16;

    /// <summary>Room above the map's north edge for arcs, pins and labels, and below the slab for its shadow.</summary>
    public const double TopRoom = 120;
    public const double BottomRoom = 22;
    public const double SideRoom = 12;

    private const int ArcSamples = 28;

    private readonly Dictionary<int, (double X, double Y)> _labels;

    private MapScene(
        TiltedProjection projection,
        IReadOnlyDictionary<int, string> provincePaths,
        string outline,
        Dictionary<int, (double X, double Y)> labels,
        ViewBox box)
    {
        Projection = projection;
        ProvincePaths = provincePaths;
        Outline = outline;
        _labels = labels;
        Anchors = labels.ToDictionary(l => l.Key, l => projection.Project(l.Value.X, l.Value.Y));
        Box = box;
    }

    public TiltedProjection Projection { get; }

    /// <summary>SVG path data of each province's surface, by plate code.</summary>
    public IReadOnlyDictionary<int, string> ProvincePaths { get; }

    /// <summary>Every ring of every province in one path: the country's shape, for the slab's sides.</summary>
    public string Outline { get; }

    /// <summary>Each province's anchor (its label point) on the surface, on screen.</summary>
    public IReadOnlyDictionary<int, ScreenPoint> Anchors { get; }

    public ViewBox Box { get; }

    public static MapScene Build(TurkeyMapData data)
    {
        var projection = new TiltedProjection(data.Width, data.Height, Tilt, CameraDistance);
        var paths = new Dictionary<int, string>();
        var outline = new StringBuilder();
        var (minX, minY, maxX, maxY) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);

        foreach (var province in data.Provinces)
        {
            var path = new StringBuilder();
            foreach (var ring in province.Rings)
            {
                for (var i = 0; i + 1 < ring.Length; i += 2)
                {
                    var point = projection.Project(ring[i], ring[i + 1]);
                    (minX, minY) = (Math.Min(minX, point.X), Math.Min(minY, point.Y));
                    (maxX, maxY) = (Math.Max(maxX, point.X), Math.Max(maxY, point.Y));
                    path.Append(i == 0 ? 'M' : 'L');
                    AppendPoint(path, point);
                }

                path.Append('Z');
            }

            paths[province.Id] = path.ToString();
            outline.Append(path);
        }

        var box = new ViewBox(
            minX - SideRoom,
            minY - TopRoom,
            maxX - minX + 2 * SideRoom,
            maxY - minY + TopRoom + Thickness + BottomRoom);
        var labels = data.Provinces.ToDictionary(p => p.Id, p => (p.Label[0], p.Label[1]));
        return new MapScene(projection, paths, outline.ToString(), labels, box);
    }

    public bool Has(int provinceId) => _labels.ContainsKey(provinceId);

    /// <summary>A point straight above the province's anchor, <paramref name="height"/> screen units up.</summary>
    public ScreenPoint Above(int provinceId, double height)
    {
        var anchor = Anchors[provinceId];
        return anchor with { Y = anchor.Y - height };
    }

    /// <summary>How high an arc between the two provinces rises, in map units: longer routes rise higher.</summary>
    public double ArcHeight(int from, int to)
    {
        var (a, b) = (_labels[from], _labels[to]);
        var distance = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));
        return Math.Clamp(distance * 0.32, 22, 140);
    }

    /// <summary>
    /// SVG path data of an arc from one province's anchor to the other's: a parabola in the vertical plane through
    /// both, sampled and projected, so it leans back with the map like a real flight path would.
    /// </summary>
    public string ArcPath(int from, int to)
    {
        var (a, b) = (_labels[from], _labels[to]);
        var peak = ArcHeight(from, to);
        var path = new StringBuilder();
        for (var i = 0; i <= ArcSamples; i++)
        {
            var t = (double)i / ArcSamples;
            var point = Projection.Project(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, 4 * peak * t * (1 - t));
            path.Append(i == 0 ? 'M' : 'L');
            AppendPoint(path, point);
        }

        return path.ToString();
    }

    private static void AppendPoint(StringBuilder path, ScreenPoint point) =>
        path.Append(CultureInfo.InvariantCulture, $"{point.X:0.#} {point.Y:0.#}");
}
