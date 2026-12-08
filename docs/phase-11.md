# Faz 11 — 3B Türkiye haritası ve indirimli seferler

Bu faz PLAN.md'de yoktu, sonradan istendi: "heronun hemen altında ise 3 boyutlu bir türkiye haritası bulunsun ve kullanıcı bulunduğu konumu girdikten sonra 3 boyutlu bir şekilde o hafta yer bulunan rotalar gözüksün ve indirimli yolculuk varsa farklı renk ile belirtilsin eğer gideceği konumu da girerse kullanıcı haritada sadece bulunduğu konumdan gideceği konuma olan rota ve şirketlerin fiyat listeleri gözüksün".

- Değişenler: Domain, Contracts, Application, API, Infrastructure (migration ve demo verisi), Web, testler ve belgeler.
- **Veri modeli değişti:** `Trips` tablosuna isteğe bağlı `ListPrice` sütunu eklendi (kuruş, `INTEGER NULL`). Bir kontrol kısıtı bu fiyatın satış fiyatından yüksek olmasını şart koşar. Migration: `20261208123812_AddTripListPrice`.
- PLAN.md'ye dokunulmadı. Satın alma, iade ve audit kuralları değişmedi. Bilet her zaman satış fiyatına (`Price`) satılır.

## Faz başında alınan kararlar

İstekte açık olmayan noktalar soruldu. Seçilenler:

1. **İndirim:** Sefere isteğe bağlı bir **indirimsiz fiyat** (`ListPrice`) eklenir. Satış fiyatından yüksekse sefer indirimlidir. Arayüz indirimsiz fiyatı üstü çizili, yanında "%N indirim" rozetiyle gösterir.
2. **Harita:** 81 ilin sınırlarıyla, eğik ve kalın görünen bir SVG. Veri Natural Earth'ten (kamu malı) bir kez dönüştürülür. 3B görünüm C#'taki perspektif izdüşümüyle ve CSS'le verilir. Yeni paket yok.
3. **Konum:** Arama kutusundaki **Nereden** alanıdır. Harita ile alanlar aynı seçimi paylaşır: haritada bir ile tıklamak alanı doldurur, alanı değiştirmek haritayı değiştirir. Tarayıcıdan konum izni istenmez.
4. **Hafta:** Bugün ve sonraki altı gün, Türkiye takvimine göre.
5. **Fiyat listesi:** Firma başına bir satır: haftanın en düşük fiyatı, indirimliyse üstü çizili indirimsiz fiyat, sefer sayısı, boş koltuk sayısı ve en uygun seferin günü. Satır o günün arama sonuçlarını açar.
6. **Görünüm:** Eğik, kalın, il sınırları görünen bir harita. Kalkıştan varışlara parlayan yaylar çizilir. Sabah temasında lagün mavisi ve pembe (indirimli), gece temasında lila ve altın (indirimli).

## Akış ve nedeni

1. Hero'nun hemen altındaki "Nereye gidiyorsunuz?" bölümünde arama kutusu ve altında harita durur.
2. Kullanıcı kalkış şehrini seçer: ya **Nereden** alanından ya da haritada ile tıklayarak.
3. Harita `GET api/trips/routes?originCityId=…` ile o şehrin bu haftaki varışlarını ister. Her varış için kalkıştan yükselen bir yay, ucunda şehir adı ve en düşük fiyat görünür. Haftada en az bir indirimli seferi olan varışların yayı, ili ve etiketi vurgu rengindedir.
4. Haritanın altındaki liste aynı varışları en ucuzdan pahalıya kart olarak gösterir.
5. Kullanıcı varış şehrini seçer: **Nereye** alanından, haritada bir ile ya da etikete tıklayarak, ya da listeden bir kart seçerek.
6. Haritada yalnızca o rota kalır. Liste `GET api/trips/offers?originCityId=…&destinationCityId=…` ile firmaların bu haftaki fiyat listesine dönüşür.
7. Bir firma satırı, o firmanın en uygun seferinin günü için arama sonuçlarını açar (`seferler?kalkis=…&varis=…&tarih=…`). Oradan akış Faz 5 ve Faz 10'daki gibidir.

Neden böyle:

- Kullanıcı tek bir şehir seçerek o hafta nereye gidebileceğini ve kaça gidebileceğini görür. Her varış için ayrı arama yapması gerekmez.
- "Yer bulunan rotalar" istendiği için yalnızca en az bir boş koltuğu olan seferler sayılır.
- Harita ve alanlar aynı seçimi paylaştığı için iki ayrı kalkış seçimi olmaz. Harita, arama kutusunun görsel bir hâlidir.

## Ne yapıldı

**Domain** (`BusTicket.Domain/Trips/Trip.cs`)

- `ListPrice` (`decimal?`) ve `IsDiscounted`.
- `Schedule` ve `Reschedule` isteğe bağlı `listPrice` alır. Satış fiyatından yüksek değilse, 100.000 TL'yi aşıyorsa ya da kuruştan küçük basamak içeriyorsa `DomainException("invalid_list_price")` atılır (422).

**Sözleşmeler** (`BusTicket.Contracts`)

- `Trips/TripContracts.cs`:
  - `TripSummaryDto` ve `CompanyTripDto` `ListPrice` taşır.
  - `SaveTripRequest` ve `CreateTripsBulkRequest` sonuna isteğe bağlı `ListPrice` eklendi. Aralık 0,01–100.000. Satış fiyatından yüksek değilse `400 validation_failed`, hata `errors.ListPrice` altında.
  - `WeekRoutesQuery` (`OriginCityId`, zorunlu, 1–81) ve `WeekOffersQuery` (kalkış ve varış zorunlu, farklı).
  - `TripWeekDto<T>(From, To, Items)`: haftanın ilk ve son günü ve satırlar.
  - `RouteOfferDto(DestinationCityId, DestinationCityName, TripCount, AvailableSeatCount, LowestPrice, ListPrice, DiscountedTripCount)`.
  - `CompanyOfferDto(CompanyName, TripCount, AvailableSeatCount, LowestPrice, ListPrice, LowestPriceDepartureUtc, DiscountedTripCount)`.
- `Common/ContractLimits.cs`: `TripWeekDays = 7`. `Common/ErrorCodes.cs`: `InvalidListPrice`.

**Uygulama** (`BusTicket.Application/Trips`)

- `TripService`: tek ve toplu sefer, düzenleme `ListPrice`'ı domain'e iletir. Firma listesi onu döner.
- `TripSearchService`:
  - `GetWeekRoutesAsync`: kalkışın haftalık seferlerini varışa göre gruplar.
  - `GetWeekOffersAsync`: rotanın haftalık seferlerini firmaya göre gruplar.
  - İkisi de `LoadWeekAsync`'i kullanır: `BookableTrips(now)` (aramayla aynı "satışta" kuralı), üstüne kalkış (ve varış), haftanın UTC aralığı ve "en az bir boş koltuk".
  - Her grubun en ucuz seferi (eşitlikte en erken kalkan) satırın fiyatını, indirimsiz fiyatını ve gününü verir.
  - Varışlar en düşük fiyata, firmalar en düşük fiyata sonra ada göre sıralanır.
  - Arama sonuçları da `ListPrice` döner.

**API** (`BusTicket.Api/Controllers/TripControllers.cs`)

- `TripsController.Routes`: `[HttpGet("routes")]`, `[FromQuery] WeekRoutesQuery`.
- `TripsController.Offers`: `[HttpGet("offers")]`, `[FromQuery] WeekOffersQuery`.
- İkisi de sınıf düzeyindeki `[AllowAnonymous]` ile herkese açık.

**Infrastructure**

- `TripConfigurations`: `CK_Trips_ListPriceAbovePrice` kontrol kısıtı. `IsDiscounted` eşlenmez. Kuruş dönüştürücüsü `decimal?` için de geçerlidir.
- Migration `AddTripListPrice` ve model anlık görüntüsü.
- `AuditPolicy`: `ListPrice` değişikliği sefer kaydına yazılır.
- Demo verisi (`Seed/DemoCatalog.cs`): her firmaya otobüs ve günlük sefer eklendi. 15 otobüs, günde 18 sefer, 14 günde 252 sefer. Dördü indirimli: Ankara → İstanbul 23:00 (₺590, indirimsiz ₺650), İstanbul → Antalya (₺890 / ₺1.050), İstanbul → Çanakkale (₺480 / ₺560), İstanbul → Samsun (₺790 / ₺920). Tablo README'de.

**Web** (`BusTicket.Web`)

- İndirim:
  - `Components/PriceTag.razor` (yeni): fiyat, üstü çizili indirimsiz fiyat ve "%N indirim" rozeti. Ekran okuyucu "İndirimsiz fiyat" der. Arama sonuçlarında, sefer sayfasında ve firma panelinin sefer listesinde kullanılır.
  - `Ui/Display`: `DiscountPercent` (aşağı yuvarlar, indirimi hiç abartmaz) ve `DiscountLabel` ("%9 indirim", %1'in altında "İndirimli").
  - `Management/TripForms.cs` ve `Components/TripFields.razor`: "İndirimsiz fiyat (TL, isteğe bağlı)" alanı ve "İndirimsiz fiyat, satış fiyatından yüksek olmalı." kontrolü.
  - `Management/AuditText.cs`: işlem kayıtlarında "İndirimsiz fiyat".
- Harita verisi:
  - `wwwroot/data/turkey.json` (yeni, 67 KiB): 81 ilin sadeleştirilmiş sınırları, düz bir haritada (x doğu, y güney). Her ilin kimliği plaka kodudur, yani şehir kimliğidir.
  - `tools/TurkeyMap/build-turkey-map.cs` (yeni): bu dosyayı Natural Earth'ün 1:10m "Admin 1" GeoJSON'undan üreten tek dosyalık .NET 10 programı. Yalnızca Türkiye'nin `TR-01`…`TR-81` illerini alır, eşdikdörtgen izdüşümle 1000 birim genişliğe çevirir, Douglas–Peucker ile sadeleştirir, küçük adacıkları atar ve tam 81 il olduğunu denetler. Çıktı her çalıştırmada aynıdır.
- `Map/` (yeni klasör, bileşen dışı ve test edilebilir):
  - `TurkeyMapData` ve `TurkeyMapSource`: JSON'u bir kez indirir ve sahneyi saklar. İndirme başarısız olursa saklamaz, bir sonraki ziyarette yeniden dener.
  - `TiltedProjection`: düz haritayı güneyden, 50° eğik bakan bir kameradan görülmüş gibi çevirir. Kuzey uzakta olduğu için biraz daralır ve kısalır. Yükseklik (z) de izdüşüme girer.
  - `MapScene`: illerin SVG yollarını, ülkenin dış hattını, her ilin çapa noktasını ve görünüm kutusunu bir kez hesaplar. `ArcPath(a, b)` iki il arasında yükselen bir parabolü 3B'de örnekleyip izdüşürür: uzun rotalar daha yüksekten geçer.
  - `PinLayout`: etiketleri birbirinin üstüne binmeyecek şekilde yerleştirir. Önemli olan önce yerleşir. Her etiket önce kısa bir sapın üstünde ortalanmayı, sonra sapın sağında ve solunda bayrak gibi durmayı dener. Olmazsa daha uzun sapa geçer. Hiç yer yoksa yalnızca nokta çizilir.
  - `RouteMapView`: seçime göre ne çizileceğine karar verir: illerin durumu (kalkış, varış, ulaşılabilir, indirimli), yaylar (indirimliler üstte) ve etiketler (kalkış, seçili varış, indirimliler, sonra ucuzdan pahalıya). Dar ekranda kalacak altı etiketi işaretler. Seçili varışın bu hafta seferi yoksa soluk, kesik bir yay ve "sefer yok" etiketi çizer.
- Bileşenler:
  - `Components/TurkeyMap.razor` (yeni): yalnızca çizer. Bir SVG'de gölge, levhanın yan yüzleri (ülke dış hattının 8 kez aşağı kaydırılmış kopyası, derinleştikçe koyulaşan), iller, kenar çizgisi, yaylar ve noktalar. Etiketler SVG'nin üstüne yerleştirilmiş HTML'dir.
  - `Components/RouteExplorer.razor` (yeni): şehir adlarını ve sahneyi yükler. Kalkış değişince rotaları, rota değişince firmaların fiyatlarını ister. Haritanın altında rota kartlarını ya da firma satırlarını gösterir. Yükleme, hata ve boş durum metinleri, "Tüm rotalar" düğmesi ve ekran okuyucu duyuruları buradadır.
  - `Components/SearchForm.razor`: `RouteChanged` olayı. Kalkış, varış ya da yer değiştirme bunu bildirir.
  - `Pages/Home.razor`: seçimi (`Ui/RoutePick`) tutar, hem `SearchForm`'a hem `RouteExplorer`'a verir.
  - `Ui/TurkishGrammar.Ablative` (yeni): "İstanbul'dan", "İzmir'den", "Muş'tan", "Kilis'ten".
  - `Ui/Display`: `ShortDayAndTime` ("Çar 9 Ara 16:00"), `TurkeyDay`, `DayRange` ("8–14 Aralık").
  - `Program.cs`: `TurkeyMapSource` tekil servis olarak, Web'in kendi adresine bakan bir `HttpClient` ile.
- `wwwroot/css/app.css`:
  - Harita renkleri iki tema için değişken: kara, levha, ulaşılabilir ve indirimli il, kalkış, yay.
  - Yaylar bir kez çizilerek gelir, sonra üzerlerinde kalkıştan varışa akan bir ışık döner. Kalkış ve seçili varışta yavaş bir nabız vardır.
  - Fareyle ilin ve etiketin üstüne gelme yalnızca fareli cihazlarda.
  - 1100 pikselden dar ekranda öncelikli olmayan etiketler, 700 pikselden dar ekranda kalkış ve seçili varış dışındaki etiketler gizlenir. Telefonda yaylar kalınlaşır ve açıklama haritanın altına iner.
  - "Hareketi azalt" açıkken yaylar çizilmiş gelir, ışık akmaz, nabız durur.
  - Rota kartları ve firma satırları. Telefonda firma satırı iki satıra bölünür.

**Belgeler:** README (demo verisi, sayfalar, API uçları, testler, görseller ve veri), `docs/architecture.md`, `docs/demo.md` (1. bölüm, 14. bölüm ve yeni 20. bölüm), `docs/known-issues.md`, `docs/domain-model.md`.

## Uçtan uca iz: haritada İstanbul'a tıklamaktan firma fiyatlarına

1. **Harita yüklenir:** `RouteExplorer.OnInitializedAsync` → `TurkeyMapSource.GetSceneAsync` → `GET data/turkey.json` (Web'in kendi dosyası, CSP `connect-src 'self'`) → `MapScene.Build`. Aynı anda `CityCache` şehir adlarını getirir.
2. **Tıklama:** `TurkeyMap.razor`'da İstanbul'un `<path>`'i `OnProvinceClick(34)` çağırır.
   - `RouteExplorer.PickProvinceAsync`: kalkış yok, öyleyse `RouteChanged(new RoutePick(34, null))`.
   - `Home.SetRoute` seçimi saklar. Blazor iki bileşene yeni parametreleri verir: **Nereden** alanında "İstanbul" görünür.
3. **İstek:** `RouteExplorer.OnParametersSetAsync` kalkışın değiştiğini görür → `LoadRoutesAsync(34)` → `BusTicketApi.GetWeekRoutesAsync(34)` → `GET api/trips/routes?originCityId=34`.
4. **Denetleyici:** `TripsController.Routes`. `[ApiController]` sorguyu doğrular. 0, 82 ya da sayı olmayan bir değer `400 validation_failed` döner.
5. **Servis:** `TripSearchService.GetWeekRoutesAsync` → `LoadWeekAsync(34, null)`.
   - `from = TurkeyTime.ToLocalDate(now)`, `to = from + 6`. UTC aralığı `TurkeyTime.DayRangeUtc` ile bulunur.
   - Sorgu: `BookableTrips(now)` (Scheduled, kalkışı gelecekte, firması aktif, firma yalıtım filtresi bilerek kapalı), kalkış 34, aralığın içinde, `Seats.Any(Available)`. Firma ve varış şehri birleştirilir.
6. **Veritabanı:** Tek bir SQL sorgusu. `Price` ve `ListPrice` kuruştur (`long`). EF dönüştürücüsü `decimal`'e çevirir.
7. **Gruplama:** Bellekte varışa göre. Her varış için sefer sayısı, boş koltuk toplamı, en ucuz seferin fiyatı ve indirimsiz fiyatı, indirimli sefer sayısı. Cevap `200`:
   `{"from":"2026-12-08","to":"2026-12-14","items":[{"destinationCityId":16,"destinationCityName":"Bursa","tripCount":6,"availableSeatCount":240,"lowestPrice":320,"listPrice":null,"discountedTripCount":0}, …]}`.
8. **Çizim:** Cevap hâlâ son isteğinse (`_routesFor == 34`) saklanır, ekran okuyucuya "İstanbul'dan bu hafta 8 rota, 3 indirimli." duyurulur. `Refresh` → `RouteMapView.Build(scene, 34, null, routes, CityName)`:
   - İstanbul `Origin`, Çanakkale, Samsun ve Antalya `Deal`, diğerleri `Reachable`.
   - Sekiz yay: indirimsizler önce, indirimliler üstte. Her yay `MapScene.ArcPath(34, varış)`.
   - Etiketler `PinLayout.Place` ile yerleşir. Eskişehir'in ortası İstanbul, Bursa ve Ankara etiketleriyle dolu olduğu için sağına bayrak olarak oturur.
   - `TurkeyMap.razor` SVG'yi ve etiketleri çizer, `RouteExplorer` altında sekiz rota kartını.
9. **Varış:** Kullanıcı Ankara kartına tıklar → `PickDestinationAsync(6)` → `RouteChanged(new RoutePick(34, 6))`. **Nereye** alanında "Ankara" görünür.
   - `OnParametersSetAsync` çiftin değiştiğini görür → `LoadOffersAsync((34, 6))` → `GET api/trips/offers?originCityId=34&destinationCityId=6` → `TripsController.Offers` → `TripSearchService.GetWeekOffersAsync`: aynı `LoadWeekAsync(34, 6)`, bu kez firmaya göre gruplanır.
   - Cevap: `{"items":[{"companyName":"Anadolu Ekspres","tripCount":6,"availableSeatCount":180,"lowestPrice":650,"listPrice":null,"lowestPriceDepartureUtc":"2026-12-09T13:00:00Z","discountedTripCount":0}]}`.
   - Haritada yalnızca İstanbul → Ankara yayı kalır. Liste firma satırına döner: "Anadolu Ekspres · 6 sefer · 180 boş koltuk · En uygun sefer Çar 9 Ara 16:00 · ₺650,00".
10. **Arama:** Satır bir bağlantıdır: `seferler?kalkis=34&varis=6&tarih=2026-12-09`. `Pages/Search.razor` açılır, `GET api/trips?…&date=2026-12-09` ile o günün seferleri gelir. İndirimli seferde `PriceTag` üstü çizili fiyatı ve rozeti gösterir.

## Kararlar ve nedenleri

- **İndirim bir yüzde değil, indirimsiz fiyat.**
  - Bilete, iadeye ve audit'e giden tutar yine yalnızca `Price`'tır. Satın alma ve iade kodu hiç değişmedi.
  - Firma "₺650 yerine ₺590" diye düşünür. Yüzde arayüzde hesaplanır ve aşağı yuvarlanır, böylece indirim hiçbir zaman olduğundan büyük görünmez.
  - Kural üç yerde aynıdır: DTO doğrulaması (`400`), domain (`422`) ve veritabanı kontrol kısıtı. Kısıt, uygulamayı atlayan bir yazmaya karşı son savunmadır.
- **Haftalık iki yeni uç.** Haritanın bir kalkış için bütün varışları tek istekte alması gerekir. Faz 10'daki gün ucu rota başına çalışır, 80 varış için 80 istek olurdu. Fiyat listesi de firma bazında ayrı bir gruplama ister.
- **Aramayla aynı kural.** İki uç da `BookableTrips`'i kullanır. Haritadaki her rota aramada aynı seferleri verir. Bir entegrasyon testi bunu her firma için karşılaştırır.
- **Yalnızca boş koltuklu seferler.** İstek "yer bulunan rotalar" diyordu. Gün şeridi (Faz 10) dolu günleri de gösterir, çünkü arama dolu seferleri de listeler. Harita ise "nereye gidebilirim" sorusunu yanıtlar, dolu bir sefer bu soruya cevap değildir.
- **Gruplama bellekte.** Faz 10'daki nedenle: Türkiye günü saat dilimi kurallarına bağlıdır ve veri küçüktür (bir kalkışın bir haftası).
- **İzdüşüm C#'ta, CSS `rotateX` ile değil.**
  - CSS ile döndürülen bir SVG'de yazılar da eğilir ve bulanıklaşır, tıklama noktaları kayar.
  - İzdüşüm C#'ta yapılınca yollar ekran koordinatında hazır gelir. Etiketler düz ve keskin kalır, yaylar gerçek bir 3B parabol olarak harita ile birlikte geriye yatar.
  - Levhanın kalınlığı, ülke dış hattının aşağı kaydırılmış sekiz kopyasıyla verilir. Ayrı bir 3B kütüphanesi gerekmez.
- **Harita verisi önceden dönüştürüldü.** Natural Earth GeoJSON'u yaklaşık 40 MB'tır. Tarayıcıya yalnızca Türkiye'nin sadeleştirilmiş, önceden izdüşürülmüş hâli (67 KiB) gider. Dönüştürücü repoda kalır, veri yeniden üretilebilir. Çalışma anında dışarıya istek yoktur, CSP değişmedi.
- **Etiketler HTML.** SVG ölçeklenince içindeki yazı da küçülür. HTML etiketler her genişlikte aynı boyda okunur. Konumları görünüm kutusuna göre yüzde olarak verilir.
- **Etiket yerleşimi açgözlü ve öncelikli.** Kalkış, seçili varış ve indirimli rotalar en iyi yerleri alır. Bayrak konumları, kalabalık batıda (İstanbul, Bursa, Eskişehir, Ankara) ortası dolu etiketlere yer açar. İlk denemede Eskişehir'in etiketi hiç yer bulamıyordu. Tarayıcı doğrulamasında bulundu, bayraklarla düzeldi ve gerçek harita verisiyle bir testle korunuyor.
- **Seçim tek yerde.** `Home.razor` `RoutePick`'i tutar. Arama kutusu ve harita yalnızca bildirir ve parametreyle alır. Böylece iki bileşen aynı kalkışı gösterir, döngü oluşmaz.
- **Eski cevap gösterilmez.** Kullanıcı kalkışı hızla değiştirirse istekler üst üste biner. `RouteExplorer` hangi istek için beklediğini tutar, yalnızca son isteğin cevabını çizer.
- **Erişilebilirlik.**
  - Harita gözle ve fareyle kullanılır, ekran okuyucudan gizlidir (`aria-hidden`).
  - Haritanın sunduğu her bilgi ve seçim altındaki listede de vardır: rota kartları ve firma satırları düğme ve bağlantıdır, erişilebilir adları fiyatı, indirimi ve boş koltukları söyler.
  - Yükleme sonuçları `role="status"` ile duyurulur. Arama kutusundaki alanlar zaten klavyeyle kullanılır.
- **Telefon.** Harita dar ekranda küçülür ama etiketler küçülmez. Bu yüzden yalnızca kalkış ve seçili varışın etiketi kalır. Fiyatlar hemen alttaki listededir. Açıklama haritanın üstüne binmesin diye haritanın altına iner.

## Eklenen paketler

Yok. Harita verisi: [Natural Earth](https://www.naturalearthdata.com) 1:10m "Admin 1 – States, Provinces" (kamu malı, kaynak belirtmek zorunlu değil). README'de belirtildi.

## Testler

**Birim** (`tests/BusTicket.UnitTests/Trips/TripTests.cs`, 9 yeni durum): indirimsiz fiyatsız sefer indirimli değil. Satış fiyatından yüksek indirimsiz fiyat seferi indirimli yapar (750,01 ve 100.000). Eşit, düşük, 100.000'i aşan ve üç basamaklı kuruş reddedilir. Düzenleme indirimi koyar ya da kaldırır. Reddedilen düzenleme eski fiyatları korur. `ContractValidationTests` ve `ErrorCodeContractTests` yeni alanlar ve kod için güncellendi.

**Entegrasyon:**

- `Trips/TripWeekTests.cs` (14 test). Her test kendi kalkış şehirlerini kullanır.
  - Rotalar: her varış bir kez, en ucuzdan pahalıya, sefer ve boş koltuk sayısı, en ucuz seferin indirimsiz fiyatı, indirimli sefer sayısı. Ters yön ve dolu sefer sayılmaz.
  - Hafta: altıncı günün 23:30 seferi içeride, yedinci günün 00:30 seferi dışarıda (UTC'de altıncı güne düşse de).
  - İptal edilen, kalkmış ve pasif firmanın seferleri yok.
  - Fiyat listesi: firma başına bir satır, en ucuz seferin günü, eşitlikte en erken sefer.
  - Fiyat listesi ve rotalar aramayla aynı: her gün için arama ucunun toplamı karşılaştırılır.
  - Seferi olmayan kalkış: boş listeler.
  - Geçersiz sorgu `400 validation_failed` (8 durum).
- `Trips/TripListPriceTests.cs` (9 test): indirimsiz fiyat arama, sefer ve firma listesinde görünür. İndirimsiz fiyatı olmayan sefer indirimli değil. Satış fiyatından yüksek olmayan, 0 ve 100.000'i aşan değer tek ve toplu seferde `400`. Toplu sefer indirimsiz fiyatı her sefere koyar. Düzenleme indirimi koyar ve kaldırır, audit kaydına yazılır. İndirimli seferin bileti satış fiyatına satılır.
- `DemoSeedTests`, `TripSearchTests`, `PurchaseTests`, `ManagementTests` yeni demo verisi ve alan için güncellendi.

**Web** (`tests/BusTicket.Web.Tests`):

- `TurkeyMapTests.cs` (36 test), elle izlenebilecek beş illik küçük bir harita ile:
  - `TiltedProjection`: merkez yerinde kalır, kuzey güneyden kısa ve dar görünür, yüksek nokta yukarıda çizilir, geçersiz eğim ve kamera reddedilir.
  - `MapScene`: her il bir kapalı yol, dış hat hepsinin birleşimi, görünüm kutusu payları, yayın uçları iki ilin çapasıdır ve ikisinden de yükselir, yay yüksekliği 22–140 arasında, yazılar her kültürde noktalı.
  - `PinLayout`: tek etiket ortada, kalabalıkta önce sağa sonra sola bayrak, sonra uzun sap, yer yoksa etiket yok, 40 rastgele etikette hiçbir çakışma yok.
  - `RouteMapView`: kalkışsız boş, yalnızca kalkışla bütün rotalar ve il durumları, etiketlerin fiyatları, varışla tek rota, seferi olmayan varışa soluk yay ve "sefer yok", çizilemeyen varış yok sayılır, dar ekranda indirimliler önce olmak üzere altı etiket.
  - **Gerçek harita:** `turkey.json`'da 1–81 plaka kodlu 81 il var. İllerin yeri plaka koduyla uyumlu (İstanbul Ankara'nın batısında, Trabzon Antalya'nın kuzeyinde …). Demo haftasında İstanbul'un sekiz varışının hepsinin etiketi yerleşir.
  - `TurkeyMapSource`: dosya bir kez indirilir, başarısız indirme bir sonraki çağrıda yeniden denenir.
- `RouteTextTests.cs` (32 test): Türkçe ayrılma eki (15 il), hafta aralığı metni, Türkiye saati, indirim yüzdesi ve etiketi, kısa fiyat.
- `ManagementTests.cs` (3 yeni test): indirimli sefer düzenlenirken indirimsiz fiyat korunur, satış fiyatından yüksek olmayan değer gönderilmeden reddedilir.

**Testin başarısız olabildiğinin gösterilmesi:** `PinLayout.Candidates`'teki iki bayrak konumu geçici olarak silindi. İki bayrak testi ve gerçek harita testi "Eskişehir has no label" ile kaldı. Kod geri alındı.

Toplam: **874 test** (Faz 10 sonunda 764), hepsi yeşil. Derleme uyarısız.

**Tarayıcıda doğrulama** (demo verisi, `http://localhost:5090`, 1280×860):

- **Sabah, İstanbul:** Haritada İstanbul'a tıklanınca **Nereden** "İstanbul" oldu. Sekiz yay çizildi: Çanakkale, Samsun ve Antalya pembe, diğerleri lagün mavisi. Dokuz etiketin hepsi yerleşti, Eskişehir sağında bayrak olarak. Başlık "İstanbul'dan bu hafta", altında "8–14 Aralık · 8 rota, 3 indirimli". Kartlarda indirimlilerin üstü çizili fiyatı ve rozeti var.
- **İstanbul → Ankara:** Ankara kartına tıklanınca **Nereye** "Ankara" oldu, haritada tek yay kaldı, liste "Anadolu Ekspres · 6 sefer · 180 boş koltuk · Çar 9 Ara 16:00 · ₺650,00" oldu.
- **Yer değiştirme (Ankara → İstanbul):** İstanbul yayı ve ili pembe. İki firma: Karadeniz Hatları ₺540 ve Anadolu Ekspres ₺590 (üstü çizili ₺650, "%9 indirim"). Satırın adresi `seferler?kalkis=6&varis=34&tarih=2026-12-09`.
- **Gece teması:** "Tüm rotalar" ile Ankara'nın beş rotası. İstanbul yayı ve ili altın, diğerleri lila.
- **375×812 (telefon):** Yalnızca kalkış etiketi var, yaylar kalın, rota kartları altta. İlk denemede açıklama haritanın üstüne biniyordu. Açıklama haritanın çerçevesinden çıkarılıp haritanın altına alındı, tekrar bakıldı.
- **Arama ve sefer sayfası:** İstanbul → Çanakkale aramasında ve sefer sayfasında ₺480,00, üstü çizili ₺560 ve "%14 indirim".
- **Konsol:** hata yok (yalnızca sunucu yeniden başlarken kalan eski bir bağlantı hatası).
- **Not:** Önizleme bölmesi arka planda olduğu için tıklamalar sayfadaki öğeye JavaScript olayıyla verildi.

## Varsayımlar

- **Kalkışsız ile tıklamak kalkışı seçer.** Kalkış seçiliyken başka bir ile tıklamak varışı seçer, seçili varışa tekrar tıklamak bütün rotalara döner. Kalkışın kendisine tıklamak bir şey yapmaz. Kalkışı değiştirmek için **Nereden** alanı ya da yer değiştirme düğmesi kullanılır.
- **Haftanın en düşük fiyatı.** Rota kartında ve firma satırında haftanın en ucuz seferinin fiyatı yazar. İndirimsiz fiyat da o seferinkidir. Rotanın başka bir seferi indirimliyse kart yine indirimli renktedir ve "indirimli sefer var" yazar, ama fiyat indirimsiz olan en ucuz seferinkidir.
- **"%N indirim" aşağı yuvarlanır.** %9,2 için "%9". %1'in altındaki indirimde "İndirimli" yazar.
- **Gün şeridi indirimi göstermez.** Faz 10'daki gün kartları yalnızca en düşük fiyatı gösterir. İndirim arama sonuçlarında ve sefer sayfasında görünür.
- **Harita yüklenemezse** yerine "Harita yüklenemedi; rotalar aşağıda listelenir." yazar. Liste çalışmaya devam eder.
- **Şehir adları yüklenemezse** harita plaka kodlarıyla çalışır. Arama kutusu zaten hata gösterir.
- **Demo verisi genişletildi.** Haritada bir şey görünsün diye üç firmaya 9 otobüs ve günlük sefer eklendi. Demo senaryosunun önceki adımlarındaki sayılar değişmedi, yalnızca Ankara → İstanbul 23:00 seferi artık indirimli görünür.

## Bilinen eksikler ve notlar

- **Harita klavyeyle kullanılmaz.** İller ve etiketler odak almaz. Aynı seçimler arama kutusunda ve listede vardır. Haritanın her ilini odaklanabilir yapmak 81 sekme durağı demek olurdu.
- **Etiketler tahmini genişlikle yerleşir.** Etiketin genişliği yazının harf sayısından hesaplanır, tarayıcıda ölçülmez. Çok geniş harfli adlarda iki etiket birbirine biraz yaklaşabilir.
- **Telefonda fiyat etiketleri yok.** 700 pikselin altında yalnızca kalkış ve seçili varışın etiketi görünür. Fiyatlar hemen alttaki listededir.
- **Ada ve kıyı ayrıntısı sadeleştirildi.** Çok küçük adacıklar atıldı, kıyılar yaklaşık üçte bir piksel hassasiyetle sadeleştirildi.
- **Hafta sabittir.** Harita her zaman bugünden yedi günü gösterir. Başka bir haftaya geçiş yoktur, onun için arama ve gün şeridi var.
- **Blazor bileşen testleri yok.** PLAN §11 gereği. Haritanın arkasındaki mantık `Map/` sınıflarında birim testiyle, harita `docs/demo.md` 20. bölümle elle denenir.
