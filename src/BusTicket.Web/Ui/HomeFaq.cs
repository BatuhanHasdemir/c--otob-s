using System.Globalization;
using BusTicket.Contracts.Bookings;
using BusTicket.Contracts.Common;

namespace BusTicket.Web.Ui;

/// <summary>A question of the home page's "Sıkça sorulan sorular" and its answer.</summary>
public sealed record FaqItem(string Id, string Question, string Answer);

/// <summary>
/// The home page's questions (phase 15). Every answer describes what this platform really does; the companies and the
/// refund rates come from the API, so they never drift from the server. Without them the answers stay general.
/// </summary>
public static class HomeFaq
{
    public static IReadOnlyList<FaqItem> Items(IReadOnlyList<string>? companies, RefundPolicyDto? refundPolicy) =>
    [
        new(
            "firmalar",
            "BusTicket'ta hangi otobüs firmaları var?",
            companies is { Count: > 0 }
                ? $"Şu an {HomeText.List(companies)} seferlerini BusTicket'ta satıyor. Firmaları platformun yöneticileri ekler; "
                  + "yalnızca etkin firmaların seferleri satışa çıkar."
                : "Firmaları platformun yöneticileri ekler; yalnızca etkin firmaların seferleri satışa çıkar. Seferi yapan "
                  + "firmayı arama sonuçlarında görürsünüz."),
        new(
            "satin-alma",
            "Otobüs biletini nasıl alırım?",
            "Nereden ve Nereye alanlarından şehirleri, sonra tarihi seçip Sefer ara'ya basın. Seferi seçin, otobüsün "
            + $"planından en çok {ContractLimits.MaxPassengersPerBooking} koltuk işaretleyin ve her yolcunun adını ve "
            + "cinsiyetini yazın. Satın almak için giriş yapmanız gerekir. Ödeme onaylanınca biletiniz PNR koduyla oluşur; "
            + "Biletlerim sayfasından PDF olarak indirebilirsiniz."),
        new(
            "yan-koltuk",
            "Yan koltuk kuralı nedir?",
            "Dolu bir koltuğun yanındaki koltuğu yalnızca o yolcuyla aynı cinsiyetten biri alabilir. Aynı satın almada "
            + "birlikte seçtiğiniz yan yana koltuklarda bu kural aranmaz. Koltuk planında bu koltuklar renginden tanınır; "
            + "kuralı her satın almada sunucu da denetler."),
        new(
            "iptal-iade",
            "Biletimi iptal edebilir miyim, ne kadar iade alırım?",
            "Kalkıştan önce Biletlerim sayfasından iptal edebilirsiniz. "
            + (refundPolicy is { Tiers.Count: > 0 }
                ? $"İade, kalkışa kalan süreye göre değişir: {RefundTiers(refundPolicy.Tiers)}. "
                : "İade oranı kalkışa kalan süreye göre değişir. ")
            + "İptali onaylamadan önce ne kadar iade alacağınız gösterilir."),
        new(
            "firma-iptali",
            "Firma seferi iptal ederse ne olur?",
            "Seferdeki bütün biletler iptal edilir ve ücretin tamamı iade edilir. Biletin ve iadenin durumunu Biletlerim "
            + "sayfasında görürsünüz."),
        new(
            "odeme",
            "Ödeme güvenli mi?",
            "BusTicket bir C# ders projesidir; gerçek ödeme alınmaz. Ödeme adımı bir simülasyondur ve kart bilgisi istenmez. "
            + "Ödeme onaylanmadan bilet kesilmez ve aynı koltuk iki yolcuya satılamaz. Parolanız açık metin olarak değil, "
            + "geri çevrilemeyen bir özetle saklanır."),
    ];

    /// <summary>
    /// The schedule in a sentence, longest notice first.
    /// </summary>
    /// <example>kalkışa en az 12 saat varsa %90, en az 2 saat varsa %50 iade alırsınız; daha az kaldıysa iade yapılmaz</example>
    public static string RefundTiers(IReadOnlyList<RefundTierDto> tiers)
    {
        var steps = tiers
            .OrderByDescending(t => t.HoursBeforeDeparture)
            .Select((tier, i) => $"{(i == 0 ? "kalkışa " : string.Empty)}en az {Notice(tier.HoursBeforeDeparture)} varsa "
                + Display.Percent(tier.RatePercent))
            .ToList();
        return $"{string.Join(", ", steps)} iade alırsınız; daha az kaldıysa iade yapılmaz";
    }

    /// <example>12 saat, 1,5 saat, 30 dakika</example>
    private static string Notice(double hours) => hours < 1
        ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(hours * 60)} dakika")
        : $"{hours.ToString("0.##", Display.Turkish)} saat";
}
