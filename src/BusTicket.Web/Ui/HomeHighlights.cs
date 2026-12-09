using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Ui;

/// <summary>
/// A card of the home page's deals rail (phase 15): one company's discounted trips on a route. It opens the search on
/// the day of the best deal; "until" is the day of the last discounted trip on sale.
/// </summary>
public sealed record DealCard(
    string Key,
    int OriginCityId,
    string Company,
    string Route,
    string Headline,
    decimal Price,
    decimal ListPrice,
    string Until,
    string Trips,
    string Href,
    string AccessibleName)
{
    public static DealCard From(TripDealDto deal, DateOnly today)
    {
        var route = $"{deal.OriginCityName} → {deal.DestinationCityName}";
        var headline = Display.DiscountLabel(deal.Price, deal.ListPrice);
        var until = $"{HomeText.Day(deal.LastDate, today)} tarihine kadar";
        var trips = string.Create(Display.Turkish, $"{deal.TripCount} indirimli sefer");

        return new DealCard(
            $"{deal.CompanyName}|{deal.OriginCityId}|{deal.DestinationCityId}",
            deal.OriginCityId,
            deal.CompanyName,
            route,
            headline,
            deal.Price,
            deal.ListPrice,
            until,
            trips,
            TripDateCard.SearchHref(deal.OriginCityId, deal.DestinationCityId, deal.Date),
            $"{deal.CompanyName}, {route}: {headline}, {Display.Money(deal.ListPrice)} yerine {Display.Money(deal.Price)}. "
            + $"{until} {trips}.");
    }
}

/// <summary>A chip above the deals rail: every deal, or the deals leaving one city ("İstanbul'dan").</summary>
public sealed record DealFilter(int? OriginCityId, string Label, int Count)
{
    /// <summary>Cities beside "Tümü"; the rail scrolls, so more chips would only crowd it.</summary>
    public const int MaxOrigins = 4;

    /// <summary>
    /// "Tümü" and the origins with the most deals. No chips when every deal leaves the same city: there is nothing to
    /// choose between.
    /// </summary>
    public static IReadOnlyList<DealFilter> From(IReadOnlyList<TripDealDto> deals)
    {
        var origins = deals
            .GroupBy(d => (d.OriginCityId, d.OriginCityName))
            .Select(g => new DealFilter(g.Key.OriginCityId, TurkishGrammar.Ablative(g.Key.OriginCityName), g.Count()))
            .OrderByDescending(f => f.Count)
            .ThenBy(f => f.Label, StringComparer.Create(Display.Turkish, ignoreCase: true))
            .ToList();

        return origins.Count < 2
            ? []
            : [new DealFilter(null, "Tümü", deals.Count), .. origins.Take(MaxOrigins)];
    }

    public bool Matches(TripDealDto deal) => OriginCityId is null || deal.OriginCityId == OriginCityId;
}

/// <summary>A row of "Popüler otobüs seferleri": the route, how often it runs, its lowest fare and its search.</summary>
public sealed record PopularRouteRow(
    string Key, string Route, string Meta, decimal Price, decimal? ListPrice, string Href, string AccessibleName)
{
    public static PopularRouteRow From(PopularRouteDto route)
    {
        var name = $"{route.OriginCityName} – {route.DestinationCityName}";
        // Turkish keeps the noun singular after a number: "1 firma", "3 firma".
        var meta = string.Create(Display.Turkish, $"{route.TripCount} sefer · {route.CompanyCount} firma");
        return new PopularRouteRow(
            $"{route.OriginCityId}-{route.DestinationCityId}",
            name,
            meta,
            route.LowestPrice,
            route.ListPrice,
            TripDateCard.SearchHref(route.OriginCityId, route.DestinationCityId, route.LowestPriceDate),
            $"{name} otobüs bileti: {meta}, en düşük fiyat {Display.Money(route.LowestPrice)}");
    }
}

/// <summary>A big number of the "BusTicket'ta şu an" band, with what it counts.</summary>
public sealed record StatTile(string Value, string Label)
{
    public static IReadOnlyList<StatTile> From(TripHighlightStatsDto stats) =>
    [
        new(HomeText.Count(stats.CompanyCount), "firma"),
        new(HomeText.Count(stats.CityCount), "il"),
        new(HomeText.Count(stats.RouteCount), "güzergâh"),
        new(HomeText.Count(stats.TripCount), "satışta sefer"),
    ];
}

/// <summary>A company of "Seferleri satışta olan firmalar": what it runs and its lowest fare.</summary>
public sealed record CompanyCard(string Name, string Meta, string Trips, decimal LowestPrice)
{
    public static CompanyCard From(CompanyHighlightDto company) => new(
        company.Name,
        string.Create(Display.Turkish, $"{company.RouteCount} güzergâh · {company.CityCount} il"),
        $"{HomeText.Count(company.TripCount)} sefer",
        company.LowestPrice);
}

/// <summary>Small wording rules shared by the home page's sections.</summary>
public static class HomeText
{
    /// <example>2.338</example>
    public static string Count(int value) => value.ToString("N0", Display.Turkish);

    /// <summary>"23 Aralık", with the year only when it is not this year's ("5 Ocak 2027").</summary>
    public static string Day(DateOnly day, DateOnly today) =>
        day.ToString(day.Year == today.Year ? "d MMMM" : "d MMMM yyyy", Display.Turkish);

    /// <summary>"A", "A ve B", "A, B ve C".</summary>
    public static string List(IReadOnlyList<string> items) => items.Count switch
    {
        0 => string.Empty,
        1 => items[0],
        _ => $"{string.Join(", ", items.Take(items.Count - 1))} ve {items[^1]}",
    };

    /// <summary>
    /// The closing words of the busiest cities: every province when all 81 have trips, otherwise how many do.
    /// </summary>
    public static string AndEverywhere(int cityCount) => cityCount >= 81
        ? "…ve Türkiye'nin 81 ilinin hepsine"
        : string.Create(Display.Turkish, $"…ve seferi olan {cityCount} ilin hepsine");
}
