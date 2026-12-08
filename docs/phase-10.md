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

## Eklenen paketler

Yok.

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

Toplam: **752 test** (Faz 9: 723), hepsi yeşil. Derleme uyarısız.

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

## Varsayımlar

- **Pencere bugünden 30 gün.** Sonuç sayfası da aynı pencereyi gösterir. Adrese elle bu pencerenin dışında bir tarih yazılırsa sonuçlar yine gelir, şeritte seçili kart olmaz.
- **"Bugün" ve "Yarın" tarayıcının saatinden** Türkiye saatine çevrilerek hesaplanır. Aralığı ise sunucu kendi saatiyle belirler. Cihaz saati çok yanlışsa etiket bir gün kayabilir, listelenen günler değişmez.
- **Dolu gün tıklanabilir.** Arama dolu seferleri de listelediği için kart o günün sonuçlarını açar.
- **Sonuç sayfasında güzergâh değiştirmek.** Yeni güzergâhın günleri şeritte görünür. Bir gün seçilene kadar altta eski güzergâhın sonuçları kalır.
- **Fiyat kartta kısa yazılır** (₺650). Sonuç listesindeki tam biçim (₺650,00) değişmedi.
- **Seferi olmayan günler cevapta yoktur.** Boş günleri istemci üretmez, şerit yalnızca seferi olan günleri gösterir.

## Bilinen eksikler ve notlar

- **30 günden ötesine gezinme yok.** Uç `from` ve `days` ile hazır, arayüzde "sonraki günler" düğmesi yok.
- **Görünür kaydırma çubuğu yok.** Fareli ekranda oklar, dokunmatik ekranda parmak, klavyede Tab kullanılır. Yatay tekerleği olmayan bir fareyle oklar gerekir.
- **Önbellek yok.** Her güzergâh değişiminde küçük bir istek gider. Aynı güzergâha dönüldüğünde de yeniden istenir.
- **Blazor bileşen testleri yok.** PLAN §11 gereği. Şerit `docs/demo.md` 1. bölümle elle denenir.
