using BusTicket.Application.Auth;
using BusTicket.Domain.Common;
using BusTicket.Domain.Companies;
using BusTicket.Domain.Fleet;
using BusTicket.Domain.Trips;

namespace BusTicket.Infrastructure.Persistence.Seed;

public sealed record DemoAccount(string Email, string FullName, string Role, Guid? CompanyId);

public sealed record DemoPassenger(int SeatNumber, string FullName, Gender Gender);

public sealed record DemoBooking(string Email, Trip Trip, IReadOnlyList<DemoPassenger> Passengers);

/// <summary>
/// The demo data set used by docs/demo.md (PLAN.md Faz 8). Everything is built with the domain factories,
/// so the data obeys the same rules (seat layout, plate format, schedule) as data entered through the API.
/// Times are relative to "now": trips run every day from tomorrow for <see cref="Days"/> days.
/// Company names and e-mail addresses are fictional (example.com is reserved for examples).
/// </summary>
public sealed class DemoCatalog
{
    public const int Days = 14;

    public const string AnadoluAdminEmail = "firma.yonetici@example.com";
    public const string EgeAdminEmail = "ege.yonetici@example.com";
    public const string KaradenizAdminEmail = "karadeniz.yonetici@example.com";
    public const string OccupancyPassengerEmail = "doluluk.yolcusu@example.com";
    public const string PassengerEmail = "yolcu@example.com";

    private const int Antalya = 7;
    private const int Ankara = 6;
    private const int Bursa = 16;
    private const int Canakkale = 17;
    private const int Eskisehir = 26;
    private const int Istanbul = 34;
    private const int Izmir = 35;
    private const int Samsun = 55;
    private const int Trabzon = 61;

    private static readonly DayOfWeek[] EveryDay = Enum.GetValues<DayOfWeek>();

    private readonly DateTime _nowUtc;
    private readonly DateOnly _firstDay;

    private DemoCatalog(DateTime nowUtc)
    {
        _nowUtc = nowUtc;
        _firstDay = TurkeyTime.ToLocalDate(nowUtc).AddDays(1);
    }

    public List<Company> Companies { get; } = [];

    public List<BusType> BusTypes { get; } = [];

    public List<Bus> Buses { get; } = [];

    public List<Trip> Trips { get; } = [];

    public List<DemoAccount> Accounts { get; } = [];

    public List<DemoBooking> Bookings { get; } = [];

    public static DemoCatalog Build(DateTime nowUtc)
    {
        var catalog = new DemoCatalog(nowUtc);
        catalog.AddAnadoluEkspres();
        catalog.AddEgeYildizi();
        catalog.AddKaradenizHatlari();
        return catalog;
    }

    /// <summary>2+1 layout: a single seat in column 1, the aisle in column 2, a pair in columns 3-4 (2-3, 5-6, ...).</summary>
    public static IReadOnlyList<SeatDefinition> TwoPlusOne(int rows) =>
        Enumerable.Range(1, rows)
            .SelectMany(row => new SeatDefinition[]
            {
                new(3 * row - 2, row, 1, null),
                new(3 * row - 1, row, 3, 3 * row),
                new(3 * row, row, 4, 3 * row - 1),
            })
            .ToList();

    /// <summary>2+2 layout: pairs in columns 1-2 and 4-5, the aisle in column 3 (1-2, 3-4, 5-6, ...).</summary>
    public static IReadOnlyList<SeatDefinition> TwoPlusTwo(int rows) =>
        Enumerable.Range(1, rows)
            .SelectMany(row => new SeatDefinition[]
            {
                new(4 * row - 3, row, 1, 4 * row - 2),
                new(4 * row - 2, row, 2, 4 * row - 3),
                new(4 * row - 1, row, 4, 4 * row),
                new(4 * row, row, 5, 4 * row - 1),
            })
            .ToList();

    /// <summary>
    /// The company of docs/demo.md: Ankara ⇄ İstanbul with a 2+1 bus, and three seats taken on tomorrow's
    /// 08:30 trip (2 woman, 6 and 7 men) so the adjacent-seat rule is visible on the seat map. Its night trip to
    /// İstanbul and its İstanbul → Antalya trip are discounted (phase 11), so the home page's map has both colours.
    /// </summary>
    private void AddAnadoluEkspres()
    {
        var company = AddCompany("Anadolu Ekspres", AnadoluAdminEmail, "Demo Firma Yöneticisi");
        var suite = AddBusType(company, "2+1 Suit", TwoPlusOne(rows: 10));
        var bus1 = AddBus(company, "06 ABC 101", suite);
        var bus2 = AddBus(company, "06 ABC 102", suite);
        var bus3 = AddBus(company, "06 ABC 103", suite);
        var bus4 = AddBus(company, "06 ABC 104", suite);
        var bus5 = AddBus(company, "06 ABC 105", suite);

        var morning = AddDailyTrips(bus1, suite, Ankara, Istanbul, new TimeOnly(8, 30), 330, 650m);
        AddDailyTrips(bus1, suite, Istanbul, Ankara, new TimeOnly(16, 0), 330, 650m);
        AddDailyTrips(bus2, suite, Ankara, Istanbul, new TimeOnly(23, 0), 330, 590m, listPrice: 650m);
        AddDailyTrips(bus3, suite, Istanbul, Antalya, new TimeOnly(21, 30), 720, 890m, listPrice: 1_050m);
        AddDailyTrips(bus4, suite, Istanbul, Eskisehir, new TimeOnly(9, 0), 210, 380m);
        AddDailyTrips(bus5, suite, Ankara, Antalya, new TimeOnly(22, 0), 480, 690m);

        Accounts.Add(new DemoAccount(OccupancyPassengerEmail, "Doluluk Yolcusu", Roles.Passenger, null));
        Bookings.Add(new DemoBooking(OccupancyPassengerEmail, morning[0],
        [
            new DemoPassenger(2, "Ayşe Yılmaz", Gender.Female),
            new DemoPassenger(6, "Mehmet Demir", Gender.Male),
            new DemoPassenger(7, "Ali Kaya", Gender.Male),
        ]));
    }

    /// <summary>
    /// A 2+2 company on İzmir and Marmara routes (İstanbul → Çanakkale discounted); the sample passenger has a
    /// booking with it.
    /// </summary>
    private void AddEgeYildizi()
    {
        var company = AddCompany("Ege Yıldızı Turizm", EgeAdminEmail, "Ege Yıldızı Yöneticisi");
        var standard = AddBusType(company, "2+2 Standart", TwoPlusTwo(rows: 10));
        var bus1 = AddBus(company, "35 EGE 201", standard);
        var bus2 = AddBus(company, "35 EGE 202", standard);
        var bus3 = AddBus(company, "35 EGE 203", standard);
        var bus4 = AddBus(company, "35 EGE 204", standard);

        var toIstanbul = AddDailyTrips(bus1, standard, Izmir, Istanbul, new TimeOnly(9, 30), 480, 720m);
        AddDailyTrips(bus1, standard, Istanbul, Izmir, new TimeOnly(22, 0), 480, 720m);
        AddDailyTrips(bus2, standard, Izmir, Ankara, new TimeOnly(10, 0), 540, 680m);
        AddDailyTrips(bus2, standard, Ankara, Izmir, new TimeOnly(22, 30), 540, 680m);
        AddDailyTrips(bus3, standard, Istanbul, Bursa, new TimeOnly(10, 0), 150, 320m);
        AddDailyTrips(bus4, standard, Istanbul, Canakkale, new TimeOnly(8, 0), 330, 480m, listPrice: 560m);

        Accounts.Add(new DemoAccount(PassengerEmail, "Demo Yolcu", Roles.Passenger, null));
        Bookings.Add(new DemoBooking(PassengerEmail, toIstanbul[2],
        [
            new DemoPassenger(5, "Zeynep Arslan", Gender.Female),
            new DemoPassenger(6, "Elif Arslan", Gender.Female),
        ]));
    }

    /// <summary>
    /// A company with both templates. Its 12:00 Ankara → İstanbul trip makes the search list trips of two
    /// companies side by side (and the route's price list two rows); İstanbul → Samsun is discounted.
    /// </summary>
    private void AddKaradenizHatlari()
    {
        var company = AddCompany("Karadeniz Hatları", KaradenizAdminEmail, "Karadeniz Hatları Yöneticisi");
        var comfort = AddBusType(company, "2+1 Konfor", TwoPlusOne(rows: 13));
        var economy = AddBusType(company, "2+2 Ekonomi", TwoPlusTwo(rows: 11));
        var bus1 = AddBus(company, "61 KRD 301", comfort);
        var bus2 = AddBus(company, "61 KRD 302", comfort);
        var bus3 = AddBus(company, "06 KRD 303", economy);
        var bus4 = AddBus(company, "61 KRD 304", comfort);
        var bus5 = AddBus(company, "55 KRD 305", economy);
        var bus6 = AddBus(company, "06 KRD 306", economy);

        var toTrabzon = AddDailyTrips(bus1, comfort, Ankara, Trabzon, new TimeOnly(21, 0), 720, 850m);
        AddDailyTrips(bus2, comfort, Trabzon, Ankara, new TimeOnly(20, 0), 720, 850m);
        AddDailyTrips(bus3, economy, Ankara, Istanbul, new TimeOnly(12, 0), 330, 540m);
        AddDailyTrips(bus4, comfort, Istanbul, Trabzon, new TimeOnly(18, 0), 1_080, 1_150m);
        AddDailyTrips(bus5, economy, Istanbul, Samsun, new TimeOnly(21, 0), 720, 790m, listPrice: 920m);
        AddDailyTrips(bus6, economy, Ankara, Samsun, new TimeOnly(9, 0), 420, 560m);

        Bookings.Add(new DemoBooking(PassengerEmail, toTrabzon[4], [new DemoPassenger(1, "Demo Yolcu", Gender.Male)]));
    }

    private Company AddCompany(string name, string adminEmail, string adminName)
    {
        var company = Company.Create(name);
        Companies.Add(company);
        Accounts.Add(new DemoAccount(adminEmail, adminName, Roles.CompanyAdmin, company.Id));
        return company;
    }

    private BusType AddBusType(Company company, string name, IReadOnlyList<SeatDefinition> seats)
    {
        var busType = BusType.Create(company.Id, name, seats);
        BusTypes.Add(busType);
        return busType;
    }

    private Bus AddBus(Company company, string plateNumber, BusType busType)
    {
        var bus = Bus.Create(company.Id, plateNumber, busType);
        Buses.Add(bus);
        return bus;
    }

    /// <returns>The trips in date order: index 0 is tomorrow.</returns>
    private List<Trip> AddDailyTrips(
        Bus bus,
        BusType busType,
        int origin,
        int destination,
        TimeOnly departure,
        int durationMinutes,
        decimal price,
        decimal? listPrice = null)
    {
        var schedule = new RecurringSchedule(_firstDay, _firstDay.AddDays(Days - 1), EveryDay, departure, durationMinutes);
        var trips = TripSchedule.Generate(schedule, TurkeyTime.Zone, _nowUtc)
            .Select(slot => Trip.Schedule(bus.CompanyId, bus, busType, origin, destination, slot, price, _nowUtc, listPrice))
            .ToList();
        Trips.AddRange(trips);
        return trips;
    }
}
