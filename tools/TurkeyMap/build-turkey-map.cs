// Builds src/BusTicket.Web/wwwroot/data/turkey.json, the outline of Turkey's 81 provinces for the home page's map
// (phase 11), from Natural Earth's 1:10m "Admin 1 – States, Provinces" GeoJSON (public domain).
//
//   dotnet run tools/TurkeyMap/build-turkey-map.cs -- <ne_10m_admin_1_states_provinces.geojson> <turkey.json>
//
// Only Turkey's features are kept (iso_3166_2 "TR-01".."TR-81", whose number is the plate code and so the City id).
// Every point is projected once, here, to a flat map 1000 units wide (equirectangular, x scaled by the cosine of the
// middle latitude, north up), each ring is simplified (Douglas-Peucker) and tiny islets are dropped. The client tilts
// the flat map itself (Map/TiltedProjection.cs), so this file stays a plain outline. The output is deterministic.

using System.Globalization;
using System.Text;
using System.Text.Json;

const double Width = 1000;
const double Tolerance = 0.35; // map units; about a third of a pixel at the widest the map is drawn
const double MinRingArea = 1.5; // square map units; smaller islets would only be a dot

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: dotnet run build-turkey-map.cs -- <input.geojson> <output.json>");
    return 1;
}

using var document = JsonDocument.Parse(File.ReadAllBytes(args[0]));
var provinces = new List<(int Id, double Lon, double Lat, List<List<(double Lon, double Lat)>> Rings)>();
foreach (var feature in document.RootElement.GetProperty("features").EnumerateArray())
{
    var properties = feature.GetProperty("properties");
    var code = properties.TryGetProperty("iso_3166_2", out var iso) ? iso.GetString() : null;
    if (code is null || !code.StartsWith("TR-", StringComparison.Ordinal))
    {
        continue;
    }

    var id = int.Parse(code[3..], CultureInfo.InvariantCulture);
    var geometry = feature.GetProperty("geometry");
    var polygons = geometry.GetProperty("type").GetString() switch
    {
        "Polygon" => new List<JsonElement> { geometry.GetProperty("coordinates") },
        "MultiPolygon" => geometry.GetProperty("coordinates").EnumerateArray().ToList(),
        var other => throw new InvalidOperationException($"{code}: unexpected geometry {other}."),
    };

    var rings = polygons
        .SelectMany(polygon => polygon.EnumerateArray())
        .Select(ring => ring.EnumerateArray().Select(p => (p[0].GetDouble(), p[1].GetDouble())).ToList())
        .ToList();
    provinces.Add((id, properties.GetProperty("longitude").GetDouble(), properties.GetProperty("latitude").GetDouble(), rings));
}

if (provinces.Count != 81 || provinces.Select(p => p.Id).Order().SequenceEqual(Enumerable.Range(1, 81)) is false)
{
    Console.Error.WriteLine($"Expected the 81 provinces TR-01..TR-81, found {provinces.Count}.");
    return 1;
}

var allPoints = provinces.SelectMany(p => p.Rings).SelectMany(r => r).ToList();
var (west, east) = (allPoints.Min(p => p.Lon), allPoints.Max(p => p.Lon));
var (south, north) = (allPoints.Min(p => p.Lat), allPoints.Max(p => p.Lat));
var xScale = Math.Cos((south + north) / 2 * Math.PI / 180);
var unit = Width / ((east - west) * xScale);
var height = Math.Round((north - south) * unit, 1);

(double X, double Y) Project(double lon, double lat) => ((lon - west) * xScale * unit, (north - lat) * unit);

var output = new StringBuilder();
output.Append("{\"source\":\"Natural Earth 1:10m Admin 1 - States, Provinces (public domain), naturalearthdata.com\",");
output.Append(Invariant($"\"width\":{Width},\"height\":{height},\"provinces\":["));
var keptPoints = 0;
foreach (var (province, index) in provinces.OrderBy(p => p.Id).Select((p, i) => (p, i)))
{
    var rings = province.Rings
        .Select(ring => Simplify(ring.Select(p => Project(p.Lon, p.Lat)).ToList(), Tolerance))
        .Where(ring => ring.Count >= 4 && Math.Abs(Area(ring)) >= MinRingArea)
        .ToList();
    if (rings.Count == 0)
    {
        throw new InvalidOperationException($"TR-{province.Id:00} lost every ring.");
    }

    keptPoints += rings.Sum(r => r.Count - 1);
    var (labelX, labelY) = Project(province.Lon, province.Lat);
    output.Append(index == 0 ? "" : ",");
    output.Append(Invariant($"{{\"id\":{province.Id},\"label\":[{Round(labelX)},{Round(labelY)}],\"rings\":["));
    output.AppendJoin(',', rings.Select(ring =>
        "[" + string.Join(',', ring.Take(ring.Count - 1).SelectMany(p => new[] { Round(p.X), Round(p.Y) })) + "]"));
    output.Append("]}");
}

output.Append("]}\n");
File.WriteAllText(args[1], output.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
Console.WriteLine(Invariant($"{provinces.Count} provinces, {allPoints.Count} → {keptPoints} points, {Width}×{height}, {new FileInfo(args[1]).Length / 1024.0:0.0} KiB"));
return 0;

static string Round(double value) => Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture);

static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

// Shoelace formula; the sign gives the winding, the size is what counts here.
static double Area(List<(double X, double Y)> ring)
{
    var sum = 0d;
    for (var i = 0; i < ring.Count - 1; i++)
    {
        sum += ring[i].X * ring[i + 1].Y - ring[i + 1].X * ring[i].Y;
    }

    return sum / 2;
}

// Douglas-Peucker on a closed ring (first point = last point): the ring is split at the point farthest from its start,
// so both halves have distinct ends, and each half is simplified on its own.
static List<(double X, double Y)> Simplify(List<(double X, double Y)> ring, double tolerance)
{
    if (ring.Count < 4)
    {
        return ring;
    }

    var far = Enumerable.Range(1, ring.Count - 2)
        .MaxBy(i => Math.Pow(ring[i].X - ring[0].X, 2) + Math.Pow(ring[i].Y - ring[0].Y, 2));
    var keep = new bool[ring.Count];
    keep[0] = keep[far] = keep[^1] = true;
    Mark(ring, 0, far, tolerance, keep);
    Mark(ring, far, ring.Count - 1, tolerance, keep);
    return ring.Where((_, i) => keep[i]).ToList();
}

static void Mark(List<(double X, double Y)> points, int first, int last, double tolerance, bool[] keep)
{
    var stack = new Stack<(int First, int Last)>();
    stack.Push((first, last));
    while (stack.Count > 0)
    {
        var (a, b) = stack.Pop();
        var (maxDistance, index) = (0d, -1);
        for (var i = a + 1; i < b; i++)
        {
            var distance = DistanceToSegment(points[i], points[a], points[b]);
            if (distance > maxDistance)
            {
                (maxDistance, index) = (distance, i);
            }
        }

        if (index >= 0 && maxDistance > tolerance)
        {
            keep[index] = true;
            stack.Push((a, index));
            stack.Push((index, b));
        }
    }
}

static double DistanceToSegment((double X, double Y) p, (double X, double Y) a, (double X, double Y) b)
{
    var (dx, dy) = (b.X - a.X, b.Y - a.Y);
    var lengthSquared = dx * dx + dy * dy;
    var t = lengthSquared == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lengthSquared, 0, 1);
    return Math.Sqrt(Math.Pow(p.X - (a.X + t * dx), 2) + Math.Pow(p.Y - (a.Y + t * dy), 2));
}
