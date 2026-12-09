using System.Net;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Api;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

/// <summary>The words and links of the home page's sections below the search (phase 15).</summary>
public sealed class HomeHighlightsTests
{
    private const int Ankara = 6;
    private const int Istanbul = 34;
    private const int Izmir = 35;
    private const int Nevsehir = 50;

    private static readonly DateOnly Today = new(2026, 12, 9);

    [Fact]
    public void A_deal_card_says_what_is_saved_until_when_and_opens_the_best_day()
    {
        var card = DealCard.From(Deal(Ankara, "Ankara", Istanbul, "İstanbul", 600m, 750m, new(2026, 12, 20), new(2026, 12, 23), 2), Today);

        Assert.Equal("Ankara → İstanbul", card.Route);
        Assert.Equal("%20 indirim", card.Headline);
        Assert.Equal("23 Aralık tarihine kadar", card.Until);
        Assert.Equal("2 indirimli sefer", card.Trips);
        Assert.Equal("seferler?kalkis=6&varis=34&tarih=2026-12-20", card.Href);
        Assert.Contains("₺750,00 yerine ₺600,00", card.AccessibleName);
        Assert.Equal(Ankara, card.OriginCityId);
    }

    [Fact]
    public void A_deal_running_into_next_year_says_the_year()
    {
        var card = DealCard.From(Deal(Ankara, "Ankara", Istanbul, "İstanbul", 600m, 700m, new(2026, 12, 30), new(2027, 1, 5), 3), Today);

        Assert.Equal("5 Ocak 2027 tarihine kadar", card.Until);
    }

    [Fact]
    public void Deal_chips_are_all_then_the_origins_with_the_most_deals()
    {
        TripDealDto[] deals =
        [
            Deal(Istanbul, "İstanbul", Ankara, "Ankara"),
            Deal(Ankara, "Ankara", Istanbul, "İstanbul"),
            Deal(Istanbul, "İstanbul", Izmir, "İzmir"),
            Deal(Izmir, "İzmir", Ankara, "Ankara"),
            Deal(Ankara, "Ankara", Izmir, "İzmir"),
            Deal(Istanbul, "İstanbul", Nevsehir, "Nevşehir"),
        ];

        var filters = DealFilter.From(deals);

        Assert.Equal(
            ["Tümü 6", "İstanbul'dan 3", "Ankara'dan 2", "İzmir'den 1"],
            filters.Select(f => $"{f.Label} {f.Count}"));
        Assert.All(deals, d => Assert.True(filters[0].Matches(d)));
        Assert.Equal(3, deals.Count(filters[1].Matches));
    }

    [Fact]
    public void Deal_chips_stop_at_a_few_origins_and_are_left_out_for_one()
    {
        var many = Enumerable.Range(1, 7).Select(id => Deal(id, $"İl {id}", Istanbul, "İstanbul")).ToList();
        var single = new[] { Deal(Ankara, "Ankara", Istanbul, "İstanbul"), Deal(Ankara, "Ankara", Izmir, "İzmir") };

        Assert.Equal(DealFilter.MaxOrigins + 1, DealFilter.From(many).Count);
        Assert.Empty(DealFilter.From(single));
    }

    [Fact]
    public void A_popular_route_row_counts_trips_and_companies_and_opens_its_cheapest_day()
    {
        var row = PopularRouteRow.From(new PopularRouteDto(Ankara, "Ankara", Istanbul, "İstanbul", 12, 3, 450m, 500m, new(2026, 12, 11)));

        Assert.Equal("Ankara – İstanbul", row.Route);
        Assert.Equal("12 sefer · 3 firma", row.Meta);
        Assert.Equal("seferler?kalkis=6&varis=34&tarih=2026-12-11", row.Href);
        Assert.Equal("Ankara – İstanbul otobüs bileti: 12 sefer · 3 firma, en düşük fiyat ₺450,00", row.AccessibleName);
    }

    [Fact]
    public void Numbers_and_lists_are_written_the_Turkish_way()
    {
        var tiles = StatTile.From(new TripHighlightStatsDto(3, 81, 412, 2338, 140));

        Assert.Equal(["3 firma", "81 il", "412 güzergâh", "2.338 satışta sefer"], tiles.Select(t => $"{t.Value} {t.Label}"));
        Assert.Equal(string.Empty, HomeText.List([]));
        Assert.Equal("A", HomeText.List(["A"]));
        Assert.Equal("A ve B", HomeText.List(["A", "B"]));
        Assert.Equal("A, B ve C", HomeText.List(["A", "B", "C"]));
        Assert.Equal("…ve Türkiye'nin 81 ilinin hepsine", HomeText.AndEverywhere(81));
        Assert.Equal("…ve seferi olan 40 ilin hepsine", HomeText.AndEverywhere(40));
    }

    [Fact]
    public void A_company_card_says_what_it_runs()
    {
        var card = CompanyCard.From(new CompanyHighlightDto("Anadolu Turizm", 1204, 38, 21, 390m));

        Assert.Equal("38 güzergâh · 21 il", card.Meta);
        Assert.Equal("1.204 sefer", card.Trips);
    }

    [Fact]
    public void A_travel_idea_offers_the_cheapest_trip_there_or_says_there_is_none()
    {
        var kapadokya = TravelIdeas.All.Single(i => i.CityId == Nevsehir);
        DestinationHighlightDto[] destinations =
        [
            new(Nevsehir, "Nevşehir", 4, 499.90m, null, Ankara, "Ankara", new(2026, 12, 12)),
        ];

        var offer = TravelOffer.For(kapadokya, destinations, Today);
        var none = TravelOffer.For(kapadokya, [], Today);

        Assert.Equal("Ankara'dan ₺499,90", offer.Offer);
        Assert.Equal("En uygun sefer 12 Aralık", offer.Caption);
        Assert.Equal(new RoutePick(Ankara, Nevsehir), offer.Route);
        Assert.Equal("Şu an satışta sefer yok", none.Offer);
        Assert.Null(none.Route);
    }

    [Fact]
    public void The_travel_ideas_are_four_provinces_with_a_credited_photo()
    {
        Assert.Equal(4, TravelIdeas.All.Count);
        Assert.Equal(4, TravelIdeas.All.Select(i => i.CityId).Distinct().Count());
        Assert.All(TravelIdeas.All, idea =>
        {
            Assert.InRange(idea.CityId, 1, 81);
            Assert.StartsWith("media/ideas/", idea.Image);
            Assert.EndsWith(".jpg", idea.Image);
            Assert.False(string.IsNullOrWhiteSpace(idea.ImageAlt));
            Assert.False(string.IsNullOrWhiteSpace(idea.Credit));
        });
    }

    [Theory]
    [InlineData("mavi yolculuk")]
    [InlineData("tekne turu")]
    [InlineData("feribot")]
    [InlineData("gemi")]
    [InlineData("uçak")]
    public void Travel_ideas_promise_no_journey_but_the_bus(string other)
    {
        Assert.All(TravelIdeas.All, idea =>
        {
            Assert.DoesNotContain(other, idea.Title, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(other, idea.Text, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public void The_refund_answer_reads_the_schedule_longest_notice_first()
    {
        RefundTierDto[] tiers = [new(2, 50), new(12, 90)];

        Assert.Equal(
            "kalkışa en az 12 saat varsa %90, en az 2 saat varsa %50 iade alırsınız; daha az kaldıysa iade yapılmaz",
            HomeFaq.RefundTiers(tiers));
        Assert.Equal(
            "kalkışa en az 1,5 saat varsa %75, en az 30 dakika varsa %25 iade alırsınız; daha az kaldıysa iade yapılmaz",
            HomeFaq.RefundTiers([new(1.5, 75), new(0.5, 25)]));
    }

    [Fact]
    public void The_questions_quote_the_companies_and_refund_rates_when_they_are_known()
    {
        var known = HomeFaq.Items(["Anadolu Turizm", "Ege Yolu"], new RefundPolicyDto([new(12, 90), new(2, 50)]));
        var unknown = HomeFaq.Items(null, null);

        Assert.Equal(known.Count, known.Select(i => i.Id).Distinct().Count());
        Assert.Contains("Şu an Anadolu Turizm ve Ege Yolu seferlerini", Answer(known, "firmalar"));
        Assert.Contains("en az 12 saat varsa %90", Answer(known, "iptal-iade"));
        Assert.Contains($"en çok {ContractLimits.MaxPassengersPerBooking} koltuk", Answer(known, "satin-alma"));
        Assert.DoesNotContain("Şu an", Answer(unknown, "firmalar"));
        Assert.Contains("İade oranı kalkışa kalan süreye göre değişir.", Answer(unknown, "iptal-iade"));
        Assert.Contains("gerçek ödeme alınmaz", Answer(unknown, "odeme"));
    }

    private static string Answer(IReadOnlyList<FaqItem> items, string id) => items.Single(i => i.Id == id).Answer;

    private static TripDealDto Deal(
        int originId, string origin, int destinationId, string destination,
        decimal price = 500m, decimal listPrice = 600m, DateOnly? date = null, DateOnly? lastDate = null, int tripCount = 1) =>
        new("Anadolu Turizm", originId, origin, destinationId, destination, price, listPrice, tripCount,
            date ?? new(2026, 12, 15), lastDate ?? date ?? new(2026, 12, 15));
}

public sealed class HighlightsCacheTests
{
    private const string Answer = """
        {"stats":{"companyCount":2,"cityCount":3,"routeCount":2,"tripCount":5,"discountedTripCount":1},
         "deals":[],"popularRoutes":[],"busiestCities":[],"companies":[],"destinations":[]}
        """;

    [Fact]
    public async Task The_highlights_are_asked_once_for_a_few_minutes()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, Answer));
        var time = new ManualTimeProvider();
        var cache = new HighlightsCache(Api(handler), time);

        var first = await cache.GetAsync();
        time.Now += HighlightsCache.Lifetime - TimeSpan.FromSeconds(1);
        var second = await cache.GetAsync();

        Assert.Same(first, second);
        Assert.Equal(5, first.Stats.TripCount);
        Assert.Equal("https://api.test/api/trips/highlights", Assert.Single(handler.Sent).Uri!.ToString());
    }

    [Fact]
    public async Task Old_highlights_are_asked_again_and_a_failure_is_not_kept()
    {
        var handler = new RecordingHandler(
            _ => RecordingHandler.Status(HttpStatusCode.ServiceUnavailable),
            _ => RecordingHandler.Json(HttpStatusCode.OK, Answer),
            _ => RecordingHandler.Json(HttpStatusCode.OK, Answer));
        var time = new ManualTimeProvider();
        var cache = new HighlightsCache(Api(handler), time);

        await Assert.ThrowsAsync<ApiException>(() => cache.GetAsync());
        await cache.GetAsync();
        time.Now += HighlightsCache.Lifetime;
        await cache.GetAsync();

        Assert.Equal(3, handler.Sent.Count);
    }

    private static BusTicketApi Api(RecordingHandler handler) => new(new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") });
}
