using System.Globalization;
using System.Net;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Map;

namespace BusTicket.Web.Tests;

/// <summary>A small made-up map (x east, y south) so the scene's numbers can be followed by hand.</summary>
internal static class TestMaps
{
    public const string Json = """
        {"source":"test","width":600,"height":200,"provinces":[
          {"id":1,"label":[40,40],"rings":[[20,20,60,20,60,60,20,60]]},
          {"id":2,"label":[230,160],"rings":[[200,140,260,140,260,180,200,180]]},
          {"id":3,"label":[140,100],"rings":[[120,80,160,80,160,120,120,120]]},
          {"id":4,"label":[560,40],"rings":[[540,20,580,20,580,60,540,60]]},
          {"id":5,"label":[70,30],"rings":[[60,20,80,20,80,40,60,40]]}]}
        """;

    /// <summary>Five provinces: 1 in the north-west, 5 right next to it, 3 in the middle, 2 in the south, 4 far east.</summary>
    public static TurkeyMapData Small() => new("test", 600, 200,
    [
        Square(1, 40, 40, 20),
        Square(2, 230, 160, 30, 20),
        Square(3, 140, 100, 20),
        Square(4, 560, 40, 20),
        new ProvinceShape(5, [70, 30], [[60, 20, 80, 20, 80, 40, 60, 40]]),
    ]);

    /// <summary>Provinces in a row along the map's middle, 150 units apart, so every label has room.</summary>
    public static TurkeyMapData Row(int count) => new("row", 150 * count, 200,
        Enumerable.Range(1, count).Select(id => Square(id, 75 + 150 * (id - 1), 100, 20)).ToList());

    private static ProvinceShape Square(int id, double x, double y, double halfWidth, double? halfHeight = null)
    {
        var h = halfHeight ?? halfWidth;
        return new ProvinceShape(id, [x, y], [[x - halfWidth, y - h, x + halfWidth, y - h, x + halfWidth, y + h, x - halfWidth, y + h]]);
    }

    public static RouteOfferDto Route(int destination, decimal price, decimal? listPrice = null) =>
        new(destination, $"Şehir {destination}", 6, 200, price, listPrice, listPrice is null ? 0 : 2);

    public static string Name(int id) => $"Şehir {id}";

    /// <summary>The points of an SVG path made of M/L commands ("M1 2L3 4Z").</summary>
    public static List<ScreenPoint> Points(string path) =>
        path.Replace("Z", "", StringComparison.Ordinal)
            .Split(['M', 'L'], StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split(' '))
            .Select(xy => new ScreenPoint(
                double.Parse(xy[0], CultureInfo.InvariantCulture), double.Parse(xy[1], CultureInfo.InvariantCulture)))
            .ToList();
}

public sealed class TiltedProjectionTests
{
    private readonly TiltedProjection _projection = new(1000, 600, 50, 1900);

    [Fact]
    public void The_map_centre_stays_where_it_is()
    {
        Assert.Equal(new ScreenPoint(500, 300), _projection.Project(500, 300));
    }

    [Fact]
    public void The_far_north_looks_shorter_and_narrower_than_the_near_south()
    {
        var (north, south) = (_projection.Project(500, 0), _projection.Project(500, 600));
        var northWidth = _projection.Project(1000, 0).X - _projection.Project(0, 0).X;
        var southWidth = _projection.Project(1000, 600).X - _projection.Project(0, 600).X;

        Assert.True(300 - north.Y < south.Y - 300);
        Assert.True(northWidth < 1000);
        Assert.True(southWidth > 1000);
        Assert.True(north.Y < 300 && south.Y > 300);
    }

    [Fact]
    public void A_point_above_the_surface_is_drawn_higher_up()
    {
        Assert.True(_projection.Project(500, 300, 10).Y < 300);
        Assert.True(_projection.Project(200, 100, 40).Y < _projection.Project(200, 100).Y);
    }

    [Fact]
    public void Circles_on_the_map_are_squashed_by_the_cosine_of_the_tilt()
    {
        Assert.Equal(Math.Cos(50 * Math.PI / 180), _projection.Squash, 12);
    }

    [Theory]
    [InlineData(-1, 1900)]
    [InlineData(90, 1900)]
    [InlineData(50, 0)]
    public void A_tilt_outside_0_to_90_degrees_or_a_camera_on_the_map_is_refused(double tilt, double distance)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TiltedProjection(1000, 600, tilt, distance));
    }
}

public sealed class MapSceneTests
{
    private readonly MapScene _scene = MapScene.Build(TestMaps.Small());

    [Fact]
    public void Every_province_becomes_one_closed_path_and_all_of_them_the_outline()
    {
        Assert.Equal([1, 2, 3, 4, 5], _scene.ProvincePaths.Keys.Order());
        Assert.All(_scene.ProvincePaths.Values, path =>
        {
            Assert.StartsWith("M", path);
            Assert.EndsWith("Z", path);
            Assert.Equal(4, TestMaps.Points(path).Count);
        });
        Assert.Equal(string.Concat(new[] { 1, 2, 3, 4, 5 }.Select(id => _scene.ProvincePaths[id])), _scene.Outline);
    }

    [Fact]
    public void Anchors_are_the_label_points_seen_through_the_projection()
    {
        Assert.Equal(_scene.Projection.Project(140, 100), _scene.Anchors[3]);
        Assert.True(_scene.Has(5));
        Assert.False(_scene.Has(6));
    }

    [Fact]
    public void The_view_box_holds_the_map_with_room_for_arcs_above_and_the_slab_below()
    {
        var points = _scene.ProvincePaths.Values.SelectMany(TestMaps.Points).ToList();
        var box = _scene.Box;

        // The paths are written to a tenth of a unit, the box is not.
        Assert.Equal(points.Min(p => p.X) - MapScene.SideRoom, box.X, 0.06);
        Assert.Equal(points.Min(p => p.Y) - MapScene.TopRoom, box.Y, 0.06);
        Assert.Equal(points.Max(p => p.X) + MapScene.SideRoom, box.X + box.Width, 0.06);
        Assert.Equal(points.Max(p => p.Y) + MapScene.Thickness + MapScene.BottomRoom, box.Y + box.Height, 0.06);
    }

    [Fact]
    public void An_arc_runs_from_one_anchor_to_the_other_and_rises_above_both()
    {
        var points = TestMaps.Points(_scene.ArcPath(1, 2));
        var (from, to) = (_scene.Anchors[1], _scene.Anchors[2]);

        Assert.Equal(29, points.Count);
        Assert.Equal(from.X, points[0].X, 0.06);
        Assert.Equal(from.Y, points[0].Y, 0.06);
        Assert.Equal(to.X, points[^1].X, 0.06);
        Assert.Equal(to.Y, points[^1].Y, 0.06);
        Assert.True(points.Min(p => p.Y) < Math.Min(from.Y, to.Y));
    }

    [Fact]
    public void Longer_routes_rise_higher_within_limits()
    {
        Assert.Equal(22, _scene.ArcHeight(1, 5)); // next door: the lowest arc
        Assert.Equal(Math.Sqrt(190 * 190 + 120 * 120) * 0.32, _scene.ArcHeight(1, 2), 9);
        Assert.Equal(140, _scene.ArcHeight(1, 4)); // across the map: the highest arc
        Assert.Equal(_scene.ArcHeight(1, 2), _scene.ArcHeight(2, 1));
    }

    [Fact]
    public void The_view_box_is_written_with_dots_whatever_the_culture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

            Assert.Equal("-12.5 -120.4 1032.4 431.1", new ViewBox(-12.5, -120.4, 1032.4, 431.1).ToString());
            Assert.DoesNotContain(",", _scene.ArcPath(1, 2));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Percent_places_a_point_across_the_view_box()
    {
        Assert.Equal((50d, 25d), new ViewBox(-100, -50, 400, 200).Percent(new ScreenPoint(100, 0)));
    }
}

public sealed class PinLayoutTests
{
    private static PinRequest Pin(int id, double x, double y = 100, double width = 40) => new(id, new ScreenPoint(x, y), width, 20);

    [Fact]
    public void A_lone_label_sits_centred_on_the_shortest_stem()
    {
        var placement = Assert.Single(PinLayout.Place([Pin(1, 100)]));

        Assert.Equal(PinLayout.Stems[0], placement.Stem);
        Assert.Equal(new LabelBox(80, 66, 120, 86), placement.Label);
        Assert.Equal(new ScreenPoint(100, 86), placement.Label!.Value.BottomCenter);
    }

    [Fact]
    public void A_crowded_label_turns_into_a_flag_to_the_right_before_climbing()
    {
        var placements = PinLayout.Place([Pin(1, 100), Pin(2, 140)]);

        Assert.Equal(PinLayout.Stems[0], placements[1].Stem);
        Assert.Equal(140 - PinLayout.FlagOverlap, placements[1].Label!.Value.Left);
    }

    [Fact]
    public void Then_a_flag_to_the_left()
    {
        var placements = PinLayout.Place([Pin(1, 100), Pin(2, 60)]);

        Assert.Equal(PinLayout.Stems[0], placements[1].Stem);
        Assert.Equal(60 + PinLayout.FlagOverlap, placements[1].Label!.Value.Right);
    }

    [Fact]
    public void Then_a_taller_stem_and_where_nothing_is_free_no_label()
    {
        var placements = PinLayout.Place([Pin(1, 100), Pin(2, 100), Pin(3, 100)]);

        Assert.Equal(58, placements[1].Stem);
        Assert.Equal(100, placements[1].Label!.Value.BottomCenter.X);
        Assert.False(placements[2].HasLabel);
        Assert.Equal(PinLayout.Stems[0], placements[2].Stem);
    }

    [Fact]
    public void Placed_labels_never_cover_each_other_and_keep_their_order()
    {
        var random = new Random(11);
        var pins = Enumerable.Range(1, 40)
            .Select(id => Pin(id, random.Next(0, 400), random.Next(100, 300), random.Next(30, 90)))
            .ToList();

        var placements = PinLayout.Place(pins);
        var labels = placements.Where(p => p.HasLabel).Select(p => p.Label!.Value).ToList();

        Assert.Equal(pins.Select(p => p.Id), placements.Select(p => p.Id));
        Assert.True(labels.Count > 10);
        for (var i = 0; i < labels.Count; i++)
        {
            for (var j = i + 1; j < labels.Count; j++)
            {
                Assert.False(labels[i].Overlaps(labels[j], PinLayout.Gap));
            }
        }
    }

    [Fact]
    public void Longer_text_needs_a_wider_label()
    {
        Assert.True(PinLayout.EstimateWidth("Kalkış Afyonkarahisar") > PinLayout.EstimateWidth("Van ₺90"));
    }
}

public sealed class RouteMapViewTests
{
    private readonly MapScene _scene = MapScene.Build(TestMaps.Small());

    private static readonly IReadOnlyList<RouteOfferDto> FromOne =
    [
        TestMaps.Route(2, 500),
        TestMaps.Route(3, 300, listPrice: 400),
        TestMaps.Route(4, 900),
        TestMaps.Route(99, 100), // not on the map
        TestMaps.Route(1, 100), // the origin itself
    ];

    [Fact]
    public void Without_an_origin_on_the_map_nothing_is_drawn()
    {
        foreach (var origin in new int?[] { null, 99 })
        {
            var view = RouteMapView.Build(_scene, origin, 2, FromOne, TestMaps.Name);

            Assert.Empty(view.Arcs);
            Assert.Empty(view.Pins);
            Assert.Equal(ProvinceState.Plain, view.StateOf(1));
        }
    }

    [Fact]
    public void With_only_an_origin_every_route_gets_an_arc_and_discounted_ones_are_drawn_last()
    {
        var view = RouteMapView.Build(_scene, 1, null, FromOne, TestMaps.Name);

        Assert.Equal([2, 4, 3], view.Arcs.Select(a => a.DestinationCityId));
        Assert.Equal([0, 1, 2], view.Arcs.Select(a => a.Order));
        Assert.Equal([false, false, true], view.Arcs.Select(a => a.IsDeal));
        Assert.All(view.Arcs, arc => Assert.True(arc.HasTrips));
        Assert.Equal(_scene.ArcPath(1, 3), view.Arcs[2].Path);
        Assert.Equal(
            [ProvinceState.Origin, ProvinceState.Reachable, ProvinceState.Deal, ProvinceState.Reachable, ProvinceState.Plain],
            new[] { 1, 2, 3, 4, 5 }.Select(view.StateOf));
    }

    [Fact]
    public void Pins_carry_the_city_and_its_lowest_fare_and_are_drawn_north_first()
    {
        var view = RouteMapView.Build(_scene, 1, null, FromOne, TestMaps.Name);

        Assert.Equal([1, 2, 3, 4], view.Pins.Select(p => p.CityId).Order());
        Assert.Equal(view.Pins.OrderBy(p => p.Anchor.Y).Select(p => p.CityId), view.Pins.Select(p => p.CityId));

        var origin = view.Pins.Single(p => p.IsOrigin);
        Assert.Equal((1, "Şehir 1", (string?)null, true), (origin.CityId, origin.CityName, origin.Price, origin.IsMajor));
        var deal = view.Pins.Single(p => p.CityId == 3);
        Assert.Equal(("₺300", true, false, true), (deal.Price, deal.IsDeal, deal.IsSelected, deal.HasTrips));
        Assert.Equal("₺500", view.Pins.Single(p => p.CityId == 2).Price);
        Assert.All(view.Pins, pin => Assert.Equal(_scene.Anchors[pin.CityId], pin.Anchor));
    }

    [Fact]
    public void With_a_destination_only_that_route_is_drawn()
    {
        var view = RouteMapView.Build(_scene, 1, 3, FromOne, TestMaps.Name);

        var arc = Assert.Single(view.Arcs);
        Assert.Equal((3, true, true), (arc.DestinationCityId, arc.IsDeal, arc.HasTrips));
        Assert.Equal([1, 3], view.Pins.Select(p => p.CityId).Order());
        var selected = view.Pins.Single(p => p.CityId == 3);
        Assert.True(selected.IsSelected && selected.IsMajor);
        Assert.Equal(
            [ProvinceState.Origin, ProvinceState.Plain, ProvinceState.Destination, ProvinceState.Plain],
            new[] { 1, 2, 3, 4 }.Select(view.StateOf));
    }

    [Fact]
    public void A_destination_without_trips_this_week_gets_a_faint_arc_and_says_so()
    {
        var view = RouteMapView.Build(_scene, 1, 5, FromOne, TestMaps.Name);

        var arc = Assert.Single(view.Arcs);
        Assert.Equal((5, false, false), (arc.DestinationCityId, arc.IsDeal, arc.HasTrips));
        var pin = view.Pins.Single(p => p.CityId == 5);
        Assert.Equal(("sefer yok", false, true), (pin.Price, pin.HasTrips, pin.IsSelected));
        Assert.Equal(ProvinceState.Destination, view.StateOf(5));
    }

    [Theory]
    [InlineData(1)] // the origin itself
    [InlineData(99)] // not on the map
    public void A_destination_that_cannot_be_drawn_is_ignored(int destination)
    {
        var view = RouteMapView.Build(_scene, 1, destination, FromOne, TestMaps.Name);

        Assert.Equal(3, view.Arcs.Count);
        Assert.DoesNotContain(view.Pins, p => p.IsSelected);
    }

    [Fact]
    public void On_narrow_screens_the_origin_and_the_first_five_destinations_keep_their_labels_deals_first()
    {
        var scene = MapScene.Build(TestMaps.Row(9));
        var routes = Enumerable.Range(2, 8)
            .Select(id => TestMaps.Route(id, 100 * id, listPrice: id == 9 ? 1000 : null))
            .ToList();

        var view = RouteMapView.Build(scene, 1, null, routes, TestMaps.Name);

        Assert.All(view.Pins, pin => Assert.NotNull(pin.Label));
        Assert.Equal([1, 2, 3, 4, 5, 9], view.Pins.Where(p => p.IsMajor).Select(p => p.CityId).Order());
        Assert.Equal(1 + RouteMapView.MajorLabels, view.Pins.Count(p => p.IsMajor));
    }

    [Fact]
    public void Every_destination_from_istanbul_in_the_demo_week_gets_a_label_on_the_real_map()
    {
        // The demo's main routes from İstanbul (DemoCatalog, without phase 12's regional lines around Marmara, whose
        // labels may give way to a dot): before labels could be flags, Eskişehir's found no place.
        var scene = MapScene.Build(RealMapTests.Load());
        var names = new Dictionary<int, string>
        {
            [34] = "İstanbul", [16] = "Bursa", [26] = "Eskişehir", [17] = "Çanakkale", [6] = "Ankara",
            [35] = "İzmir", [55] = "Samsun", [7] = "Antalya", [61] = "Trabzon",
        };
        IReadOnlyList<RouteOfferDto> routes =
        [
            TestMaps.Route(16, 320), TestMaps.Route(26, 380), TestMaps.Route(17, 480, 560), TestMaps.Route(6, 650),
            TestMaps.Route(35, 720), TestMaps.Route(55, 790, 920), TestMaps.Route(7, 890, 1050), TestMaps.Route(61, 1150),
        ];

        var view = RouteMapView.Build(scene, 34, null, routes, id => names[id]);

        Assert.Equal(9, view.Pins.Count);
        Assert.All(view.Pins, pin => Assert.True(pin.Label is not null, $"{pin.CityName} has no label"));
    }

    [Theory]
    [InlineData("İstanbul", null, true, "Kalkış İstanbul")]
    [InlineData("Ankara", "₺590", false, "Ankara ₺590")]
    [InlineData("Ankara", null, false, "Ankara")]
    public void A_label_reads_like_this(string city, string? price, bool isOrigin, string expected)
    {
        Assert.Equal(expected, RouteMapView.LabelText(city, price, isOrigin));
    }
}

public sealed class RealMapTests
{
    /// <summary>wwwroot/data/turkey.json, copied next to the tests (see the project file).</summary>
    internal static TurkeyMapData Load()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "turkey.json"));
        return System.Text.Json.JsonSerializer.Deserialize<TurkeyMapData>(json, System.Text.Json.JsonSerializerOptions.Web)!;
    }

    [Fact]
    public void The_shipped_map_has_the_81_provinces_by_plate_code()
    {
        var data = Load();

        Assert.Equal(Enumerable.Range(1, 81), data.Provinces.Select(p => p.Id).Order());
        Assert.All(data.Provinces, p =>
        {
            Assert.NotEmpty(p.Rings);
            Assert.All(p.Rings, ring => Assert.True(ring.Length >= 6 && ring.Length % 2 == 0));
            Assert.Equal(2, p.Label.Length);
        });
    }

    [Fact]
    public void Its_provinces_are_where_the_plate_codes_say()
    {
        var anchors = MapScene.Build(Load()).Anchors;

        // İstanbul (34) west of Ankara (6), west of Van (65); Trabzon (61) north of Antalya (7); İzmir (35) south of İstanbul.
        Assert.True(anchors[34].X < anchors[6].X && anchors[6].X < anchors[65].X);
        Assert.True(anchors[61].Y < anchors[7].Y);
        Assert.True(anchors[35].Y > anchors[34].Y && anchors[35].X < anchors[6].X);
    }
}

public sealed class TurkeyMapSourceTests
{
    [Fact]
    public async Task The_map_is_downloaded_once_and_its_scene_kept()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, TestMaps.Json));
        var source = new TurkeyMapSource(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/app/") });

        var first = await source.GetSceneAsync();
        var second = await source.GetSceneAsync();

        Assert.Same(first, second);
        Assert.Equal("http://localhost/app/data/turkey.json", Assert.Single(handler.Sent).Uri!.ToString());
        Assert.Equal(5, first.ProvincePaths.Count);
    }

    [Fact]
    public async Task A_failed_download_is_tried_again_next_time()
    {
        var handler = new RecordingHandler(
            _ => RecordingHandler.Status(HttpStatusCode.ServiceUnavailable),
            _ => RecordingHandler.Json(HttpStatusCode.OK, TestMaps.Json));
        var source = new TurkeyMapSource(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

        await Assert.ThrowsAsync<HttpRequestException>(() => source.GetSceneAsync());
        var scene = await source.GetSceneAsync();

        Assert.Equal(2, handler.Sent.Count);
        Assert.True(scene.Has(4));
    }
}
