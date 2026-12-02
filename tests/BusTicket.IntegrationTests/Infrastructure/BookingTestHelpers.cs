using System.Net;
using System.Net.Http.Json;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Bookings;
using BusTicket.Application.Contracts.Auth;
using BusTicket.Application.Contracts.Bookings;
using BusTicket.Application.Contracts.Common;
using BusTicket.Application.Contracts.Trips;
using BusTicket.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.FleetTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Infrastructure;

public sealed record PassengerSession(HttpClient Client, AuthResponse Auth);

public sealed record BookableTrip(Guid TripId, CompanyTripDto Trip, CompanyAdminSession Admin);

/// <summary>
/// Purchase helpers. Trips use a 2+1 layout: per row r, seat 3r-2 is single and 3r-1 / 3r are neighbours
/// (row 1: seat 1 single, seats 2 and 3 side by side).
/// </summary>
public static class BookingTestHelpers
{
    public const string Success = "tok_success";

    public static string NewKey() => $"key-{Guid.NewGuid():N}";

    public static PassengerRequest P(int seatNumber, GenderDto gender, string name = "Test Yolcu") => new(seatNumber, name, gender);

    public static CreateBookingRequest Request(Guid tripId, string paymentToken, params PassengerRequest[] passengers) =>
        new(tripId, passengers, paymentToken);

    public static async Task<PassengerSession> PassengerAsync(BusTicketApiFactory factory)
    {
        var auth = await RegisterAsync(factory.CreateClient());
        return new PassengerSession(factory.CreateAuthenticatedClient(auth.AccessToken), auth);
    }

    public static async Task<BookableTrip> CreateBookableTripAsync(
        BusTicketApiFactory factory, int rows = 4, decimal price = 500m, int daysAhead = 10)
    {
        var admin = await CompanyAdminAsync(factory);
        var fleet = await CreateFleetAsync(admin.Client, TwoPlusOne(rows));
        var trip = await CreateTripAsync(admin.Client, TripRequest(fleet.Bus.Id, InDays(daysAhead), "10:00", price: price));
        return new BookableTrip(trip.Id, trip, admin);
    }

    /// <param name="idempotencyKey">null for a fresh key; empty to send no header at all.</param>
    public static async Task<HttpResponseMessage> PostBookingAsync(
        HttpClient client, CreateBookingRequest request, string? idempotencyKey = null)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/api/bookings")
        {
            Content = JsonContent.Create(request, options: Json),
        };
        if (idempotencyKey != string.Empty)
        {
            message.Headers.Add("Idempotency-Key", idempotencyKey ?? NewKey());
        }

        return await client.SendAsync(message, Ct);
    }

    public static async Task<BookingDto> BuyAsync(HttpClient client, CreateBookingRequest request, string? idempotencyKey = null)
    {
        var response = await PostBookingAsync(client, request, idempotencyKey);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<BookingDto>(response);
    }

    /// <summary>Record equality compares the ticket list by reference, so tickets are compared separately.</summary>
    public static void AssertSameBooking(BookingDto expected, BookingDto actual)
    {
        var noTickets = Array.Empty<TicketDto>();
        Assert.Equal(expected with { Tickets = noTickets }, actual with { Tickets = noTickets });
        Assert.Equal(expected.Tickets, actual.Tickets);
    }

    public static async Task<T> QueryAsync<T>(BusTicketApiFactory factory, Func<AppDbContext, Task<T>> query)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public static async Task<int> SweepAsync(BusTicketApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IBookingSweeper>().SweepOnceAsync(CancellationToken.None);
    }

    public static async Task<SeatMapDto> SeatMapAsync(BusTicketApiFactory factory, Guid tripId) =>
        await GetAsync<SeatMapDto>(factory.CreateClient(), $"/api/trips/{tripId}/seats");
}
