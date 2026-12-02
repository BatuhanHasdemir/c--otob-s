using System.Globalization;
using BusTicket.Application.Tickets;
using BusTicket.Domain.Common;
using Net.Codecrete.QrCodeGenerator;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BusTicket.Infrastructure.Tickets;

/// <summary>
/// Ticket PDF with QuestPDF (QuestPDF Community License, selected in <see cref="UseCommunityLicense"/>) and a QR
/// code from Net.Codecrete.QrCodeGenerator (MIT) drawn as SVG. Text is Turkish, times are Europe/Istanbul.
/// The bundled Lato font covers Turkish letters; system fonts are not used, so output is the same everywhere.
/// </summary>
public sealed class QuestPdfTicketGenerator : ITicketPdfGenerator
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly string Primary = "#0B5CAD";

    /// <summary>Called once at startup (DI registration). Decided in phase 6, see docs/phase-6.md.</summary>
    public static void UseCommunityLicense() => QuestPDF.Settings.License = LicenseType.Community;

    public byte[] Generate(TicketDocument ticket)
    {
        var qrSvg = QrCode.EncodeText(ticket.QrPayload, QrCode.Ecc.Medium).ToSvgString(2);

        return Document
            .Create(document => document.Page(page =>
            {
                page.Size(PageSizes.A5.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(style => style.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Element(header => Header(header, ticket));
                page.Content().PaddingVertical(12).Element(content => Body(content, ticket, qrSvg));
                page.Footer().Element(footer => Footer(footer, ticket));
            }))
            .WithMetadata(new DocumentMetadata
            {
                Title = $"BusTicket bileti {ticket.Pnr} - koltuk {ticket.SeatNumber}",
                Author = "BusTicket",
                Subject = "Otobüs bileti",
                Language = "tr-TR",
                CreationDate = DateTimeOffset.UtcNow,
            })
            .GeneratePdf();
    }

    private static void Header(IContainer container, TicketDocument ticket) =>
        container.Background(Primary).Padding(12).Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text("BusTicket").FontSize(18).Bold().FontColor(Colors.White);
                column.Item().Text("Otobüs bileti").FontSize(10).FontColor(Colors.White);
            });
            row.ConstantItem(150).AlignRight().Column(column =>
            {
                column.Item().AlignRight().Text("PNR").FontSize(9).FontColor(Colors.White);
                column.Item().AlignRight().Text(ticket.Pnr).FontSize(20).Bold().LetterSpacing(0.1f).FontColor(Colors.White);
            });
        });

    private static void Body(IContainer container, TicketDocument ticket, string qrSvg) =>
        container.Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Spacing(8);
                column.Item().Text($"{ticket.OriginCityName} – {ticket.DestinationCityName}").FontSize(20).Bold();
                column.Item().Text(ticket.CompanyName).FontSize(12).FontColor(Colors.Grey.Darken2);
                column.Item().PaddingTop(4).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.RelativeColumn();
                        columns.RelativeColumn();
                    });

                    Field(table.Cell(), "Kalkış", LocalDateTime(ticket.DepartureUtc));
                    Field(table.Cell(), "Varış", LocalDateTime(ticket.ArrivalUtc));
                    Field(table.Cell(), "Yolcu", ticket.PassengerName);
                    Field(table.Cell(), "Koltuk", ticket.SeatNumber.ToString(Turkish));
                    Field(table.Cell(), "Cinsiyet", ticket.PassengerGender == Gender.Female ? "Kadın" : "Erkek");
                    Field(table.Cell(), "Ücret", Money(ticket.Price));
                });
            });

            row.ConstantItem(140).PaddingLeft(16).Column(column =>
            {
                column.Item().Width(124).Height(124).Svg(qrSvg);
                column.Item().AlignCenter().Text($"PNR {ticket.Pnr}").FontSize(9).FontColor(Colors.Grey.Darken1);
            });
        });

    private static void Field(IContainer cell, string label, string value) =>
        cell.PaddingBottom(8).Column(column =>
        {
            column.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Darken1);
            column.Item().Text(value).FontSize(12).SemiBold();
        });

    private static void Footer(IContainer container, TicketDocument ticket) =>
        container.BorderTop(1).BorderColor(Colors.Grey.Lighten2).PaddingTop(6).Column(column =>
        {
            column.Item().Text(text =>
            {
                text.Span("Bilet no: ").FontColor(Colors.Grey.Darken1);
                text.Span(ticket.TicketId.ToString("D", CultureInfo.InvariantCulture)).FontSize(8);
                text.Span("   Satın alma: ").FontColor(Colors.Grey.Darken1);
                text.Span(LocalDateTime(ticket.PurchasedAtUtc)).FontSize(8);
            });
            column.Item().Text("Saatler Türkiye saatidir. Kalkıştan önce bileti Biletlerim sayfasından iptal edebilirsiniz.")
                .FontSize(8).FontColor(Colors.Grey.Darken1);
        });

    private static string LocalDateTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TurkeyTime.Zone)
            .ToString("d MMMM yyyy dddd, HH:mm", Turkish);

    // "TL" instead of the lira sign: it renders with any font.
    private static string Money(decimal amount) => amount.ToString("N2", Turkish) + " TL";
}
