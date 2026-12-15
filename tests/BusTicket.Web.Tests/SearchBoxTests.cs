using System.Net;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Api;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

/// <summary>The search box of phase 12: city lists narrowed to the routes on sale, and the day with its calendar.</summary>
public sealed class SearchBoxTests
{
    private static readonly CityDto Ankara = new(6, "Ankara", 6);
    private static readonly CityDto Antalya = new(7, "Antalya", 7);
    private static readonly CityDto Istanbul = new(34, "İstanbul", 34);
    private static readonly CityDto Izmir = new(35, "İzmir", 35);
    private static readonly CityDto Van = new(65, "Van", 65);

    /// <summary>In the order the city cache keeps them (Turkish alphabetical).</summary>
    private static readonly IReadOnlyList<CityDto> Cities = [Ankara, Antalya, Istanbul, Izmir, Van];

    /// <summary>İstanbul → Ankara, İzmir; Ankara → İstanbul; Antalya → İstanbul. Van has no trips.</summary>
    private static RouteNetwork Network() => RouteNetwork.From(
    [
        new RouteConnectionDto(6, [34], []),
        new RouteConnectionDto(7, [34], []),
        new RouteConnectionDto(34, [6, 35], []),
    ]);

    [Fact]
    public void With_no_city_chosen_each_list_offers_the_cities_with_trips_from_or_to_them()
    {
        var network = Network();

        Assert.Equal([Ankara, Antalya, Istanbul], network.Origins(Cities, destinationCityId: null));
        Assert.Equal([Ankara, Istanbul, Izmir], network.Destinations(Cities, originCityId: null));
    }

    [Fact]
    public void A_chosen_origin_leaves_only_its_destinations()
    {
        var network = Network();

        Assert.Equal([Ankara, Izmir], network.Destinations(Cities, Istanbul.Id));
        Assert.Equal([Istanbul], network.Destinations(Cities, Antalya.Id));
        Assert.Empty(network.Destinations(Cities, Van.Id));
    }

    [Fact]
    public void A_chosen_destination_leaves_only_the_origins_with_trips_to_it()
    {
        var network = Network();

        Assert.Equal([Ankara, Antalya], network.Origins(Cities, Istanbul.Id));
        Assert.Equal([Istanbul], network.Origins(Cities, Izmir.Id));
        Assert.Empty(network.Origins(Cities, Van.Id));
    }

    [Fact]
    public void Routes_have_a_direction()
    {
        var network = Network();

        Assert.True(network.Connects(Istanbul.Id, Izmir.Id));
        Assert.False(network.Connects(Izmir.Id, Istanbul.Id));
        Assert.False(network.Connects(Istanbul.Id, Istanbul.Id));
    }

    [Fact]
    public void A_route_to_its_own_origin_is_ignored()
    {
        var network = RouteNetwork.From([new RouteConnectionDto(34, [34, 6], [])]);

        Assert.Equal([Ankara], network.Destinations(Cities, Istanbul.Id));
        Assert.Equal([Istanbul], network.Origins(Cities, destinationCityId: null));
    }

    [Theory]
    [InlineData(RouteEnd.Destination, "Van", false, "Van'dan satışta sefer yok.")]
    [InlineData(RouteEnd.Origin, "Van", false, "Van'a satışta sefer yok.")]
    [InlineData(RouteEnd.Origin, "Rize", false, "Rize'ye satışta sefer yok.")]
    [InlineData(RouteEnd.Origin, null, false, "Şu anda satışta sefer yok.")]
    [InlineData(RouteEnd.Destination, "İstanbul", true, "Yazdığınıza uyan, seferi olan bir il yok.")]
    public void An_empty_list_says_why(RouteEnd field, string? otherCity, bool hasChoices, string expected)
    {
        Assert.Equal(expected, RouteNetwork.EmptyNote(field, otherCity, hasChoices));
    }

    [Theory]
    [InlineData("Ankara", "Ankara'ya")]
    [InlineData("İstanbul", "İstanbul'a")]
    [InlineData("İzmir", "İzmir'e")]
    [InlineData("Rize", "Rize'ye")]
    [InlineData("Muş", "Muş'a")]
    [InlineData("Ağrı", "Ağrı'ya")]
    [InlineData("Elazığ", "Elazığ'a")]
    [InlineData("Düzce", "Düzce'ye")]
    [InlineData("Kilis", "Kilis'e")]
    [InlineData("Iğdır", "Iğdır'a")]
    [InlineData("Ordu", "Ordu'ya")]
    [InlineData("Bingöl", "Bingöl'e")]
    public void A_city_is_written_with_the_to_suffix_that_fits_it(string city, string expected)
    {
        Assert.Equal(expected, TurkishGrammar.Dative(city));
    }

    [Fact]
    public void The_form_starts_with_the_pages_day_unless_it_cannot_be_searched()
    {
        var today = new DateOnly(2026, 12, 8);

        Assert.Equal(today, SearchDate.Initial(null, today));
        Assert.Equal(new DateOnly(2026, 12, 20), SearchDate.Initial(new DateOnly(2026, 12, 20), today));
        Assert.Equal(today, SearchDate.Initial(new DateOnly(2026, 12, 7), today)); // passed
        Assert.Equal(SearchDate.LastDay(today), SearchDate.Initial(SearchDate.LastDay(today), today));
        Assert.Equal(today, SearchDate.Initial(SearchDate.LastDay(today).AddDays(1), today)); // beyond the calendar
    }

    [Fact]
    public void The_calendar_reaches_as_far_as_the_date_strip()
    {
        var today = new DateOnly(2026, 12, 8);

        Assert.Equal(TripDateWindow.MaxDays, SearchDate.LastDay(today).DayNumber - today.DayNumber + 1);
    }

    [Fact]
    public void A_month_is_asked_about_from_today_or_its_first_day_to_its_end()
    {
        var today = new DateOnly(2026, 12, 8);

        Assert.Equal((today, 24), SearchDate.MonthRequest(new DateOnly(2026, 12, 1), today));
        Assert.Equal((new DateOnly(2027, 2, 1), 28), SearchDate.MonthRequest(new DateOnly(2027, 2, 14), today));
        Assert.Null(SearchDate.MonthRequest(new DateOnly(2026, 11, 1), today));
    }

    [Fact]
    public void The_last_month_is_asked_about_up_to_the_calendars_last_day()
    {
        var today = new DateOnly(2026, 12, 8);
        var last = SearchDate.LastDay(today);

        Assert.Equal((new DateOnly(last.Year, last.Month, 1), last.Day), SearchDate.MonthRequest(last, today));
        Assert.Null(SearchDate.MonthRequest(last.AddMonths(1), today));
    }

    [Fact]
    public void Days_with_trips_are_marked_and_full_ones_differently()
    {
        var days = new Dictionary<DateOnly, TripDateDto>
        {
            [new DateOnly(2026, 12, 9)] = new(new DateOnly(2026, 12, 9), 3, 590m, 40),
            [new DateOnly(2026, 12, 10)] = new(new DateOnly(2026, 12, 10), 1, 650m, 0),
        };

        Assert.Equal("trip-day", SearchDate.DayClass(new DateOnly(2026, 12, 9), days));
        Assert.Equal("trip-day trip-day--full", SearchDate.DayClass(new DateOnly(2026, 12, 10), days));
        Assert.Equal(string.Empty, SearchDate.DayClass(new DateOnly(2026, 12, 11), days));
    }
}

public sealed class TurkishMudLocalizerTests
{
    [Theory]
    [InlineData("MudInput_Clear", "Temizle")]
    [InlineData("MudBaseDatePicker_NextMonth", "Sonraki ay")]
    [InlineData("MudBaseDatePicker_Open", "Takvimi aç")]
    public void Mudblazor_buttons_are_named_in_turkish(string key, string expected)
    {
        var text = new TurkishMudLocalizer()[key];

        Assert.Equal(expected, text.Value);
        Assert.False(text.ResourceNotFound);
    }

    [Fact]
    public void A_key_without_a_translation_keeps_mudblazors_text()
    {
        Assert.True(new TurkishMudLocalizer()["MudPagination_PageIndex"].ResourceNotFound);
    }
}

public sealed class RouteNetworkCacheTests
{
    private const string Answer = """[{"originCityId":34,"destinationCityIds":[6,35]}]""";

    [Fact]
    public async Task The_routes_are_asked_once_for_a_few_minutes()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, Answer));
        var time = new ManualTimeProvider();
        var cache = new RouteNetworkCache(Api(handler), time);

        var first = await cache.GetAsync();
        time.Now += RouteNetworkCache.Lifetime - TimeSpan.FromSeconds(1);
        var second = await cache.GetAsync();

        Assert.Same(first, second);
        Assert.Equal("https://api.test/api/trips/connections", Assert.Single(handler.Sent).Uri!.ToString());
        Assert.True(first.Connects(34, 35));
    }

    [Fact]
    public async Task Old_routes_are_asked_again()
    {
        var handler = new RecordingHandler(
            _ => RecordingHandler.Json(HttpStatusCode.OK, Answer),
            _ => RecordingHandler.Json(HttpStatusCode.OK, """[{"originCityId":34,"destinationCityIds":[6]}]"""));
        var time = new ManualTimeProvider();
        var cache = new RouteNetworkCache(Api(handler), time);

        Assert.True((await cache.GetAsync()).Connects(34, 35));
        time.Now += RouteNetworkCache.Lifetime;

        Assert.False((await cache.GetAsync()).Connects(34, 35)); // the trip to İzmir was cancelled meanwhile
        Assert.Equal(2, handler.Sent.Count);
    }

    [Fact]
    public async Task A_failure_is_not_kept()
    {
        var handler = new RecordingHandler(
            _ => RecordingHandler.Status(HttpStatusCode.ServiceUnavailable),
            _ => RecordingHandler.Json(HttpStatusCode.OK, Answer));
        var cache = new RouteNetworkCache(Api(handler), new ManualTimeProvider());

        await Assert.ThrowsAsync<ApiException>(() => cache.GetAsync());
        Assert.True((await cache.GetAsync()).Connects(34, 6));
        Assert.Equal(2, handler.Sent.Count);
    }

    private static BusTicketApi Api(RecordingHandler handler) => new(new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") });
}

/// <summary>Clicks on the home page's map: the first province is the origin, a second click on a choice undoes it.</summary>
public sealed class MapClickTests
{
    private const int Ankara = 6;
    private const int Istanbul = 34;
    private const int Izmir = 35;

    [Fact]
    public void The_first_province_is_the_origin_and_the_next_one_the_destination()
    {
        Assert.Equal(new RoutePick(Ankara, null), MapClick.OnProvince(null, null, Ankara));
        Assert.Equal(new RoutePick(Ankara, Istanbul), MapClick.OnProvince(Ankara, null, Istanbul));
        Assert.Equal(new RoutePick(Ankara, Izmir), MapClick.OnProvince(Ankara, Istanbul, Izmir));
    }

    [Fact]
    public void A_second_click_on_the_origin_cancels_the_whole_choice()
    {
        Assert.Equal(new RoutePick(null, null), MapClick.OnProvince(Ankara, null, Ankara));
        Assert.Equal(new RoutePick(null, null), MapClick.OnProvince(Ankara, Istanbul, Ankara));
        Assert.Equal(new RoutePick(null, null), MapClick.OnPin(Ankara, Istanbul, Ankara));
    }

    [Fact]
    public void A_second_click_on_the_destination_province_goes_back_to_all_routes()
    {
        Assert.Equal(new RoutePick(Ankara, null), MapClick.OnProvince(Ankara, Istanbul, Istanbul));
    }

    [Fact]
    public void A_destinations_pin_picks_it_and_the_chosen_ones_pin_does_nothing()
    {
        Assert.Equal(new RoutePick(Ankara, Istanbul), MapClick.OnPin(Ankara, null, Istanbul));
        Assert.Null(MapClick.OnPin(Ankara, Istanbul, Istanbul));
        Assert.Null(MapClick.OnPin(null, null, Istanbul));
    }
}
