using System.Net.Http.Json;

namespace BusTicket.Web.Map;

/// <summary>
/// wwwroot/data/turkey.json (tools/TurkeyMap/build-turkey-map.cs): the 81 provinces on a flat map <see cref="Width"/>
/// units wide, north up. Coordinates are already projected (x east, y south).
/// </summary>
public sealed record TurkeyMapData(string Source, double Width, double Height, IReadOnlyList<ProvinceShape> Provinces);

/// <summary>
/// A province: <see cref="Id"/> is its plate code (= City id), <see cref="Label"/> a point inside it ([x, y]) and every
/// ring a flat list of coordinates [x0, y0, x1, y1, ...], not repeating the first point.
/// </summary>
public sealed record ProvinceShape(int Id, double[] Label, IReadOnlyList<double[]> Rings);

/// <summary>
/// Loads the map once per app and keeps the tilted scene built from it. A failed download is not cached, so the next
/// visit of the page tries again.
/// </summary>
public sealed class TurkeyMapSource(HttpClient http)
{
    public const string Path = "data/turkey.json";

    private Task<MapScene>? _scene;

    public Task<MapScene> GetSceneAsync()
    {
        if (_scene is { IsFaulted: true } or { IsCanceled: true })
        {
            _scene = null;
        }

        return _scene ??= LoadAsync();
    }

    private async Task<MapScene> LoadAsync()
    {
        var data = await http.GetFromJsonAsync<TurkeyMapData>(Path)
            ?? throw new InvalidOperationException("The map file is empty.");
        return MapScene.Build(data);
    }
}
