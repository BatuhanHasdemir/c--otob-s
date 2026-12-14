using System.ComponentModel.DataAnnotations;
using System.Globalization;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Trips;
using BusTicket.Web.Ui;

namespace BusTicket.Web.Management;

/// <summary>
/// What a single trip and a bulk schedule share. Times are entered in Europe/Istanbul; the server converts them to
/// UTC and checks every rule again (bus availability, past dates, limits).
/// </summary>
public abstract class TripFormBase : IValidatableObject
{
    [Required(ErrorMessage = "Kalkış şehrini seçin.")]
    public CityDto? Origin { get; set; }

    [Required(ErrorMessage = "Varış şehrini seçin.")]
    public CityDto? Destination { get; set; }

    [Required(ErrorMessage = "Otobüs seçin.")]
    public Guid? BusId { get; set; }

    [Required(ErrorMessage = "Kalkış saatini girin.")]
    public TimeSpan? DepartureTime { get; set; }

    [Range(0, TripRequestFormats.MaxDurationMinutes / 60, ErrorMessage = "Saat {1}-{2} arasında olmalı.")]
    public int DurationHours { get; set; } = 5;

    [Range(0, 59, ErrorMessage = "Dakika {1}-{2} arasında olmalı.")]
    public int DurationMinutes { get; set; }

    [Required(ErrorMessage = "Fiyatı girin.")]
    [Range(typeof(decimal), "0.01", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "Fiyat 0,01 ile 100.000 TL arasında olmalı.")]
    public decimal? Price { get; set; }

    /// <summary>Optional undiscounted price: when set the trip is shown as discounted, this price struck through.</summary>
    [Range(typeof(decimal), "0.01", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "İndirimsiz fiyat 0,01 ile 100.000 TL arasında olmalı.")]
    public decimal? ListPrice { get; set; }

    public int TotalDurationMinutes => DurationHours * 60 + DurationMinutes;

    /// <summary>"HH:mm", as the API expects.</summary>
    public string LocalDepartureTime => DepartureTime is { } time
        ? new TimeOnly(time.Hours, time.Minutes).ToString("HH:mm", CultureInfo.InvariantCulture)
        : string.Empty;

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Origin is not null && Destination is not null && Origin.Id == Destination.Id)
        {
            yield return new ValidationResult("Kalkış ve varış şehri aynı olamaz.", [nameof(Destination)]);
        }

        if (TotalDurationMinutes is < TripRequestFormats.MinDurationMinutes or > TripRequestFormats.MaxDurationMinutes)
        {
            yield return new ValidationResult(
                $"Yolculuk süresi {TripRequestFormats.MinDurationMinutes} dakika ile {TripRequestFormats.MaxDurationMinutes / 60} saat arasında olmalı.",
                [nameof(DurationHours)]);
        }

        if (Price is { } price && ListPrice is { } list && list <= price)
        {
            yield return new ValidationResult("İndirimsiz fiyat, satış fiyatından yüksek olmalı.", [nameof(ListPrice)]);
        }
    }
}

public sealed class TripForm : TripFormBase
{
    [Required(ErrorMessage = "Kalkış tarihini seçin.")]
    public DateTime? DepartureDate { get; set; }

    /// <summary>The form of an existing trip: its departure in Turkey time and its duration.</summary>
    public static TripForm FromTrip(CompanyTripDto trip, IReadOnlyList<CityDto> cities)
    {
        var departure = Display.ToTurkeyTime(trip.DepartureUtc);
        var minutes = (int)Math.Round((trip.ArrivalUtc - trip.DepartureUtc).TotalMinutes);
        return new TripForm
        {
            Origin = cities.FirstOrDefault(c => c.Id == trip.OriginCityId),
            Destination = cities.FirstOrDefault(c => c.Id == trip.DestinationCityId),
            BusId = trip.BusId,
            DepartureDate = departure.Date,
            DepartureTime = new TimeSpan(departure.Hour, departure.Minute, 0),
            DurationHours = minutes / 60,
            DurationMinutes = minutes % 60,
            Price = trip.Price,
            ListPrice = trip.ListPrice,
        };
    }

    public SaveTripRequest ToRequest() => new(
        Origin?.Id,
        Destination?.Id,
        BusId,
        DepartureDate is { } date ? DateOnly.FromDateTime(date) : null,
        LocalDepartureTime,
        TotalDurationMinutes,
        Price,
        ListPrice);
}

/// <summary>PLAN.md §5.5: the same trip on the chosen weekdays between two days; all or nothing on the server.</summary>
public sealed class BulkTripForm : TripFormBase
{
    /// <summary>Monday first, as in Turkey.</summary>
    public static IReadOnlyList<DayOfWeek> WeekDays { get; } =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
        DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    [Required(ErrorMessage = "Başlangıç tarihini seçin.")]
    public DateTime? DateFrom { get; set; }

    [Required(ErrorMessage = "Bitiş tarihini seçin.")]
    public DateTime? DateTo { get; set; }

    public HashSet<DayOfWeek> Days { get; } = [.. WeekDays];

    public static string DayName(DayOfWeek day) => Display.Turkish.DateTimeFormat.GetDayName(day);

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var result in base.Validate(validationContext))
        {
            yield return result;
        }

        if (Days.Count == 0)
        {
            yield return new ValidationResult("En az bir gün seçin.", [nameof(Days)]);
        }

        if (DateFrom is { } from && DateTo is { } to && to.Date < from.Date)
        {
            yield return new ValidationResult("Bitiş tarihi başlangıç tarihinden önce olamaz.", [nameof(DateTo)]);
        }
    }

    /// <summary>The days the schedule would create a trip on (the server decides; this is for the preview).</summary>
    public int MatchingDayCount()
    {
        if (DateFrom is not { } from || DateTo is not { } to || to.Date < from.Date)
        {
            return 0;
        }

        var count = 0;
        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            if (Days.Contains(day.DayOfWeek))
            {
                count++;
            }
        }

        return count;
    }

    public CreateTripsBulkRequest ToRequest() => new(
        Origin?.Id,
        Destination?.Id,
        BusId,
        LocalDepartureTime,
        TotalDurationMinutes,
        WeekDays.Where(Days.Contains).ToList(),
        DateFrom is { } from ? DateOnly.FromDateTime(from) : null,
        DateTo is { } to ? DateOnly.FromDateTime(to) : null,
        Price,
        ListPrice);
}

/// <summary>What the trip list offers for a trip. The server enforces the same rules (PLAN.md §5.4, §5.5).</summary>
public static class CompanyTripRules
{
    public static bool HasDeparted(CompanyTripDto trip, DateTime nowUtc) => trip.DepartureUtc <= nowUtc;

    /// <summary>Editing or deleting is only possible before the first sale.</summary>
    public static bool CanEditOrDelete(CompanyTripDto trip, DateTime nowUtc) =>
        trip.Status == TripStatusDto.Scheduled && trip.TakenSeatCount == 0 && !HasDeparted(trip, nowUtc);

    public static bool CanCancel(CompanyTripDto trip, DateTime nowUtc) =>
        trip.Status == TripStatusDto.Scheduled && !HasDeparted(trip, nowUtc);

    public static string Route(CompanyTripDto trip) => $"{trip.OriginCityName} → {trip.DestinationCityName}";

    public static string Status(CompanyTripDto trip, DateTime nowUtc) => trip.Status switch
    {
        TripStatusDto.Cancelled => "İptal edildi",
        _ when HasDeparted(trip, nowUtc) => "Kalktı",
        _ => "Planlandı",
    };

    public static string CancelConfirmation(CompanyTripDto trip) =>
        $"{Route(trip)}, {Display.DateAndTime(trip.DepartureUtc)} seferi iptal edilecek. "
        + (trip.TakenSeatCount > 0
            ? $"Satılmış {trip.TakenSeatCount} biletin tamamı iptal edilir ve ücretleri tam olarak iade edilir. "
            : "Bu sefere satılmış bilet yok. ")
        + "Bu işlem geri alınamaz.";

    public static string CancelledMessage(TripCancellationDto result) =>
        result.CancelledTicketCount == 0
            ? "Sefer iptal edildi."
            : $"Sefer iptal edildi. {result.CancelledTicketCount} bilet iptal edildi, {Display.Money(result.SucceededRefundAmount)} iade edildi."
              + (result.RefundedAmount != result.SucceededRefundAmount
                  ? $" Toplam iade talimatı {Display.Money(result.RefundedAmount)}." : string.Empty)
              + (result.PendingRefundCount > 0 ? $" {result.PendingRefundCount} iade bekliyor." : string.Empty)
              + (result.FailedRefundCount > 0 ? $" {result.FailedRefundCount} iade yapılamadı; kayıtlardan takip edin." : string.Empty);
}
