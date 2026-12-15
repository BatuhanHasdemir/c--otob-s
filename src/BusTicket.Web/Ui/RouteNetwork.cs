using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Ui;

/// <summary>Which field of the search box a city list belongs to.</summary>
public enum RouteEnd
{
    Origin,
    Destination,
}

/// <summary>
/// The routes on sale (phase 12), from <c>GET api/trips/connections</c>: which provinces the search box offers. With
/// neither city chosen, Nereden lists the origins of bookable trips and Nereye their destinations; once one is chosen,
/// the other lists only the cities the search finds something to or from: direct trips, or (phase 20) connecting
/// journeys, whose cities the list marks "aktarmalı". Only a filter for the lists: the server checks every search again.
/// </summary>
public sealed class RouteNetwork
{
    private readonly Dictionary<int, HashSet<int>> _destinationsOf;
    private readonly Dictionary<int, HashSet<int>> _originsOf;
    private readonly HashSet<(int Origin, int Destination)> _viaTransferOnly;

    private RouteNetwork(
        Dictionary<int, HashSet<int>> destinationsOf,
        Dictionary<int, HashSet<int>> originsOf,
        HashSet<(int Origin, int Destination)> viaTransferOnly)
    {
        _destinationsOf = destinationsOf;
        _originsOf = originsOf;
        _viaTransferOnly = viaTransferOnly;
    }

    public static RouteNetwork From(IEnumerable<RouteConnectionDto> connections)
    {
        var destinationsOf = new Dictionary<int, HashSet<int>>();
        var originsOf = new Dictionary<int, HashSet<int>>();
        var direct = new HashSet<(int, int)>();
        var viaTransfer = new HashSet<(int Origin, int Destination)>();
        foreach (var connection in connections)
        {
            var origin = connection.OriginCityId;
            foreach (var destination in connection.DestinationCityIds.Where(d => d != origin))
            {
                Add(destinationsOf, origin, destination);
                Add(originsOf, destination, origin);
                direct.Add((origin, destination));
            }

            // An older server's answer has no connecting routes.
            foreach (var destination in (connection.ConnectingDestinationCityIds ?? []).Where(d => d != origin))
            {
                Add(destinationsOf, origin, destination);
                Add(originsOf, destination, origin);
                viaTransfer.Add((origin, destination));
            }
        }

        // A route with direct trips is a direct one, whatever else reaches it.
        viaTransfer.ExceptWith(direct);
        return new RouteNetwork(destinationsOf, originsOf, viaTransfer);
    }

    /// <summary>Whether the search finds something from the origin to the destination on some day: a trip or a journey.</summary>
    public bool Connects(int originCityId, int destinationCityId) =>
        _destinationsOf.TryGetValue(originCityId, out var destinations) && destinations.Contains(destinationCityId);

    /// <summary>Whether the route has no direct trip on any day, only connecting journeys.</summary>
    public bool OnlyViaTransfer(int originCityId, int destinationCityId) =>
        _viaTransferOnly.Contains((originCityId, destinationCityId));

    /// <summary>
    /// Whether a city of the <paramref name="field"/> list is reached from or to the other field's city only with a
    /// transfer: the list marks it "aktarmalı". Never with the other field empty.
    /// </summary>
    public bool ViaTransfer(RouteEnd field, int cityId, int? otherCityId) =>
        otherCityId is { } other
        && (field == RouteEnd.Origin ? OnlyViaTransfer(cityId, other) : OnlyViaTransfer(other, cityId));

    /// <summary>
    /// The cities Nereden offers, in the given order: those the search finds something from to the destination, or with
    /// any trip when no destination is chosen.
    /// </summary>
    public IReadOnlyList<CityDto> Origins(IReadOnlyList<CityDto> cities, int? destinationCityId) =>
        cities.Where(c => destinationCityId is { } destination ? Connects(c.Id, destination) : _destinationsOf.ContainsKey(c.Id))
            .ToList();

    /// <summary>
    /// The cities Nereye offers, in the given order: those the search finds something to from the origin, or any trip's
    /// destination when no origin is chosen.
    /// </summary>
    public IReadOnlyList<CityDto> Destinations(IReadOnlyList<CityDto> cities, int? originCityId) =>
        cities.Where(c => originCityId is { } origin ? Connects(origin, c.Id) : _originsOf.ContainsKey(c.Id))
            .ToList();

    /// <summary>What a city list says when the routes on sale could not be loaded: it then lists nothing.</summary>
    public const string UnavailableNote = "Seferi olan iller yüklenemedi. Listeyi yeniden açın ya da sayfayı yenileyin.";

    /// <summary>What a city list says when it has nothing to show.</summary>
    /// <param name="field">The list's field.</param>
    /// <param name="otherCity">Name of the city chosen in the other field, if any.</param>
    /// <param name="hasChoices">Whether the list has cities before the typed text narrows it.</param>
    public static string EmptyNote(RouteEnd field, string? otherCity, bool hasChoices) =>
        hasChoices ? "Yazdığınıza uyan, seferi olan bir il yok."
        : otherCity is null ? "Şu anda satışta sefer yok."
        : field == RouteEnd.Origin ? $"{TurkishGrammar.Dative(otherCity)} satışta sefer yok."
        : $"{TurkishGrammar.Ablative(otherCity)} satışta sefer yok.";

    private static void Add(Dictionary<int, HashSet<int>> map, int key, int value)
    {
        if (!map.TryGetValue(key, out var set))
        {
            map[key] = set = [];
        }

        set.Add(value);
    }
}
