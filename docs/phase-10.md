# Faz 10 — Sefer tarihleri

Bu faz PLAN.md'de yoktu. Faz 9'daki hero isteğiyle birlikte istendi: "Seferlerde nereden nereye girdikten sonra bana sefer olan tarihleri göstersin, bu tarihler içinden kullanıcı seçsin."

- Değişenler: Contracts, Application, API, Web, testler ve belgeler.
- Veri modeli ve migration değişmedi.
- İş kuralı eklenmedi. Yeni uç, aramanın "satışta" kuralını yeniden kullanır.
- PLAN.md'ye dokunulmadı.

## Faz başında alınan kararlar

1. **Tarih seçimi:** Tarih şeridi.
   - Arama kutusunun altında, önümüzdeki 30 günün yalnızca seferi olan günleri kart olarak listelenir.
   - Her kartta gün adı, tarih, sefer sayısı ve en düşük fiyat yazar.
   - Karta tıklayınca o günün seferleri açılır. Tarih seçici kaldırılır.
2. **API:** Yeni uç, `GET api/trips/dates`.
   - Anonimdir. Kalkış, varış ve bir tarih aralığı alır.
   - Her Türkiye günü için satıştaki sefer sayısını ve en düşük fiyatı döner.
   - Aramayla aynı "satışta" kuralını kullanır. Entegrasyon testleriyle doğrulanır.
3. **Süreç:** Hero Faz 9'a, tarihler Faz 10'a. Bu rapor ve `phase-10` etiketi.

## Akış ve nedeni

1. Kullanıcı iki şehri seçer, bu kadar. Tarih alanı ve "Sefer ara" düğmesi yoktur.
2. `SearchForm` iki şehir seçilince `TripDateStrip` bileşenini çizer.
3. Bileşen `GET api/trips/dates` ile önümüzdeki 30 günün seferi olan günlerini ister.
4. Sunucu, aramanın kullandığı `BookableTrips` sorgusunu güzergâh ve tarih aralığıyla daraltır. Seferleri İstanbul takvim gününe göre gruplar: sefer sayısı, en düşük fiyat, toplam boş koltuk.
5. Her gün bir bağlantıdır, adresi arama sonuç sayfasıdır (`seferler?kalkis=…&varis=…&tarih=…`). Sonuç sayfası Faz 5'teki gibi çalışır.
6. Sonuç sayfasında aynı şerit seçili günü işaretleyerek durur. Başka güne geçmek tek tıktır.

Neden böyle:

- Kullanıcı boş bir günü seçip "sefer yok" görmez.
- Fiyatlar seçimden önce görünür.
- Aynı kural kullanıldığı için şeritteki her gün aramada aynı seferleri verir.

## Ne yapıldı

**Sözleşmeler** (`BusTicket.Contracts`)

- `Trips/TripContracts.cs`:
  - `TripDateQuery`:
    - `OriginCityId` ve `DestinationCityId`: zorunlu, 1–81, farklı şehirler.
    - `From`: isteğe bağlı İstanbul günü, 2000–2999 aralığında.
    - `Days`: 1–60, varsayılan 30.
  - `TripDateDto(Date, TripCount, LowestPrice, AvailableSeatCount)`.
- `Common/ContractLimits.cs`: `TripDatesDefaultDays = 30`, `TripDatesMaxDays = 60`.

**Uygulama** (`BusTicket.Application/Trips/TripSearchService.cs`)

- `ITripSearchService.GetDatesAsync`: aralığı İstanbul günlerinden UTC'ye çevirir, `BookableTrips` ile seferleri alır, bellekte güne göre gruplar.

**API** (`BusTicket.Api/Controllers/TripControllers.cs`)

- `TripsController.Dates`: `[HttpGet("dates")]`, sınıf düzeyinde `[AllowAnonymous]`, `[FromQuery] TripDateQuery`.

**Web** (`BusTicket.Web`)

- `Api/BusTicketApi.GetTripDatesAsync`.
- `Ui/TripDateCard` (yeni): kartın bütün metni ve adresi.
  - Gün adı: "Bugün", "Yarın" ya da kısa gün adı ("Çar").
  - Tarih ("16 Ara"), sefer sayısı ("3 sefer").
  - Fiyat ("₺590") ya da "Dolu".
  - Ekran okuyucu adı ("Yarın, 9 Aralık 2026 Çarşamba: 1 sefer, en düşük fiyat ₺650,00").
- `Ui/Display.MoneyShort` (yeni): kuruş yalnızca varsa yazılır ("₺650", "₺499,90").
- `Components/TripDateStrip.razor` (yeni):
  - Başlık "Seferi olan günler" ve "Önümüzdeki 30 gün".
  - Yüklenirken iskelet kartlar.
  - Hata metni, boş güzergâh metni.
  - Tek satırlık, yana kayan kart listesi ve iki ok düğmesi.
- `wwwroot/js/dates.js` (yeni, modül): seçili günü ortalar, kaydırma konumuna göre okları ve kenar solmasını açıp kapatır, oklarla kaydırır.
- `Components/SearchForm.razor`:
  - Tarih seçici ve "Sefer ara" düğmesi kaldırıldı.
  - Alanlar CSS ızgarasında: geniş ekranda yan yana, telefonda alt alta ve değiştirme düğmesi sağda dikey.
  - Şehir seçilmeden önce bir ipucu, aynı şehirde "Kalkış ve varış şehri aynı olamaz." gösterilir.
- `Pages/Search.razor`: boş durum metinleri şeride göre yazıldı.
- `Pages/Home.razor`: "Nasıl çalışır?" bölümünün ilk adımı.
- `wwwroot/css/app.css`:
  - Arama kutusu ızgarası, ipucu, şerit ve gün kartı stilleri.
  - Seçili gün mavi, fiyat turuncu, dolu gün gri.
  - Kenar solması, ok düğmeleri.
  - Hover yalnızca fareli cihazlarda, telefon düzeni, "hareketi azalt".

**Belgeler:** README (sayfalar tablosu, API uçları, faz listesi), `docs/architecture.md`, `docs/demo.md` (1. bölüm ve 19. bölüm), `docs/known-issues.md`.

## Uçtan uca iz: şehir seçiminden o günün seferlerine

1. **Şehirler:** `Components/SearchForm.razor`.
   - `MudAutocomplete`'in `ValueChanged`'i `SetOrigin`/`SetDestination`'ı çağırır.
   - İki şehir seçili ve farklıysa `<TripDateStrip OriginCityId="34" DestinationCityId="6" Selected="Date" />` çizilir.
2. **İstek:** `Components/TripDateStrip.razor` → `OnParametersSetAsync`.
   - Güzergâh değiştiği için sürüm sayacı artar ve iskelet görünür.
   - `BusTicketApi.GetTripDatesAsync` → `GET api/trips/dates?originCityId=34&destinationCityId=6`.
3. **Denetleyici:** `TripsController.Dates`.
   - `[ApiController]` sorguyu doğrular: DataAnnotations aralıkları ve `TripDateQuery.Validate` (aynı şehir, `From` sınırları).
   - Geçersizse `400`, `ProblemDetails`, `extensions.code = "validation_failed"`.
4. **Servis:** `TripSearchService.GetDatesAsync`.
   - `from = query.From ?? TurkeyTime.ToLocalDate(clock.UtcNow)`.
   - Aralık `TurkeyTime.DayRangeUtc(from).StartUtc` ile `DayRangeUtc(from + Days - 1).EndUtc` arasıdır.
   - `BookableTrips(now)` uygulanır: `Scheduled`, kalkışı gelecekte, firması aktif, firma yalıtım filtresi bilerek kapalı. Üstüne güzergâh ve aralık eklenir.
   - Projeksiyon: `DepartureUtc`, `Price`, boş koltuk sayısı.
5. **Veritabanı:** Tek bir SQL sorgusu: `Trips`, firmanın aktifliği için `EXISTS`, boş koltuk sayısı için alt sorgu. `Price` veritabanında kuruştur (`long`), EF dönüştürücüsü `decimal`'e çevirir.
6. **Gruplama:** Bellekte `TurkeyTime.ToLocalDate(DepartureUtc)` ile yapılır.
   - Her gün için `TripDateDto(gün, adet, en düşük fiyat, boş koltuk toplamı)`, tarihe göre sıralı.
   - Cevap `200`: `[{"date":"2026-12-09","tripCount":1,"lowestPrice":650,"availableSeatCount":30}, …]`.
7. **Kartlar:** Cevap hâlâ en son isteğinse `TripDateCard.From(gün, 34, 6, bugün)` her güne metin ve adres üretir.
   - `OnAfterRenderAsync` `./js/dates.js` modülünü yükler ve `show(list)` çağırır.
   - Seçili kart (`aria-current="date"`) varsa ortalanır.
   - Çerçeveye `data-at-start`/`data-at-end` yazılır. CSS gereksiz oku gizler ve kenarı soldurur.
8. **Seçim:** Kart bir bağlantıdır: `seferler?kalkis=34&varis=6&tarih=2026-12-09`.
   - Blazor yönlendiricisi `Pages/Search.razor`'ı açar.
   - `OnParametersSetAsync` → `BusTicketApi.SearchTripsAsync` → `GET api/trips?...&date=2026-12-09`. Bu, Faz 3'ten beri aynı uçtur.
   - Aynı sayfadaki `SearchForm` `Date`'i şeride `Selected` olarak verir. Kart mavi çerçeveyle işaretlenir ve ortalanır.

## Kararlar ve nedenleri

- **Aramayla aynı kural.**
  - `GetDatesAsync`, `SearchAsync` ile aynı `BookableTrips` sorgusunu ve aynı `TurkeyTime.DayRangeUtc` gün tanımını kullanır.
  - Şeritte görünen her gün aramada en az bir sefer verir, sayı ve en düşük fiyat da aynıdır. Bunu bir entegrasyon testi her gün için ayrıca karşılaştırır.
- **Gruplama bellekte.**
  - Bir UTC zamanın Türkiye'de hangi güne düştüğü saat dilimi kurallarına bağlıdır. SQLite bunları bilmez.
  - Sabit +3 saat eklemek bugün doğru olurdu, ama kuralı SQL'e gömerdi. `TurkeyTime` her yerde tek kaynak kalmalı.
  - Veri küçüktür: tek güzergâh, en çok 60 gün. Satır başına yalnızca üç alan gelir.
- **Dolu günler de listelenir.**
  - Arama dolu seferleri de gösterir ("Dolu" düğmesiyle). Şerit o günü saklasaydı aramadan farklı davranırdı.
  - Dolu bir seferin fiyatını "en düşük fiyat" diye göstermek yanıltıcı olurdu. Bu yüzden DTO boş koltuk toplamını da taşır, kartta fiyat yerine "Dolu" yazar.
- **`From` sınırları.**
  - `DateOnly.MaxValue` gibi bir değerde gün aralığı hesaplanamaz ve sunucu `500` dönerdi. CLAUDE.md'ye göre geçersiz girdi `500` olmamalı.
  - 2000–2999 dışı `400` döner.
- **`From` ve `Days` neden var?** Arayüz şimdilik yalnızca varsayılanı (bugünden 30 gün) kullanır. Parametreler, ileride "sonraki 30 gün" gibi bir gezinme için uçta hazırdır, sözleşmeyi değiştirmek gerekmez.
- **Arama düğmesi yok, kartlar bağlantı.**
  - Seçim tek eylemdir: güne tıklamak.
  - `<a href>` olduğu için yeni sekmede açılabilir, tarayıcının geri düğmesi çalışır, klavyede Tab ve Enter yeterlidir.
- **Tek satır, yana kayan şerit.**
  - Sarmalayan bir ızgara 30 günü üç satıra yayar ve sonuç sayfasında listeyi aşağı iterdi.
  - Telefonda tek satır ve parmakla kaydırma alışılmış davranıştır.
- **Küçük bir JS modülü.**
  - CSS, kaydırılan bir kutunun açılış konumunu belirleyemez. Seçili günü ortalamak ve okları uçlarda gizlemek için betik gerekir.
  - Betik `download.js` gibi ilk kullanımda modül olarak yüklenir. `index.html` ve CSP değişmedi.
  - Betik yüklenemezse şerit yine kaydırılır, hata gösterilmez.
  - `scrollIntoView` yerine `scrollLeft` kullanılır. `scrollIntoView` sayfanın kendisini de kaydırabilirdi.
- **Oklar sekme sırasında yok.** Klavye odağı kartlara geldiğinde tarayıcı şeridi kendisi kaydırır. Oklar yalnızca fare içindir (`tabindex="-1"`, `aria-hidden`). Dokunmatik ekranda görünmezler.
- **Eski cevap gösterilmez.** Kullanıcı güzergâhı hızla değiştirirse istekler üst üste biner. Bileşen bir sürüm sayacı tutar, yalnızca son isteğin cevabını çizer.
- **Alanlar yalnızca adres değişince sıfırlanır.** `SearchForm` önceden parametre her ayarlandığında şehirleri adresten yeniden okuyordu. Artık yalnızca adresteki güzergâh değişince okur. Sayfa başka bir nedenle yeniden çizilse de kullanıcının seçmekte olduğu şehirler korunur.
- **Kart metni düz bir sınıfta.** Blazor bileşen testi kapsam dışı (PLAN §11). Bu yüzden gün adı, "Bugün/Yarın", fiyat biçimi, "Dolu" ve ekran okuyucu adı `TripDateCard`'da üretilir ve birim testiyle denenir.
- **Erişilebilirlik.**
  - Şerit bir `section` ve `h2` başlığıdır, günler bir liste (`ul`).
  - Kartın erişilebilir adı tam tarihi, sefer sayısını ve fiyatı söyler. "Bugün" ve "Yarın" adın başındadır, görünen metinle uyumludur.
  - Seçili gün `aria-current="date"` taşır.

## 2. tur: sonraki günler ve her cihazda oklar

İlk turun iki eksiği sonradan istendi: şerit 30 günden ötesini göstermiyordu, kaydırma okları yalnızca fareli ekranda vardı. API değişmedi. Uç `from` ve `days` ile buna ilk turdan hazırdı.

**Ne yapıldı**

- `Ui/TripDateWindow` (yeni): şeridin kapsadığı aralık.
  - Bugünden başlar, 30 gün.
  - `Grow()` 30 gün ekler, en çok 360 güne kadar.
  - `Covering(gün)` aralığı o günü kapsayacak kadar, tam adımlarla uzatır.
  - `RequestsAfter(yüklenenSon)` eksik günleri API'nin kabul ettiği en çok 60 günlük parçalara böler.
  - Metinler: "Önümüzdeki 60 gün", "7 Oca – 5 Şub", "7 Ocak – 5 Şubat 2027".
- `Components/TripDateStrip.razor`:
  - Şeridin sonunda kesik çerçeveli bir kart var: "Sonraki · 30 gün · 7 Oca – 5 Şub · Göster →". Tıklayınca sonraki 30 gün istenir ve günler şeride eklenir. Başlıktaki aralık büyür.
  - Yeni gün geldiyse ilk yeni gün görünür olur ve odak ona geçer. Ekran okuyucuya "1 gün daha eklendi." okunur.
  - Gelmediyse şeridin altında "6 Şubat – 7 Mart 2027 arasında da satışta sefer yok." yazar. Şerit yerinde kalır, odak düğmede kalır.
  - İlk 30 günde hiç sefer yoksa boş durum metninin yanında aynı kart durur.
  - Sonuç sayfası adresle aralığın dışındaki bir güne açılırsa (`tarih=2027-03-15`) şerit o günü kapsayacak kadar uzar ve günü işaretler.
  - Kartlara `data-date` eklendi.
- `Api/BusTicketApi.GetTripDatesAsync`: her zaman `from` ve `days` gönderir.
- `wwwroot/js/dates.js`:
  - `reveal(list, gün)`: yeni ilk günü sola yakın kaydırır. Odak düğmedeyse ya da düğme kaybolduysa odağı o güne verir.
  - Kart odaktayken sol/sağ ok tuşları, Home ve End kartlar arasında gezdirir.
- `wwwroot/css/app.css`:
  - Ok düğmeleri her cihazda görünür. Daire 32 px, çevresinde 44 px'lik dokunma alanı var.
  - Seçili kart ya da klavyeyle gelinen kart kenar solmasının altında kalmasın diye `scroll-padding-inline: 2.5rem`.
  - "Sonraki 30 gün" kartının stili: kesik çerçeve, mavi yazı, fareyle üstüne gelince açık mavi zemin.
  - Şerit ilk çizildiğinde iki ok da gizlidir. Betik kaydırma konumunu ölçünce gerekeni gösterir.

**Kararlar ve nedenleri**

- **Ekleme, sayfa değiştirme değil.** "Sonraki 30 gün" günleri şeridin sonuna ekler, şeridi yenisiyle değiştirmez. Seçili gün ve önceki günler aynı satırda kalır, kullanıcı geri kaydırarak karşılaştırabilir.
- **En çok 360 gün.** Sefer oluşturmada ileri tarih sınırı yok. Arayüz bir sınır koymasaydı düğme sonsuza kadar boş aralıklar isterdi. Bir yıl, otobüs tarifelerinin planlandığı süreden çok fazla.
- **API değişmedi.** "Bir sonraki seferli gün" gibi bir alan istekleri azaltırdı ama sözleşmeyi değiştirirdi. Mevcut `from`/`days` yetiyor.
- **Ok düğmeleri sekme sırasına girmedi.** Klavye kullanıcısı için Tab ve artık ok tuşları var. Odaklanabilir oklar uçlarda gizlendiğinde odağı kaybettirirdi.
- **Boş aralıkta şerit yerinde kalır.** İlk denemede boş bir aralıktan sonra şerit seçili güne geri atlıyordu, çünkü her başarılı yüklemede "seçili günü ortala" bayrağı açılıyordu. Artık bu bayrak yalnızca yeni güzergâhta ve adresteki günü kapsayan yüklemede açılıyor. Tarayıcı doğrulamasında bulundu ve düzeltildi.
- **Aralık hesabı ayrı bir sınıfta.** Pencere büyütme, adresteki günü kapsama ve 60 günlük parçalara bölme birim testiyle denenebilsin diye `TripDateWindow`'dadır.

## Eklenen paketler

Yok (2. turda da).

## Testler

**Entegrasyon** (`tests/BusTicket.IntegrationTests/Trips/TripDatesTests.cs`, 17 test). Her test kendi güzergâhını kullanır.

- **Sayı, en düşük fiyat ve boş koltuk:**
  - Aynı gün iki sefer (₺600 ve ₺450,50), başka gün bir sefer.
  - Ters yöndeki sefer sayılmaz.
  - Alınan bir koltuk toplamdan düşer.
- **Aramayla aynı:**
  - İki firmanın seferleri, üç gün.
  - Her gün için arama ucunun toplamı, en düşük fiyatı ve boş koltuk toplamı şeritle aynı.
- **İstanbul günü:**
  - 00:30 ve 23:30 seferleri aynı İstanbul günündedir ama UTC'de farklı günlerdir. Tek gün olarak gelirler.
- **Aralık:**
  - Varsayılan bugünden 30 gün: 29. gün var, 30. gün yok.
  - `from` ile 30. gün gelir. `days=60` ile 45. gün de gelir.
- **Dolu gün:** listelenir, boş koltuk 0.
- **İptal edilen ve kalkmış seferler:**
  - İptal edilen gün listede yok.
  - Saat iki gün ileri alınınca, aralık gerçek bugünden başlasa bile kalkmış sefer düşer.
- **Pasif firma:** seferleri düşer.
- **Geçersiz sorgu `400 validation_failed`** (9 durum): aynı şehir, eksik varış, 0 ve 82 numaralı il, `days=0`, `days=61`, `from=1999-12-31`, `from=9999-12-31`, `from=yarin`.
- **Seferi olmayan güzergâh:** boş liste.

**Testin başarısız olabildiğinin gösterilmesi:** Gruplama geçici olarak UTC gününe çevrildi (`DateOnly.FromDateTime(t.DepartureUtc)`). `Days_are_istanbul_calendar_days` "Assert.Single() Failure: The collection contained 2 items" ile kaldı. Kod geri alındı.

**Web** (`tests/BusTicket.Web.Tests/TripDateCardTests.cs`, 12 test):

- Kartın metni ve ekran okuyucu adı.
- "Bugün", "Yarın", "Per", "Paz".
- Dolu günde "Dolu" ve "hepsi dolu".
- Bağlantı adresi.
- `MoneyShort`: ₺650, ₺1.300, ₺499,90, ₺0,50.

**Web, 2. tur** (`tests/BusTicket.Web.Tests/TripDateWindowTests.cs`, 12 test):

- İlk pencere: bugünden 30 gün, uçları dahil/hariç doğru.
- 30'ar gün büyür, 360'ta durur, `CanGrow` kapanır.
- Düğmenin aralık metni: "7 Oca – 5 Şub" ve "7 Ocak – 5 Şubat 2027".
- Adresteki gün (8 durum): 0, 29, 30, 59, 75 ve 359 gün sonrası tam adımlarla kapsanır. 360 gün sonrası ve geçmiş bir gün pencereyi değiştirmez.
- İstekler 60 günlük parçalara bölünür: 120 günlük pencere baştan iki istekle, 30 gün yüklüyken 60 + 30 günle istenir. Hepsi yüklüyse istek yok.

Toplam: **764 test** (ilk turda 752, Faz 9: 723), hepsi yeşil. Derleme uyarısız.

**Tarayıcıda doğrulama** (demo verisi, `http://localhost:5091`):

- **Uç:** `GET /api/trips/dates?originCityId=34&destinationCityId=6` demo seferlerinin günlerini, ₺650 ve 30 boş koltukla döndü.
- **Ana sayfa:**
  - Şehir seçilmeden ipucu görünüyor.
  - İstanbul → Ankara seçilince 14 gün listeleniyor: "Yarın 9 Ara · 1 sefer · ₺650".
- **Sonuç sayfası (1440×900):**
  - `tarih=2026-12-15` ile açılınca 15 Aralık seçili ve ortada, iki uçta ok var.
  - 17 Aralık kartına tıklayınca adres, başlık, seçili kart ve liste değişti. Şerit sona geldiği için sağ ok gizlendi.
  - Sol ok şeridi başa kaydırdı ve gizlendi.
- **Ankara → İstanbul:** "3 sefer · ₺540". Listede ₺650, ₺540, ₺590.
- **Boş güzergâh** (Adıyaman → Ağrı) ve **aynı şehir:** doğru metinler.
- **375×812 (telefon):**
  - Alanlar alt alta, değiştirme düğmesi dikey.
  - Şerit parmakla kayıyor, seçili gün ortada.
  - Sayfa 375 pikselde kalıyor.
- **Karanlık tema:** şerit ve kartlar doğru renklerde.
- **Konsol:** hata yok.

**Tarayıcıda doğrulama, 2. tur** (`http://localhost:5090`). Firma yöneticisiyle API üzerinden üç sefer eklendi: İstanbul → Ankara 20 Ocak (₺720) ve 15 Mart (₺610), Adıyaman → Ağrı 25 Ocak (₺480).

- **İstanbul → Ankara, 10 Aralık:**
  - Şeridin sonunda "Sonraki 30 gün: 7 Ocak – 5 Şubat 2027" kartı var.
  - Tıklayınca 20 Ocak (₺720) eklendi, odak ona geçti, başlık "Önümüzdeki 60 gün" oldu.
  - İkinci tıklamada "6 Şubat – 7 Mart 2027 arasında da satışta sefer yok." yazdı. Şerit yerinde kaldı, odak düğmede kaldı.
  - Üçüncü tıklamada 15 Mart geldi ve odak ona geçti.
- **Klavye:** 15 Mart'tan sol ok 20 Ocak'a, Home ilk güne (şerit başa kaydı), End "Sonraki 30 gün" kartına götürdü.
- **Adresle uzak gün:** `tarih=2027-03-15` ile açılınca şerit 120 güne uzadı, 15 Mart seçili. Şerit sona dayalı olduğu için tam ortalanamadı.
- **Adıyaman → Ağrı:** boş durum metni ve yanında kart var. Tıklayınca 25 Ocak geldi ve odak ona geçti.
- **375×812, dokunmatik:** iki ok da görünüyor (32 px), seçili gün ortada, sayfa 375 pikselde.
- **Not:** Önizleme bölmesi arka planda kare çizmediği için kaydırma olayları ancak ekran görüntüsünden sonra işledi. Okların uçlarda gizlenmesi kare çizildikten sonra doğru değerdeydi.

## Varsayımlar

- **Pencere bugünden 30 gün**, "Sonraki 30 gün" ile 30'ar gün uzar, en çok 360 gün. Adres elle 360 günden ötesine açılırsa sonuçlar yine gelir, şeritte seçili kart olmaz.
- **"Bugün", "Yarın" ve aralığın başı tarayıcının saatinden** Türkiye saatine çevrilerek hesaplanır. 2. turdan beri istemci `from`'u her zaman kendisi gönderir, çünkü parçaların birbirine eklenmesi için aralığın başını bilmesi gerekir. Cihaz saati bir gün ilerideyse bugünün kalan seferleri şeritte görünmez, aramada görünür. Kalkmış seferleri sunucu her durumda dışarıda bırakır.
- **Dolu gün tıklanabilir.** Arama dolu seferleri de listelediği için kart o günün sonuçlarını açar.
- **Sonuç sayfasında güzergâh değiştirmek.** Yeni güzergâhın günleri şeritte görünür. Bir gün seçilene kadar altta eski güzergâhın sonuçları kalır.
- **Fiyat kartta kısa yazılır** (₺650). Sonuç listesindeki tam biçim (₺650,00) değişmedi.
- **Seferi olmayan günler cevapta yoktur.** Boş günleri istemci üretmez, şerit yalnızca seferi olan günleri gösterir.

## Bilinen eksikler ve notlar

- **İlk turdaki iki eksik 2. turda kapandı:** "Sonraki 30 gün" var, oklar her cihazda görünüyor.
- **Boş aralıkları tek tek geçmek gerekir.** Seferi seyrek bir güzergâhta sonraki seferli güne ulaşmak birkaç tıklama alabilir. Bunu tek istekte çözmek API'ye "sonraki seferli gün" bilgisi eklemeyi gerektirir.
- **Görünür kaydırma çubuğu yok.** Oklar, parmak, Tab ya da ok tuşları kullanılır.
- **Önbellek yok.** Her güzergâh değişiminde küçük bir istek gider. Aynı güzergâha dönüldüğünde de yeniden istenir.
- **Blazor bileşen testleri yok.** PLAN §11 gereği. Şerit `docs/demo.md` 1. bölümle elle denenir.
