using BusTicket.Contracts.Trips;

namespace BusTicket.Web.Ui;

/// <summary>
/// A place the home page suggests (phase 15, in place of a blog): a photo, a short line about it, and the province the
/// bus goes to. Photos are from Pexels (free licence); <see cref="Credit"/> names the photographer.
/// </summary>
public sealed record TravelIdea(
    int CityId, string Place, string Title, string Text, string Image, string ImageAlt, string Credit);

/// <summary>What a suggestion offers right now: the cheapest trip to it on sale, or nothing.</summary>
/// <param name="Offer">"Ankara'dan ₺450", or "Şu an satışta sefer yok".</param>
/// <param name="Caption">"En uygun sefer 12 Aralık", or empty.</param>
/// <param name="Route">The route to fill the search with; null when nothing goes there.</param>
public sealed record TravelOffer(string Offer, string Caption, RoutePick? Route)
{
    public static TravelOffer For(TravelIdea idea, IReadOnlyList<DestinationHighlightDto>? destinations, DateOnly today)
    {
        var destination = destinations?.FirstOrDefault(d => d.CityId == idea.CityId);
        return destination is null
            ? new TravelOffer("Şu an satışta sefer yok", string.Empty, null)
            : new TravelOffer(
                $"{TurkishGrammar.Ablative(destination.LowestPriceOriginCityName)} {Display.MoneyShort(destination.LowestPrice)}",
                $"En uygun sefer {HomeText.Day(destination.LowestPriceDate, today)}",
                new RoutePick(destination.LowestPriceOriginCityId, destination.CityId));
    }
}

public static class TravelIdeas
{
    public static IReadOnlyList<TravelIdea> All { get; } =
    [
        new(
            50,
            "Nevşehir · Kapadokya",
            "Peribacalarının üstünde gün doğumu",
            "Göreme'de sabahın ilk ışığıyla yüzlerce balon havalanır; vadileri yürüyerek dolaşmak da ayrı bir keyif.",
            "media/ideas/kapadokya.jpg",
            "Kapadokya'da gün doğarken peribacalarının üzerinde uçan sıcak hava balonları",
            "Sena"),
        new(
            61,
            "Trabzon · Uzungöl",
            "Yaylaların arasında bir göl",
            "Sisli yamaçlar, ahşap evler ve göl kıyısında uzun bir yürüyüş: Karadeniz yaylalarının kapısı.",
            "media/ideas/uzungol.jpg",
            "Yeşil dağların arasında Uzungöl ve kıyısındaki köy, yukarıdan",
            "Abdulrhman Alkady"),
        new(
            7,
            "Antalya · Kaleiçi",
            "Eski limanda bir akşam",
            "Dar sokaklar, Hadrian Kapısı ve teknelerle dolu tarihî liman; deniz hep birkaç adım ötede.",
            "media/ideas/antalya.jpg",
            "Antalya Kaleiçi'nde tarihî yapılar ve teknelerle dolu eski liman",
            "Elaine Krige"),
        new(
            48,
            "Muğla · Bodrum",
            "Beyaz evlerin arasında bir kale",
            "Bodrum Kalesi, begonvilli dar sokaklar ve kordon boyunca uzayan yaz akşamları.",
            "media/ideas/bodrum.jpg",
            "Tepeden Bodrum: önde beyaz evler, ortada Bodrum Kalesi, arkasında marina ve koy",
            "Ugur Gurtekin"),
    ];
}
