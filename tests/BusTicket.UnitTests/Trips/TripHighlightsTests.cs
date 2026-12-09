using BusTicket.Application.Trips;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;

namespace BusTicket.UnitTests.Trips;

/// <summary>
/// The rules of the home page's highlights (phase 15), on hand-made rows: which deal a company and route shows, how
/// routes, cities and companies are ranked and what each row reports. The endpoint test checks which trips count.
/// </summary>
public sealed class TripHighlightsTests
{
    private const int Istanbul = 34;
    private const int Ankara = 6;
    private const int Izmir = 35;
    private const int Kilis = 79;
    private const int Osmaniye = 80;

    private static readonly Guid Anadolu = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid Ege = Guid.Parse("00000000-0000-0000-0000-00000000000b");

    private static readonly DateOnly Day1 = new(2027, 1, 4);
    private static readonly DateOnly Day2 = Day1.AddDays(1);
    private static readonly DateOnly Day3 = Day1.AddDays(2);

    private static readonly Dictionary<Guid, string> CompanyNames = new()
    {
        [Anadolu] = "Anadolu Ekspres",
        [Ege] = "Ege Yıldızı Turizm",
    };

    private static readonly Dictionary<int, string> CityNames = new()
    {
        [Istanbul] = "İstanbul",
        [Ankara] = "Ankara",
        [Izmir] = "İzmir",
        [Kilis] = "Kilis",
        [Osmaniye] = "Osmaniye",
    };

    [Fact]
    public void Each_company_and_route_shows_one_deal_with_its_best_saving()
    {
        var highlights = TripHighlights.Build(
        [
            Trip(Anadolu, Istanbul, Ankara, Day1, "08:00", 600m, 750m), // 20 %
            Trip(Anadolu, Istanbul, Ankara, Day2, "08:00", 600m), // not discounted
            Trip(Anadolu, Istanbul, Ankara, Day3, "08:00", 600m, 700m), // 14 %
            Trip(Ege, Istanbul, Ankara, Day2, "10:00", 550m, 600m), // 8 %
            Trip(Ege, Ankara, Istanbul, Day1, "09:00", 300m, 400m), // 25 %
            Trip(Anadolu, Istanbul, Izmir, Day1, "09:00", 1_000m),
        ]);

        Assert.Equal(
            [
                new TripDealDto("Ege Yıldızı Turizm", Ankara, "Ankara", Istanbul, "İstanbul", 300m, 400m, 1, Day1, Day1),
                new TripDealDto("Anadolu Ekspres", Istanbul, "İstanbul", Ankara, "Ankara", 600m, 750m, 2, Day1, Day3),
                new TripDealDto("Ege Yıldızı Turizm", Istanbul, "İstanbul", Ankara, "Ankara", 550m, 600m, 1, Day2, Day2),
            ],
            highlights.Deals);
    }

    [Fact]
    public void Deals_compare_the_saving_as_a_share_of_the_price_then_the_fare()
    {
        var highlights = TripHighlights.Build(
        [
            Trip(Anadolu, Istanbul, Ankara, Day1, "08:00", 900m, 1_000m), // ₺100 off, 10 %
            Trip(Anadolu, Istanbul, Izmir, Day1, "09:00", 240m, 300m), // ₺60 off, 20 %
            Trip(Ege, Ankara, Izmir, Day1, "10:00", 270m, 300m), // 10 %, cheaper than ₺900
        ]);

        Assert.Equal([240m, 270m, 900m], highlights.Deals.Select(d => d.Price));
    }

    [Fact]
    public void A_deal_on_a_late_night_trip_belongs_to_the_turkish_day_it_leaves_on()
    {
        // 01:30 in Turkey on day 2 is 22:30 UTC on day 1.
        var highlights = TripHighlights.Build([Trip(Anadolu, Istanbul, Ankara, Day2, "01:30", 500m, 600m)]);

        var deal = Assert.Single(highlights.Deals);
        Assert.Equal((Day2, Day2), (deal.Date, deal.LastDate));
        Assert.Equal(Day1, DateOnly.FromDateTime(TurkeyTime.ToUtc(Day2, new TimeOnly(1, 30))));
    }

    [Fact]
    public void Deals_are_capped()
    {
        var trips = Enumerable.Range(1, 30)
            .Select(destination => Trip(Anadolu, Istanbul, destination == Istanbul ? 81 : destination, Day1, "08:00", 100m, 100m + destination))
            .ToList();

        Assert.Equal(ContractLimits.HighlightDeals, TripHighlights.Build(trips).Deals.Count);
    }

    [Fact]
    public void Popular_routes_put_the_most_trips_first_then_the_route_between_busier_cities()
    {
        var highlights = TripHighlights.Build(
        [
            Trip(Anadolu, Istanbul, Ankara, Day1, "08:00", 450m),
            Trip(Ege, Istanbul, Ankara, Day2, "08:00", 400m, 450m),
            Trip(Anadolu, Istanbul, Ankara, Day3, "08:00", 400m),
            Trip(Anadolu, Istanbul, Izmir, Day1, "09:00", 300m), // İstanbul 5 + İzmir 1
            Trip(Ege, Ankara, Istanbul, Day1, "09:00", 500m), // Ankara 4 + İstanbul 5
            Trip(Anadolu, Osmaniye, Kilis, Day1, "09:00", 100m), // the cheapest, between quiet cities
        ]);

        Assert.Equal(
            [
                new PopularRouteDto(Istanbul, "İstanbul", Ankara, "Ankara", 3, 2, 400m, 450m, Day2),
                new PopularRouteDto(Ankara, "Ankara", Istanbul, "İstanbul", 1, 1, 500m, null, Day1),
                new PopularRouteDto(Istanbul, "İstanbul", Izmir, "İzmir", 1, 1, 300m, null, Day1),
                new PopularRouteDto(Osmaniye, "Osmaniye", Kilis, "Kilis", 1, 1, 100m, null, Day1),
            ],
            highlights.PopularRoutes);
    }

    [Fact]
    public void Busiest_cities_count_their_departures_and_destinations()
    {
        var highlights = TripHighlights.Build(
        [
            Trip(Anadolu, Istanbul, Ankara, Day1, "08:00", 450m),
            Trip(Anadolu, Istanbul, Ankara, Day2, "08:00", 450m),
            Trip(Ege, Izmir, Ankara, Day1, "08:00", 450m),
            Trip(Ege, Izmir, Istanbul, Day1, "12:00", 450m),
            Trip(Ege, Ankara, Istanbul, Day1, "09:00", 500m),
        ]);

        Assert.Equal(
            [
                new BusyCityDto(Izmir, "İzmir", 2, 2),
                new BusyCityDto(Istanbul, "İstanbul", 2, 1),
                new BusyCityDto(Ankara, "Ankara", 1, 1),
            ],
            highlights.BusiestCities);
    }

    [Fact]
    public void Companies_sum_up_their_trips_routes_and_cities()
    {
        var highlights = TripHighlights.Build(
        [
            Trip(Anadolu, Istanbul, Ankara, Day1, "08:00", 450m),
            Trip(Anadolu, Ankara, Istanbul, Day1, "18:00", 420m, 480m),
            Trip(Anadolu, Ankara, Izmir, Day2, "08:00", 520m),
            Trip(Ege, Izmir, Istanbul, Day1, "12:00", 390m),
        ]);

        Assert.Equal(
            [
                new CompanyHighlightDto("Anadolu Ekspres", 3, 3, 3, 420m),
                new CompanyHighlightDto("Ege Yıldızı Turizm", 1, 1, 2, 390m),
            ],
            highlights.Companies);
    }

    [Fact]
    public void Each_destination_shows_its_cheapest_trip_and_where_it_leaves_from()
    {
        var highlights = TripHighlights.Build(
        [
            Trip(Anadolu, Istanbul, Ankara, Day1, "08:00", 450m),
            Trip(Ege, Izmir, Ankara, Day2, "08:00", 380m, 420m),
            Trip(Anadolu, Izmir, Ankara, Day3, "08:00", 380m), // the same fare, later
            Trip(Ege, Ankara, Istanbul, Day1, "09:00", 500m),
        ]);

        Assert.Equal(
            [
                new DestinationHighlightDto(Ankara, "Ankara", 2, 380m, 420m, Izmir, "İzmir", Day2),
                new DestinationHighlightDto(Istanbul, "İstanbul", 1, 500m, null, Ankara, "Ankara", Day1),
            ],
            highlights.Destinations);
    }

    [Fact]
    public void Stats_count_companies_cities_routes_and_trips()
    {
        var highlights = TripHighlights.Build(
        [
            Trip(Anadolu, Istanbul, Ankara, Day1, "08:00", 450m),
            Trip(Anadolu, Istanbul, Ankara, Day2, "08:00", 400m, 450m),
            Trip(Ege, Ankara, Istanbul, Day1, "09:00", 500m),
            Trip(Ege, Izmir, Kilis, Day1, "09:00", 700m, 800m),
        ]);

        Assert.Equal(new TripHighlightStatsDto(2, 4, 3, 4, 2), highlights.Stats);
    }

    [Fact]
    public void Nothing_on_sale_gives_empty_highlights()
    {
        var highlights = TripHighlights.Build([]);

        Assert.Equal(new TripHighlightStatsDto(0, 0, 0, 0, 0), highlights.Stats);
        Assert.Empty(highlights.Deals);
        Assert.Empty(highlights.PopularRoutes);
        Assert.Empty(highlights.BusiestCities);
        Assert.Empty(highlights.Companies);
        Assert.Empty(highlights.Destinations);
    }

    private static HighlightTrip Trip(
        Guid company, int origin, int destination, DateOnly day, string time, decimal price, decimal? listPrice = null) =>
        new(
            company,
            CompanyNames[company],
            origin,
            CityNames.GetValueOrDefault(origin, $"İl {origin}"),
            destination,
            CityNames.GetValueOrDefault(destination, $"İl {destination}"),
            TurkeyTime.ToUtc(day, TimeOnly.Parse(time, System.Globalization.CultureInfo.InvariantCulture)),
            price,
            listPrice);
}
