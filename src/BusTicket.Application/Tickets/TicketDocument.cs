using System.Globalization;
using BusTicket.Domain.Common;

namespace BusTicket.Application.Tickets;

/// <summary>Renders a ticket as a PDF (PLAN.md §2 rule 6). Implemented in Infrastructure with QuestPDF.</summary>
public interface ITicketPdfGenerator
{
    byte[] Generate(TicketDocument ticket);
}

/// <summary>Everything printed on a ticket. Times are UTC; the generator shows them in Europe/Istanbul time.</summary>
public sealed record TicketDocument(
    string Pnr,
    Guid TicketId,
    string CompanyName,
    string OriginCityName,
    string DestinationCityName,
    DateTime DepartureUtc,
    DateTime ArrivalUtc,
    int SeatNumber,
    string PassengerName,
    Gender PassengerGender,
    decimal Price,
    DateTime PurchasedAtUtc)
{
    public string QrPayload => TicketQrPayload.Create(Pnr, TicketId, SeatNumber);
}

/// <summary>
/// The text inside a ticket's QR code: booking reference, ticket id and seat. No personal data (the name stays
/// printed on paper only). There is no scanning endpoint (out of scope, §14); the code is for reading the
/// reference quickly.
/// </summary>
public static class TicketQrPayload
{
    public const string Prefix = "BUSTICKET";

    public static string Create(string pnr, Guid ticketId, int seatNumber) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix};PNR={pnr};TICKET={ticketId:N};SEAT={seatNumber}");
}

/// <summary>A generated file for the API to return.</summary>
public sealed record TicketPdf(string FileName, byte[] Content);
