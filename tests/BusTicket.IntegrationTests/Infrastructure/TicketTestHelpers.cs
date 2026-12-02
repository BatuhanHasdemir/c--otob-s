using BusTicket.Contracts.Bookings;
using static BusTicket.IntegrationTests.Infrastructure.AuthTestHelpers;
using static BusTicket.IntegrationTests.Infrastructure.TripTestHelpers;

namespace BusTicket.IntegrationTests.Infrastructure;

/// <summary>Ticket cancellation, refund quote, PDF and trip cancellation calls (phase 6).</summary>
public static class TicketTestHelpers
{
    public static Task<HttpResponseMessage> PostCancelTicketAsync(HttpClient client, Guid ticketId) =>
        client.PostAsync($"/api/tickets/{ticketId}/cancel", content: null, Ct);

    public static async Task<TicketCancellationDto> CancelTicketAsync(HttpClient client, Guid ticketId)
    {
        var response = await PostCancelTicketAsync(client, ticketId);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<TicketCancellationDto>(response);
    }

    public static Task<HttpResponseMessage> GetQuoteAsync(HttpClient client, Guid ticketId) =>
        client.GetAsync($"/api/tickets/{ticketId}/refund-quote", Ct);

    public static Task<HttpResponseMessage> GetPdfAsync(HttpClient client, Guid ticketId) =>
        client.GetAsync($"/api/tickets/{ticketId}/pdf", Ct);

    public static Task<HttpResponseMessage> PostCancelTripAsync(HttpClient companyClient, Guid tripId) =>
        companyClient.PostAsync($"/api/company/trips/{tripId}/cancel", content: null, Ct);

    public static async Task<TripCancellationDto> CancelTripAsync(HttpClient companyClient, Guid tripId)
    {
        var response = await PostCancelTripAsync(companyClient, tripId);
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<TripCancellationDto>(response);
    }

    public static Task<BookingDto> GetBookingAsync(HttpClient client, string pnr) =>
        GetAsync<BookingDto>(client, $"/api/bookings/{pnr}");

    public static TicketDto Seat(this BookingDto booking, int seatNumber) => booking.Tickets.Single(t => t.SeatNumber == seatNumber);

    /// <summary>Moves the test clock so that <paramref name="timeLeft"/> remains until the departure; undo with Reset.</summary>
    public static void TravelTo(this TestClock clock, DateTime departureUtc, TimeSpan timeLeft) =>
        clock.Advance(departureUtc - timeLeft - clock.UtcNow);
}
