using System.Globalization;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;

namespace BusTicket.Web.Ui;

/// <summary>
/// How values are shown: the API speaks UTC and decimal TRY, the user reads Europe/Istanbul time and Turkish
/// formatting (PLAN.md §4), whatever the browser's own language and time zone are.
/// </summary>
public static class Display
{
    public static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public static DateTime ToTurkeyTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Istanbul);

    public static DateOnly TodayInTurkey(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(ToTurkeyTime(timeProvider.GetUtcNow().UtcDateTime));

    /// <example>14:30</example>
    public static string Time(DateTime utc) => ToTurkeyTime(utc).ToString("HH:mm", Turkish);

    /// <example>5 Aralık 2026 Cumartesi</example>
    public static string Day(DateOnly day) => day.ToString("d MMMM yyyy dddd", Turkish);

    /// <example>5 Aralık 2026 Cumartesi</example>
    public static string Day(DateTime utc) => Day(DateOnly.FromDateTime(ToTurkeyTime(utc)));

    /// <example>5 Aralık 2026 14:30</example>
    public static string DateAndTime(DateTime utc) => ToTurkeyTime(utc).ToString("d MMMM yyyy HH:mm", Turkish);

    /// <summary>For lists: the weekday, day and month in short and the time.</summary>
    /// <example>Çar 10 Ara 09:30</example>
    public static string ShortDayAndTime(DateTime utc) => ToTurkeyTime(utc).ToString("ddd d MMM HH:mm", Turkish);

    /// <summary>The Europe/Istanbul day of a UTC time.</summary>
    public static DateOnly TurkeyDay(DateTime utc) => DateOnly.FromDateTime(ToTurkeyTime(utc));

    /// <summary>A range of days, the month written once when both ends share it.</summary>
    /// <example>8–14 Aralık; 29 Aralık – 4 Ocak; 29 Aralık 2026 – 4 Ocak 2027 across a new year</example>
    public static string DayRange(DateOnly from, DateOnly to) =>
        from.Year != to.Year ? $"{from.ToString("d MMMM yyyy", Turkish)} – {to.ToString("d MMMM yyyy", Turkish)}"
        : from.Month != to.Month ? $"{from.ToString("d MMMM", Turkish)} – {to.ToString("d MMMM", Turkish)}"
        : $"{from.Day}–{to.ToString("d MMMM", Turkish)}";

    /// <example>₺1.234,50</example>
    public static string Money(decimal amount) => amount.ToString("C2", Turkish);

    /// <summary>For tight places: kuruş only when there are any.</summary>
    /// <example>₺650, ₺1.300, ₺499,90</example>
    public static string MoneyShort(decimal amount) => amount.ToString(amount % 1 == 0 ? "C0" : "C2", Turkish);

    /// <example>%90</example>
    public static string Percent(int rate) => string.Create(Turkish, $"%{rate}");

    /// <summary>
    /// The saving of a discounted fare in whole percent, rounded down so it is never overstated; 0 when the
    /// undiscounted price is missing or not higher.
    /// </summary>
    public static int DiscountPercent(decimal price, decimal? listPrice) =>
        listPrice is { } list && list > price ? (int)decimal.Floor((list - price) * 100 / list) : 0;

    /// <example>%9 indirim; "İndirimli" when the saving is under one percent</example>
    public static string DiscountLabel(decimal price, decimal listPrice) =>
        DiscountPercent(price, listPrice) is > 0 and var percent ? $"{Percent(percent)} indirim" : "İndirimli";

    /// <example>5 sa 30 dk</example>
    public static string Duration(DateTime departureUtc, DateTime arrivalUtc)
    {
        var duration = arrivalUtc - departureUtc;
        var hours = (int)duration.TotalHours;
        return duration.Minutes == 0 ? $"{hours} sa" : hours == 0 ? $"{duration.Minutes} dk" : $"{hours} sa {duration.Minutes} dk";
    }

    /// <summary>Calendar days between departure and arrival in Turkey time: an overnight trip arrives 1 day later.</summary>
    public static int DaysLater(DateTime departureUtc, DateTime arrivalUtc) =>
        DateOnly.FromDateTime(ToTurkeyTime(arrivalUtc)).DayNumber - DateOnly.FromDateTime(ToTurkeyTime(departureUtc)).DayNumber;

    /// <summary>A quarter of the seats or fewer counts as "few left" (the results list marks it in orange).</summary>
    public static bool FewSeatsLeft(int available, int total) => available > 0 && available * 4 <= total;

    /// <example>"12 boş koltuk", "Son 3 koltuk", "Boş koltuk yok"</example>
    public static string SeatsLeft(int available, int total) =>
        available <= 0 ? "Boş koltuk yok"
        : FewSeatsLeft(available, total) ? string.Create(Turkish, $"Son {available} koltuk")
        : string.Create(Turkish, $"{available} boş koltuk");

    /// <summary>
    /// Search key that ignores case and Turkish letters, so "istanbul", "ISTANBUL" and "İstanbul" match, and so
    /// do "canakkale" and "Çanakkale" (typed on a keyboard without Turkish letters).
    /// </summary>
    public static string Fold(string text)
    {
        var lower = text.Trim().ToLower(Turkish);
        var folded = new char[lower.Length];
        for (var i = 0; i < lower.Length; i++)
        {
            folded[i] = lower[i] switch
            {
                'ı' => 'i',
                'ş' => 's',
                'ğ' => 'g',
                'ü' => 'u',
                'ö' => 'o',
                'ç' => 'c',
                'â' => 'a',
                'î' => 'i',
                'û' => 'u',
                var other => other,
            };
        }

        return new string(folded);
    }

    public static string Gender(GenderDto gender) => gender switch
    {
        GenderDto.Female => "Kadın",
        GenderDto.Male => "Erkek",
        _ => gender.ToString(),
    };

    public static string BookingStatus(BookingStatusDto status) => status switch
    {
        BookingStatusDto.Confirmed => "Onaylandı",
        BookingStatusDto.PendingPayment => "Ödeme bekleniyor",
        BookingStatusDto.Failed => "Başarısız",
        _ => status.ToString(),
    };

    public static string TicketStatus(TicketStatusDto status) => status switch
    {
        TicketStatusDto.Active => "Geçerli",
        TicketStatusDto.CancelledByPassenger => "İptal edildi",
        TicketStatusDto.CancelledByCompany => "Firma iptal etti",
        _ => status.ToString(),
    };

    public static string RefundStatus(RefundStatusDto status) => status switch
    {
        RefundStatusDto.Pending => "İade işleniyor",
        RefundStatusDto.Succeeded => "İade edildi",
        RefundStatusDto.Failed => "İade yapılamadı",
        _ => status.ToString(),
    };
}
