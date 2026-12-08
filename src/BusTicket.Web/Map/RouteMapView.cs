using BusTicket.Contracts.Trips;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Map;

/// <summary>How a province is painted.</summary>
public enum ProvinceState
{
    Plain,

    /// <summary>A destination of the origin this week.</summary>
    Reachable,

    /// <summary>A destination with at least one discounted trip this week.</summary>
    Deal,

    Origin,

    /// <summary>The chosen destination.</summary>
    Destination,
}

/// <summary>An arc from the origin to a destination. <see cref="HasTrips"/> is false for a chosen destination the
/// origin has no trip with a free seat to this week (drawn faint and dashed).</summary>
public sealed record MapArc(int DestinationCityId, string Path, bool IsDeal, bool HasTrips, int Order);

/// <summary>
/// A pin on the map: the origin's or a destination's. <see cref="Label"/> is null when the label found no free place
/// (only the dot is drawn); <see cref="IsMajor"/> labels stay on narrow screens, where the others are hidden.
/// </summary>
public sealed record MapPin(
    int CityId,
    string CityName,
    string? Price,
    bool IsOrigin,
    bool IsDeal,
    bool IsSelected,
    bool HasTrips,
    ScreenPoint Anchor,
    double Stem,
    LabelBox? Label,
    bool IsMajor)
{
    public ScreenPoint StemTop => Anchor with { Y = Anchor.Y - Stem };
}

/// <summary>
/// What the map shows for a choice of origin and destination (phase 11): with only an origin, an arc to every
/// destination it has a trip with a free seat to this week, discounted ones in the accent colour; with a destination
/// too, only that route. Pins carry the city and its lowest fare; their labels are laid out by <see cref="PinLayout"/>.
/// </summary>
public sealed class RouteMapView
{
    /// <summary>Labels kept on narrow screens besides the origin's and the chosen destination's.</summary>
    public const int MajorLabels = 5;

    private readonly Dictionary<int, ProvinceState> _states;

    private RouteMapView(Dictionary<int, ProvinceState> states, IReadOnlyList<MapArc> arcs, IReadOnlyList<MapPin> pins)
    {
        _states = states;
        Arcs = arcs;
        Pins = pins;
    }

    /// <summary>Arcs in drawing order: plain ones first, so discounted ones lie on top.</summary>
    public IReadOnlyList<MapArc> Arcs { get; }

    /// <summary>Pins in drawing order: farthest (northernmost) first, so nearer ones cover them.</summary>
    public IReadOnlyList<MapPin> Pins { get; }

    public static RouteMapView Empty { get; } = new([], [], []);

    public ProvinceState StateOf(int provinceId) => _states.GetValueOrDefault(provinceId);

    public static RouteMapView Build(
        MapScene scene, int? originCityId, int? destinationCityId, IReadOnlyList<RouteOfferDto> routes, Func<int, string> cityName)
    {
        if (originCityId is not { } origin || !scene.Has(origin))
        {
            return Empty;
        }

        var destination = destinationCityId is { } chosen && chosen != origin && scene.Has(chosen) ? chosen : (int?)null;
        var known = routes.Where(r => scene.Has(r.DestinationCityId) && r.DestinationCityId != origin).ToList();
        var shown = destination is { } only
            ? known.Where(r => r.DestinationCityId == only).ToList()
            : known;

        var states = new Dictionary<int, ProvinceState> { [origin] = ProvinceState.Origin };
        foreach (var route in shown)
        {
            states[route.DestinationCityId] = IsDeal(route) ? ProvinceState.Deal : ProvinceState.Reachable;
        }

        if (destination is { } selected)
        {
            states[selected] = ProvinceState.Destination;
        }

        // The arcs: one per shown route, or a faint one to a chosen destination without trips this week.
        var arcSpecs = shown.Select(route => (route.DestinationCityId, IsDeal: IsDeal(route), HasTrips: true)).ToList();
        if (destination is { } lonely && shown.Count == 0)
        {
            arcSpecs.Add((lonely, false, false));
        }

        var arcs = arcSpecs
            .OrderBy(arc => arc.IsDeal)
            .ThenBy(arc => arc.DestinationCityId)
            .Select((arc, index) => new MapArc(
                arc.DestinationCityId, scene.ArcPath(origin, arc.DestinationCityId), arc.IsDeal, arc.HasTrips, index))
            .ToList();

        // Pins, most important first: they get the best places and stay on narrow screens.
        var candidates = new List<(int Id, string Name, string? Price, bool IsDeal, bool HasTrips)>
        {
            (origin, cityName(origin), null, false, true),
        };
        if (destination is { } target && shown.Count == 0)
        {
            candidates.Add((target, cityName(target), "sefer yok", false, false));
        }

        candidates.AddRange(shown
            .OrderByDescending(r => r.DestinationCityId == destination)
            .ThenByDescending(IsDeal)
            .ThenBy(r => r.LowestPrice)
            .ThenBy(r => r.DestinationCityId)
            .Select(r => (r.DestinationCityId, cityName(r.DestinationCityId), (string?)Display.MoneyShort(r.LowestPrice), IsDeal(r), true)));

        var placements = PinLayout.Place(candidates.Select(c => new PinRequest(
            c.Id, scene.Anchors[c.Id], PinLayout.EstimateWidth(LabelText(c.Name, c.Price, c.Id == origin)), PinLayout.LabelHeight)));

        var pins = candidates
            .Zip(placements, (c, p) => new MapPin(
                c.Id,
                c.Name,
                c.Price,
                IsOrigin: c.Id == origin,
                c.IsDeal,
                IsSelected: c.Id == destination,
                c.HasTrips,
                scene.Anchors[c.Id],
                p.Stem,
                p.Label,
                IsMajor: c.Id == origin || c.Id == destination))
            .ToList();

        // The first few destination labels that found a place stay on narrow screens too.
        var majors = pins.Where(p => !p.IsMajor && p.Label is not null).Take(MajorLabels).Select(p => p.CityId).ToHashSet();
        pins = pins
            .Select(p => majors.Contains(p.CityId) ? p with { IsMajor = true } : p)
            .OrderBy(p => p.Anchor.Y)
            .ThenBy(p => p.CityId)
            .ToList();

        return new RouteMapView(states, arcs, pins);
    }

    /// <summary>The text a pin's label shows, used for its width: "Kalkış İstanbul", "Ankara ₺590".</summary>
    public static string LabelText(string cityName, string? price, bool isOrigin) =>
        isOrigin ? $"Kalkış {cityName}" : price is null ? cityName : $"{cityName} {price}";

    public static bool IsDeal(RouteOfferDto route) => route.DiscountedTripCount > 0;
}
