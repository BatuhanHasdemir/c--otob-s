using System.Globalization;
using System.Net;
using BusTicket.Contracts.Common;
using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Api;

/// <summary>
/// Turkish text for the API's stable error codes (PLAN.md §8: the API sends English codes, the client shows
/// Turkish). A unit test checks that every code in <see cref="ErrorCodes"/> and <see cref="ConnectingTripErrors"/> has
/// an entry here.
/// </summary>
public static class ErrorMessages
{
    private static readonly Dictionary<string, string> ByCode = new(StringComparer.Ordinal)
    {
        // General
        [ErrorCodes.ValidationFailed] = "Girdiğiniz bilgileri kontrol edin.",
        [ErrorCodes.Unauthorized] = "Oturumunuz sona erdi. Lütfen yeniden giriş yapın.",
        [ErrorCodes.Forbidden] = "Bu işlem için yetkiniz yok.",
        [ErrorCodes.NotFound] = "Aradığınız kayıt bulunamadı.",
        [ErrorCodes.ConcurrencyConflict] = "Aynı anda başka bir işlem yapıldı. Lütfen tekrar deneyin.",
        [ErrorCodes.RateLimited] = "Çok fazla deneme yaptınız. Lütfen biraz bekleyip tekrar deneyin.",
        [ErrorCodes.InternalError] = "Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyin.",

        // Authentication
        [ErrorCodes.InvalidCredentials] = "E-posta veya parola hatalı ya da hesabınız geçici olarak kilitlendi.",
        [ErrorCodes.InvalidRefreshToken] = "Oturumunuz sona erdi. Lütfen yeniden giriş yapın.",
        [ErrorCodes.EmailAlreadyRegistered] = "Bu e-posta adresiyle kayıtlı bir hesap zaten var.",
        [ErrorCodes.CurrentPasswordIncorrect] = "Mevcut parolanız hatalı.",

        // Companies and fleet
        [ErrorCodes.CompanyNameTaken] = "Bu adla kayıtlı bir firma zaten var.",
        [ErrorCodes.CompanyInactive] = "Firma pasif durumda.",
        [ErrorCodes.BusTypeNameTaken] = "Bu adla bir otobüs tipiniz zaten var.",
        [ErrorCodes.BusTypeInUse] = "Bu otobüs tipi bir otobüste kullanıldığı için silinemez.",
        [ErrorCodes.PlateNumberTaken] = "Bu plakayla kayıtlı bir otobüs zaten var.",

        // Trips
        [ErrorCodes.BusScheduleConflict] = "Otobüsün bu saatlerde başka bir seferi var.",
        [ErrorCodes.BusHasTrips] = "Seferi olan otobüs silinemez; bunun yerine pasifleştirebilirsiniz.",
        [ErrorCodes.TripHasSales] = "Satışı başlamış sefer değiştirilemez veya silinemez.",
        [ErrorCodes.TripDeparted] = "Bu sefer kalkmış.",
        [ErrorCodes.TripUnavailable] = "Bu sefer artık satışta değil. Ödeme alındıysa tamamı iade edildi.",
        [ConnectingTripErrors.SearchLimit] = "Bu güzergâh ve tarih için aktarmalı seferler aranamadı: eşleştirilecek sefer çok fazla. Başka bir tarih deneyin.",

        // Purchase
        [ErrorCodes.SeatUnavailable] = "Seçtiğiniz koltuk artık müsait değil. Lütfen başka bir koltuk seçin.",
        [ErrorCodes.SeatNotFound] = "Seçtiğiniz koltuk bu seferde bulunmuyor.",
        [ErrorCodes.GenderRuleViolation] = "Yan koltukta karşı cinsten bir yolcu oturuyor; bu koltuk seçilemez.",
        [ErrorCodes.IdempotencyKeyReuse] = "Bu satın alma isteği daha önce farklı bilgilerle gönderilmiş. Lütfen yeniden deneyin.",
        [ErrorCodes.RequestInProgress] = "Satın alma işleminiz hâlâ sürüyor. Lütfen biraz bekleyin.",
        [ErrorCodes.BookingExpired] = "İşlem zaman aşımına uğradı. Ödeme alındıysa tamamı iade edildi.",
        [ErrorCodes.PaymentDeclined] = "Ödemeniz reddedildi. Farklı bir kartla tekrar deneyebilirsiniz.",
        [ErrorCodes.PaymentInsufficientFunds] = "Kartınızın bakiyesi yetersiz.",
        [ErrorCodes.PaymentGatewayError] = "Ödeme servisine şu anda ulaşılamıyor. Lütfen daha sonra tekrar deneyin.",

        // Cancellation and refunds
        [ErrorCodes.TicketNotActive] = "Bu bilet artık geçerli değil; daha önce iptal edilmiş olabilir.",
        [ErrorCodes.TripAlreadyCancelled] = "Bu sefer zaten iptal edilmiş.",

        // Domain rules
        [ErrorCodes.InvalidSeatLayout] = "Koltuk düzeni geçersiz.",
        [ErrorCodes.InvalidPlateNumber] = "Plaka geçersiz (örnek: 34 ABC 123).",
        [ErrorCodes.InvalidCompanyName] = "Firma adı geçersiz.",
        [ErrorCodes.InvalidBusTypeName] = "Otobüs tipi adı geçersiz.",
        [ErrorCodes.BusInactive] = "Pasif bir otobüse sefer atanamaz.",
        [ErrorCodes.SameOriginAndDestination] = "Kalkış ve varış şehri aynı olamaz.",
        [ErrorCodes.InvalidPrice] = "Fiyat geçersiz.",
        [ErrorCodes.InvalidListPrice] = "İndirimsiz fiyat satış fiyatından yüksek ve en fazla 100.000 TL olmalı.",
        [ErrorCodes.InvalidDuration] = "Yolculuk süresi geçersiz.",
        [ErrorCodes.InvalidDateRange] = "Bitiş tarihi başlangıç tarihinden önce olamaz.",
        [ErrorCodes.DateRangeTooLong] = "Tarih aralığı en fazla 90 gün olabilir.",
        [ErrorCodes.NoDaysSelected] = "En az bir gün seçin.",
        [ErrorCodes.NoTripsInRange] = "Seçilen günler tarih aralığına denk gelmiyor.",
        [ErrorCodes.TooManyTrips] = "Tek seferde en fazla 500 sefer oluşturulabilir.",
        [ErrorCodes.DepartureInPast] = "Geçmiş bir tarihe sefer oluşturulamaz.",
        [ErrorCodes.InvalidLocalTime] = "Bu saat, saat değişimi nedeniyle geçersiz.",
        [ErrorCodes.InvalidPassengerName] = "Yolcu adı geçersiz.",
    };

    public static bool Has(string code) => ByCode.ContainsKey(code);

    internal static IReadOnlyCollection<string> MappedCodes => ByCode.Keys;

    /// <summary>At most this many days are listed; a long bulk schedule could conflict on dozens of days.</summary>
    public const int MaxListedDates = 10;

    public static string For(ApiException exception)
    {
        var message = exception.Code is not null && ByCode.TryGetValue(exception.Code, out var known)
            ? known
            : ForStatus(exception.Status);

        if (exception.SeatNumbers.Count > 0)
        {
            message += $" (Koltuk: {string.Join(", ", exception.SeatNumbers)})";
        }

        if (exception.Dates.Count > 0)
        {
            var listed = string.Join(", ", exception.Dates.Take(MaxListedDates).Select(d => d.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)));
            var more = exception.Dates.Count - MaxListedDates;
            message += more > 0 ? $" (Tarih: {listed} ve {more} gün daha)" : $" (Tarih: {listed})";
        }

        return message;
    }

    public static string ForException(Exception exception) => exception switch
    {
        ApiException api => For(api),
        HttpRequestException => "Sunucuya ulaşılamıyor. Bağlantınızı kontrol edip tekrar deneyin.",
        TaskCanceledException => "İstek zaman aşımına uğradı. Lütfen tekrar deneyin.",
        _ => ByCode[ErrorCodes.InternalError],
    };

    public static string ForStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.BadRequest => ByCode[ErrorCodes.ValidationFailed],
        HttpStatusCode.Unauthorized => ByCode[ErrorCodes.Unauthorized],
        HttpStatusCode.PaymentRequired => "Ödeme alınamadı.",
        HttpStatusCode.Forbidden => ByCode[ErrorCodes.Forbidden],
        HttpStatusCode.NotFound => ByCode[ErrorCodes.NotFound],
        HttpStatusCode.Conflict => "İşlem başka bir işlemle çakıştı. Lütfen tekrar deneyin.",
        HttpStatusCode.UnprocessableEntity => "İşlem kurallara uymadığı için yapılamadı.",
        HttpStatusCode.TooManyRequests => ByCode[ErrorCodes.RateLimited],
        HttpStatusCode.BadGateway => ByCode[ErrorCodes.PaymentGatewayError],
        _ => ByCode[ErrorCodes.InternalError],
    };
}
