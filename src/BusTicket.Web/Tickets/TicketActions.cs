using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tickets;

/// <summary>
/// What the passenger may do with a ticket and how the outcome is worded (PLAN.md §5.3). These checks only
/// decide which buttons are shown; the API applies the rules again and has the last word. Refund amounts are
/// never computed here: the confirmation shows the server's quote, so the policy lives in one place.
/// </summary>
public static class TicketActions
{
    public static bool CanCancel(BookingTripDto trip, TicketDto ticket, DateTime nowUtc) =>
        ticket.Status == TicketStatusDto.Active && trip.Status == TripStatusDto.Scheduled && nowUtc < trip.DepartureUtc;

    public static bool CanDownload(TicketDto ticket) => ticket.Status == TicketStatusDto.Active;

    /// <example>₺405,00 (%90) · İade edildi</example>
    public static string RefundText(TicketDto ticket) => ticket switch
    {
        { Refund: { } refund } =>
            $"{Display.Money(refund.Amount)} ({Display.Percent(refund.RatePercent)}) · {Display.RefundStatus(refund.Status)}",
        { Status: TicketStatusDto.Active } => "-",
        _ => "İade yok",
    };

    public static string ConfirmationMessage(TicketDto ticket, RefundQuoteDto quote)
    {
        var what = $"{ticket.SeatNumber} numaralı koltuktaki {ticket.PassengerName} adına kesilen bilet iptal edilecek.";
        var refund = quote.RefundAmount > 0
            ? $"Ödediğiniz {Display.Money(quote.Price)} tutarın {Display.Percent(quote.RatePercent)} kadarı, " +
              $"yani {Display.Money(quote.RefundAmount)} kartınıza iade edilecek."
            : "Kalkışa az kaldığı için ücret iade edilmeyecek.";
        return $"{what} {refund} Bu işlem geri alınamaz.";
    }

    public static string CancelledMessage(TicketCancellationDto result) => result.Refund switch
    {
        null => "Bilet iptal edildi. Bu iptal için ücret iadesi yok.",
        { Status: RefundStatusDto.Succeeded } refund => $"Bilet iptal edildi. {Display.Money(refund.Amount)} kartınıza iade edildi.",
        { Status: RefundStatusDto.Failed } => "Bilet iptal edildi ancak iade ödeme servisinde tamamlanamadı. Lütfen bizimle iletişime geçin.",
        _ => "Bilet iptal edildi. İadeniz işleniyor.",
    };

    /// <summary>A short note for the bookings list, or null while every ticket is still valid.</summary>
    public static string? BookingNote(BookingDto booking)
    {
        if (booking.Trip.Status == TripStatusDto.Cancelled)
        {
            return "Sefer iptal edildi";
        }

        var cancelled = booking.Tickets.Count(t => t.Status != TicketStatusDto.Active);
        return cancelled == 0 ? null
            : cancelled == booking.Tickets.Count ? "İptal edildi"
            : $"{cancelled} bilet iptal edildi";
    }
}
