using System.Globalization;
using BusTicket.Contracts.Audit;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Management;

/// <summary>
/// Names the viewer already has loaded, so ids in audit values read as names: cities, and (where the viewer may
/// list them) buses, bus types and companies. Anything not found is shown as a short id.
/// </summary>
public sealed record AuditLookup(IReadOnlyDictionary<int, string> Cities, IReadOnlyDictionary<Guid, string> Names)
{
    public static AuditLookup None { get; } = new(new Dictionary<int, string>(), new Dictionary<Guid, string>());
}

public enum AuditTone
{
    Created,
    Updated,
    Deleted,
    Security,
}

/// <summary>
/// Turkish text for audit records. The API sends fixed English names (<see cref="AuditNames"/>, property and enum
/// names) and invariant values; this maps them for display, like <c>ErrorMessages</c> does for error codes.
/// </summary>
public static class AuditText
{
    private static readonly Dictionary<string, string> Entities = new(StringComparer.Ordinal)
    {
        [AuditNames.Company] = "Firma",
        [AuditNames.BusType] = "Otobüs tipi",
        [AuditNames.Bus] = "Otobüs",
        [AuditNames.Trip] = "Sefer",
        [AuditNames.Booking] = "Rezervasyon",
        [AuditNames.Ticket] = "Bilet",
        [AuditNames.Refund] = "İade",
        [AuditNames.User] = "Kullanıcı",
    };

    private static readonly Dictionary<string, string> Actions = new(StringComparer.Ordinal)
    {
        [AuditNames.Created] = "Oluşturuldu",
        [AuditNames.Updated] = "Güncellendi",
        [AuditNames.Deleted] = "Silindi",
        [AuditNames.RefreshTokenReuseDetected] = "Oturum anahtarı yeniden kullanıldı",
        [AuditNames.AccountLockedOut] = "Hesap kilitlendi",
    };

    private static readonly Dictionary<string, string> Properties = new(StringComparer.Ordinal)
    {
        ["Name"] = "Ad",
        ["IsActive"] = "Durum",
        ["PlateNumber"] = "Plaka",
        ["BusTypeId"] = "Otobüs tipi",
        ["BusId"] = "Otobüs",
        ["OriginCityId"] = "Kalkış",
        ["DestinationCityId"] = "Varış",
        ["DepartureUtc"] = "Kalkış zamanı",
        ["ArrivalUtc"] = "Varış zamanı",
        ["Price"] = "Fiyat",
        ["ListPrice"] = "İndirimsiz fiyat",
        ["Status"] = "Durum",
        ["Pnr"] = "PNR",
        ["TripId"] = "Sefer",
        ["TotalAmount"] = "Toplam tutar",
        ["ConfirmedAtUtc"] = "Onay zamanı",
        ["FailureCode"] = "Hata kodu",
        ["BookingId"] = "Rezervasyon",
        ["SeatNumber"] = "Koltuk",
        ["CancelledAtUtc"] = "İptal zamanı",
        ["PaymentId"] = "Ödeme",
        ["TicketId"] = "Bilet",
        ["Amount"] = "Tutar",
        ["RatePercent"] = "İade oranı",
        ["Reason"] = "Neden",
        ["CompanyId"] = "Firma",
        [AuditNames.SeatCountProperty] = "Koltuk sayısı",
        [AuditNames.SeatLayoutProperty] = "Koltuk düzeni",
        [AuditNames.RoleProperty] = "Rol",
    };

    private static readonly Dictionary<string, string> Statuses = new(StringComparer.Ordinal)
    {
        // Trip
        ["Trip.Scheduled"] = "Planlandı",
        ["Trip.Cancelled"] = "İptal edildi",

        // Booking
        ["Booking.PendingPayment"] = "Ödeme bekleniyor",
        ["Booking.Confirmed"] = "Onaylandı",
        ["Booking.Failed"] = "Başarısız",

        // Ticket
        ["Ticket.Active"] = "Geçerli",
        ["Ticket.CancelledByPassenger"] = "Yolcu iptal etti",
        ["Ticket.CancelledByCompany"] = "Firma iptal etti",

        // Refund
        ["Refund.Pending"] = "İşleniyor",
        ["Refund.Succeeded"] = "İade edildi",
        ["Refund.Failed"] = "İade yapılamadı",
    };

    private static readonly Dictionary<string, string> Reasons = new(StringComparer.Ordinal)
    {
        ["PassengerCancellation"] = "Yolcu iptali",
        ["TripCancellation"] = "Sefer iptali",
        ["Compensation"] = "Tamamlanamayan satın alma",
    };

    private static readonly Dictionary<string, string> Roles = new(StringComparer.Ordinal)
    {
        ["Passenger"] = "Yolcu",
        ["CompanyAdmin"] = "Firma yöneticisi",
        ["PlatformAdmin"] = "Platform yöneticisi",
    };

    /// <summary>The entities offered by the filter, in the order the server lists them.</summary>
    public static IReadOnlyList<string> FilterEntities => AuditNames.Entities;

    public static string Entity(string entity) => Entities.GetValueOrDefault(entity, entity);

    public static string Action(string action) => Actions.GetValueOrDefault(action, action);

    public static AuditTone Tone(string action) => action switch
    {
        AuditNames.Created => AuditTone.Created,
        AuditNames.Deleted => AuditTone.Deleted,
        AuditNames.Updated => AuditTone.Updated,
        _ => AuditTone.Security,
    };

    public static string Property(string property) => Properties.GetValueOrDefault(property, property);

    /// <summary>Who acted, e.g. "Firma yöneticisi"; <c>Detail</c> is their email or (platform only) a short id.</summary>
    public static (string Kind, string? Detail) Actor(AuditActorDto actor)
    {
        var kind = actor.Kind switch
        {
            AuditActorKindDto.System => "Sistem",
            AuditActorKindDto.Anonymous => "Oturum açılmamış istek",
            AuditActorKindDto.Passenger => "Yolcu",
            AuditActorKindDto.CompanyAdmin => "Firma yöneticisi",
            AuditActorKindDto.PlatformAdmin => "Platform yöneticisi",
            _ => "Bilinmeyen kullanıcı",
        };

        return (kind, actor.Email ?? (actor.UserId is { } id ? ShortId(id.ToString()) : null));
    }

    /// <summary>The record the entry is about: its label (name, plate, route, PNR, email) or a short id.</summary>
    public static string Subject(AuditLogDto log)
    {
        var label = log.EntityLabel ?? ShortId(log.EntityId);
        return log.EntityTimeUtc is { } time ? $"{label}, {Display.DateAndTime(time)}" : label;
    }

    /// <summary>A stored value as the viewer reads it: names for ids, Turkish dates, money, statuses.</summary>
    public static string Value(string entity, string property, string? raw, AuditLookup lookup)
    {
        if (raw is null)
        {
            return "—";
        }

        switch (property)
        {
            case "IsActive":
                return raw == "true" ? "Aktif" : raw == "false" ? "Pasif" : raw;
            case "Status":
                return Statuses.GetValueOrDefault($"{entity}.{raw}", raw);
            case "Reason":
                return Reasons.GetValueOrDefault(raw, raw);
            case AuditNames.RoleProperty:
                return Roles.GetValueOrDefault(raw, raw);
            case "Price" or "ListPrice" or "TotalAmount" or "Amount":
                return decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
                    ? Display.Money(amount)
                    : raw;
            case "RatePercent":
                return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rate)
                    ? Display.Percent(rate)
                    : raw;
            case AuditNames.SeatLayoutProperty:
                return LayoutSummary(raw) ?? raw;
            case "OriginCityId" or "DestinationCityId":
                return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var cityId)
                       && lookup.Cities.TryGetValue(cityId, out var city)
                    ? city
                    : raw;
            case "BusId" or "BusTypeId" or "CompanyId" or "TripId" or "BookingId" or "TicketId" or "PaymentId":
                return Guid.TryParse(raw, out var id) && lookup.Names.TryGetValue(id, out var name) ? name : ShortId(raw);
        }

        if (property.EndsWith("Utc", StringComparison.Ordinal)
            && DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var time))
        {
            return Display.DateAndTime(time);
        }

        return raw;
    }

    /// <summary>
    /// A bus type's recorded layout ("1:1.1 2:1.3-3 3:1.4-2": seat:row.column, then -neighbour) in a few words,
    /// e.g. "10 sıra, 5 sütun, 20 çift". Null when the text is not in that form.
    /// </summary>
    public static string? LayoutSummary(string layout)
    {
        int rows = 0, columns = 0, paired = 0;
        foreach (var part in layout.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var seat = part.Split(':', '.', '-');
            if (seat.Length is not (3 or 4)
                || !int.TryParse(seat[1], NumberStyles.None, CultureInfo.InvariantCulture, out var row)
                || !int.TryParse(seat[2], NumberStyles.None, CultureInfo.InvariantCulture, out var column))
            {
                return null;
            }

            rows = Math.Max(rows, row);
            columns = Math.Max(columns, column);
            paired += seat.Length == 4 ? 1 : 0;
        }

        return rows == 0 ? null : $"{rows} sıra, {columns} sütun, {paired / 2} çift";
    }

    /// <summary>The last block of a GUID, enough to tell records apart on screen.</summary>
    public static string ShortId(string id) =>
        // Ids are version 7 GUIDs: they start with a timestamp, so records made close together share their first
        // characters. The last ones are random and tell them apart.
        Guid.TryParse(id, out var guid) ? $"#{guid.ToString("N")[^8..]}" : id;
}
