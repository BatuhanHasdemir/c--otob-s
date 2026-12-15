using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BusTicket.Application.Abstractions;
using BusTicket.Contracts.Fleet;
using BusTicket.Contracts.Trips;
using BusTicket.Domain.Common;
using BusTicket.Domain.Trips;
using BusTicket.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;

namespace BusTicket.IntegrationTests.Infrastructure;

public sealed record TestFleet(BusTypeDto BusType, BusDto Bus);

public static class TripTestHelpers
{
    /// <summary>Same JSON settings as the API (enums as names).</summary>
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static DateOnly TodayInTurkey => TurkeyTime.ToLocalDate(DateTime.UtcNow);

    public static DateOnly InDays(int days) => TodayInTurkey.AddDays(days);

    public static async Task<TestFleet> CreateFleetAsync(HttpClient companyClient, List<SeatDto>? seats = null)
    {
        var busType = await CreateBusTypeAsync(companyClient, seats: seats ?? TwoPlusOne(3));
        var bus = await CreateBusAsync(companyClient, busType.Id);
        return new TestFleet(busType, bus);
    }

    public static SaveTripRequest TripRequest(
        Guid busId,
        DateOnly date,
        string time = "10:00",
        int origin = 34,
        int destination = 6,
        int durationMinutes = 360,
        decimal price = 750m) =>
        new(origin, destination, busId, date, time, durationMinutes, price);

    public static CreateTripsBulkRequest BulkRequest(
        Guid busId,
        DateOnly from,
        DateOnly to,
        DayOfWeek[] days,
        string time = "08:00",
        int durationMinutes = 300,
        int origin = 34,
        int destination = 35,
        decimal price = 600m) =>
        new(origin, destination, busId, time, durationMinutes, days, from, to, price);

    public static Task<HttpResponseMessage> PostTripAsync(HttpClient client, SaveTripRequest request) =>
        client.PostAsJsonAsync("/api/company/trips", request, Json, Ct);

    public static Task<HttpResponseMessage> PostBulkAsync(HttpClient client, CreateTripsBulkRequest request) =>
        client.PostAsJsonAsync("/api/company/trips/bulk", request, Json, Ct);

    public static async Task<CompanyTripDto> CreateTripAsync(HttpClient client, SaveTripRequest request)
    {
        var response = await PostTripAsync(client, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<CompanyTripDto>(response);
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json, Ct))!;

    public static async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<T>(response);
    }

    /// <summary>
    /// Test-only stand-in for a purchase (phase 4): marks a seat as taken directly in the database.
    /// </summary>
    public static async Task MarkSeatTakenAsync(
        BusTicketApiFactory factory, Guid tripId, int seatNumber, Gender gender, TripSeatStatus status = TripSeatStatus.Sold)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Gender? occupant = gender;
        var updated = await db.TripSeats
            .Where(s => s.TripId == tripId && s.SeatNumber == seatNumber)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, status).SetProperty(x => x.OccupantGender, occupant), Ct);
        Assert.Equal(1, updated);
    }

    /// <summary>
    /// Copies a trip <paramref name="count"/> times straight in the database, each copy with one free seat: enough trips
    /// to reach the connecting search's budget without thousands of requests. Set-based, in the factory's disposable
    /// SQLite database.
    /// </summary>
    public static async Task CloneTripsAsync(AppDbContext db, Guid source, int count)
    {
        if (count == 0) return;
        await db.Database.ExecuteSqlAsync($"""
            WITH RECURSIVE seq(n) AS (SELECT 1 UNION ALL SELECT n+1 FROM seq WHERE n < {count})
            INSERT INTO Trips (Id, CompanyId, BusId, OriginCityId, DestinationCityId, DepartureUtc, ArrivalUtc, Price, Status, CreatedAtUtc)
            SELECT printf('%08X', n) || substr(Id, 9), CompanyId, BusId, OriginCityId, DestinationCityId, DepartureUtc, ArrivalUtc, Price, Status, CreatedAtUtc
            FROM Trips, seq WHERE Id={source}
            """, Ct);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO TripSeats (Id, TripId, SeatNumber, Row, Column, Status, Version)
            SELECT Id, Id, 1, 1, 1, 'Available', 0 FROM Trips
            WHERE substr(Id, 9)=substr({source}, 9) AND Id <> {source}
            """, Ct);
    }

    /// <summary>Trips of a bus straight from the database (all companies, so nothing is filtered).</summary>
    public static async Task<List<Trip>> LoadTripsOfBusAsync(BusTicketApiFactory factory, Guid busId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Trips
            .IgnoreQueryFilters([QueryFilters.CompanyIsolation])
            .Include(t => t.Seats)
            .Where(t => t.BusId == busId)
            .AsNoTracking()
            .ToListAsync(Ct);
    }
}
