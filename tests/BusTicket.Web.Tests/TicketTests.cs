using System.Net;
using System.Net.Http.Headers;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Api;
using BusTicket.Web.Tickets;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Tests;

public sealed class TicketActionsTests
{
    private static readonly DateTime DepartureUtc = new(2026, 12, 5, 7, 0, 0, DateTimeKind.Utc);

    private static BookingTripDto Trip(TripStatusDto status = TripStatusDto.Scheduled) =>
        new(Guid.NewGuid(), "Anadolu Turizm", "İstanbul", "Ankara", DepartureUtc, DepartureUtc.AddHours(6), status);

    private static TicketDto Ticket(
        int seat = 5, TicketStatusDto status = TicketStatusDto.Active, TicketRefundDto? refund = null, decimal price = 450m) =>
        new(Guid.NewGuid(), seat, "Ayşe Yılmaz", GenderDto.Female, price, status,
            status == TicketStatusDto.Active ? null : DepartureUtc.AddDays(-1), refund);

    private static BookingDto Booking(BookingTripDto trip, params TicketDto[] tickets) =>
        new(Guid.NewGuid(), "ABC234", BookingStatusDto.Confirmed, tickets.Sum(t => t.Price),
            DepartureUtc.AddDays(-3), DepartureUtc.AddDays(-3), trip, tickets);

    [Fact]
    public void An_active_ticket_of_a_scheduled_trip_can_be_cancelled_until_departure()
    {
        Assert.True(TicketActions.CanCancel(Trip(), Ticket(), DepartureUtc.AddMinutes(-1)));
        Assert.False(TicketActions.CanCancel(Trip(), Ticket(), DepartureUtc));
        Assert.False(TicketActions.CanCancel(Trip(TripStatusDto.Cancelled), Ticket(), DepartureUtc.AddDays(-1)));
        Assert.False(TicketActions.CanCancel(Trip(), Ticket(status: TicketStatusDto.CancelledByPassenger), DepartureUtc.AddDays(-1)));
    }

    [Theory]
    [InlineData(TicketStatusDto.Active, true)]
    [InlineData(TicketStatusDto.CancelledByPassenger, false)]
    [InlineData(TicketStatusDto.CancelledByCompany, false)]
    public void Only_active_tickets_download(TicketStatusDto status, bool expected)
    {
        Assert.Equal(expected, TicketActions.CanDownload(Ticket(status: status)));
    }

    [Fact]
    public void Refunds_show_amount_rate_and_state()
    {
        var refunded = Ticket(
            status: TicketStatusDto.CancelledByPassenger,
            refund: new TicketRefundDto(405m, 90, RefundReasonDto.PassengerCancellation, RefundStatusDto.Succeeded));

        Assert.Equal("₺405,00 (%90) · İade edildi", TicketActions.RefundText(refunded));
        Assert.Equal("İade yok", TicketActions.RefundText(Ticket(status: TicketStatusDto.CancelledByPassenger)));
        Assert.Equal("-", TicketActions.RefundText(Ticket()));
    }

    [Fact]
    public void The_confirmation_states_the_quoted_refund()
    {
        var ticket = Ticket(seat: 7);
        var quote = new RefundQuoteDto(ticket.TicketId, 450m, 50, 225m, DepartureUtc, DepartureUtc.AddHours(-6));

        Assert.Equal(
            "7 numaralı koltuktaki Ayşe Yılmaz adına kesilen bilet iptal edilecek. " +
            "Ödediğiniz ₺450,00 tutarın %50 kadarı, yani ₺225,00 kartınıza iade edilecek. Bu işlem geri alınamaz.",
            TicketActions.ConfirmationMessage(ticket, quote));
    }

    [Fact]
    public void The_confirmation_warns_when_nothing_is_refunded()
    {
        var ticket = Ticket(seat: 7);
        var quote = new RefundQuoteDto(ticket.TicketId, 450m, 0, 0m, DepartureUtc, DepartureUtc.AddHours(-1));

        Assert.Contains("ücret iade edilmeyecek", TicketActions.ConfirmationMessage(ticket, quote), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "Bilet iptal edildi. Bu iptal için ücret iadesi yok.")]
    [InlineData(RefundStatusDto.Succeeded, "Bilet iptal edildi. ₺405,00 kartınıza iade edildi.")]
    [InlineData(RefundStatusDto.Pending, "Bilet iptal edildi. İadeniz işleniyor.")]
    [InlineData(RefundStatusDto.Failed, "Bilet iptal edildi ancak iade ödeme servisinde tamamlanamadı. Lütfen bizimle iletişime geçin.")]
    public void The_outcome_message_follows_the_refund(RefundStatusDto? status, string expected)
    {
        var refund = status is { } s ? new TicketRefundDto(405m, 90, RefundReasonDto.PassengerCancellation, s) : null;
        var result = new TicketCancellationDto(Guid.NewGuid(), TicketStatusDto.CancelledByPassenger, DepartureUtc, 90, refund?.Amount ?? 0m, refund);

        Assert.Equal(expected, TicketActions.CancelledMessage(result));
    }

    [Fact]
    public void The_bookings_list_notes_cancellations()
    {
        Assert.Null(TicketActions.BookingNote(Booking(Trip(), Ticket(1), Ticket(2))));
        Assert.Equal("1 bilet iptal edildi",
            TicketActions.BookingNote(Booking(Trip(), Ticket(1), Ticket(2, TicketStatusDto.CancelledByPassenger))));
        Assert.Equal("İptal edildi",
            TicketActions.BookingNote(Booking(Trip(), Ticket(1, TicketStatusDto.CancelledByPassenger))));
        Assert.Equal("Sefer iptal edildi",
            TicketActions.BookingNote(Booking(Trip(TripStatusDto.Cancelled), Ticket(1, TicketStatusDto.CancelledByCompany))));
    }

    [Fact]
    public void Refund_states_and_rates_read_in_turkish()
    {
        Assert.Equal("İade işleniyor", Display.RefundStatus(RefundStatusDto.Pending));
        Assert.Equal("İade edildi", Display.RefundStatus(RefundStatusDto.Succeeded));
        Assert.Equal("İade yapılamadı", Display.RefundStatus(RefundStatusDto.Failed));
        Assert.Equal("%90", Display.Percent(90));
    }
}

public sealed class TicketApiTests
{
    private static readonly Guid TicketId = Guid.Parse("01936d6e-7c2a-7b4e-9f00-0123456789ab");

    private static BusTicketApi Api(RecordingHandler handler) => new(new HttpClient(handler) { BaseAddress = new Uri("https://api.test/") });

    private static HttpResponseMessage Pdf(string? fileName)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("%PDF-1.7"u8.ToArray()) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        if (fileName is not null)
        {
            response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileNameStar = fileName };
        }

        return response;
    }

    [Fact]
    public async Task Cancel_posts_without_a_body_and_reads_the_outcome()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(
            HttpStatusCode.OK,
            $$$"""{"ticketId":"{{{TicketId}}}","status":"CancelledByPassenger","cancelledAtUtc":"2026-12-02T09:00:00Z","ratePercent":90,"refundAmount":405,"refund":{"amount":405,"ratePercent":90,"reason":"PassengerCancellation","status":"Succeeded"}}"""));

        var result = await Api(handler).CancelTicketAsync(TicketId, TestContext.Current.CancellationToken);

        var sent = Assert.Single(handler.Sent);
        Assert.Equal((HttpMethod.Post, $"https://api.test/api/tickets/{TicketId}/cancel", (string?)null), (sent.Method, sent.Uri?.AbsoluteUri, sent.Body));
        Assert.Equal((TicketStatusDto.CancelledByPassenger, RefundStatusDto.Succeeded), (result.Status, result.Refund?.Status));
    }

    [Fact]
    public async Task A_refused_cancellation_surfaces_the_error_code()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"status":409,"code":"ticket_not_active"}""", System.Text.Encoding.UTF8, "application/problem+json"),
        });

        var exception = await Assert.ThrowsAsync<ApiException>(() => Api(handler).CancelTicketAsync(TicketId, TestContext.Current.CancellationToken));

        Assert.Equal(ErrorCodes.TicketNotActive, exception.Code);
    }

    [Fact]
    public async Task The_pdf_keeps_the_servers_file_name()
    {
        var handler = new RecordingHandler(_ => Pdf("bilet-ABC234-koltuk-5.pdf"));

        var file = await Api(handler).GetTicketPdfAsync(TicketId, TestContext.Current.CancellationToken);

        Assert.Equal(("bilet-ABC234-koltuk-5.pdf", "application/pdf"), (file.FileName, file.ContentType));
        Assert.Equal("%PDF-1.7"u8.ToArray(), file.Content);
        Assert.Equal($"https://api.test/api/tickets/{TicketId}/pdf", Assert.Single(handler.Sent).Uri?.AbsoluteUri);
    }

    [Fact]
    public async Task Without_a_readable_file_name_the_pdf_gets_a_default_one()
    {
        var file = await Api(new RecordingHandler(_ => Pdf(null))).GetTicketPdfAsync(TicketId, TestContext.Current.CancellationToken);

        Assert.Equal(DownloadedFile.DefaultTicketName, file.FileName);
    }
}
