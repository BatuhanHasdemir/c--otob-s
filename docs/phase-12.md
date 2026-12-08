# Faz 12 — Arama kutusu: seferi olan iller, takvim ve Bugün/Yarın

Bu faz PLAN.md'de yoktu, sonradan istendi: "nereden ve nereye alanlarının yanına çarpı işareti koy ayrıca nereden bölümünden bir il seçtikten sonra sadece nereye bölümünde sefer olan iller çıksın aynı şekilde kullanıcı önce nereye bileti seçerse nereden alanında sadece sefer olan iller gözüksün bir de kenarda seçili tarihi gösteren bir buton üzerine basınca açılan bir takvim ve kenarda ise bugun yarın butonları".

- Değişenler: Contracts, Application, API, Web, testler ve belgeler.
- Veri modeli değişmedi, migration yok. Yeni paket yok.
- PLAN.md'ye dokunulmadı. Arama, satın alma ve iade kuralları değişmedi.

## Faz başında alınan kararlar

İstekte açık olmayan dört nokta soruldu. Seçilenler:

1. **Arama akışı:** Faz 10'da tarih alanı ve arama düğmesi kaldırılmıştı, şehirler seçilince altta seferli günler şeridi çıkıyordu. Şimdi form şöyle: Nereden, Nereye, tarih (varsayılan bugün), Bugün/Yarın ve **Sefer ara** düğmesi. Şeritteki bir güne tıklamak yine o günü doğrudan açar. Ana sayfada şehir seçmek haritayı günceller, sayfadan ayrılmaz.
2. **Gün şeridi:** Takvimle birlikte kalır. Şerit seferli günleri fiyatlarıyla gösterir, takvim herhangi bir günü seçtirir.
3. **Takvimde seferi olmayan günler:** Seçilebilir. Seferi olan günler noktayla işaretlenir. Seferi olmayan gün seçilirse sonuç sayfası "sefer yok" der.
4. **İl listeleri:** Hep yalnızca seferi olan iller listelenir. Diğer alan boşken Nereden yalnızca seferi olan kalkış illerini, Nereye yalnızca varış illerini listeler. Biri seçilince öbürü yalnızca ona bağlı illere iner. Bunun için gelecekteki bütün satıştaki seferler sayılır, dolu olanlar da.

Çarpı işareti için karar gerekmedi. MudBlazor'un `Clearable` özelliği bir il seçilince alanın içinde küçük, gri bir × çiziyordu ama fark edilmiyordu. Daha görünür hâle getirildi ve ekran okuyucu adı Türkçeleştirildi.

## Akış ve nedeni

1. Sayfa açılınca form `GET api/trips/connections` ile satıştaki rotaları bir kez ister ve 5 dakika saklar.
2. Kullanıcı **Nereden**'e tıklar. Liste seferi olan kalkış illerini gösterir. Yazdıkça Türkçe harfe duyarsız süzülür (Faz 5'teki `CitySearch`).
3. Bir kalkış seçilince **Nereye** listesi yalnızca o ilden seferi olan illere iner. Önce varış seçilirse **Nereden** listesi yalnızca oraya seferi olan illere iner.
4. Kullanıcı tarihi seçer:
   - **Bugün** ya da **Yarın** düğmesiyle,
   - ya da **Tarih** alanına tıklayıp takvimden.
   İki il seçiliyse takvim gösterdiği ayın seferli günlerini `GET api/trips/dates` ile ister ve onlara nokta koyar.
5. **Sefer ara** sonuç sayfasını açar (`seferler?kalkis=…&varis=…&tarih=…`). Şeritteki bir gün de aynı adrese gider.

Neden böyle:

- **Seçimden önce süzmek:** Seferi olmayan bir rotayı seçip boş sonuçla karşılaşmayı baştan önler.
- **Tek uç, istemcide süzme:** Rotaların hepsi bir istekte gelir (demo verisinde 4 kalkış, 16 rota; en kötü durumda 81 × 80 çift, kalkışa göre gruplanmış). Böylece harf yazdıkça sunucuya gidilmez, iki yönlü süzme de aynı veriden yapılır.
- **Aramayla aynı kural:** Uç aramanın `BookableTrips` kuralını kullanır. Böylece listede görünen her rota en az bir günde aramada sefer verir. Gün sınırı ve boş koltuk şartı yoktur, çünkü arama da dolu seferleri gösterir.
- **Süzme yalnızca arayüz kolaylığı:** Sunucu her aramayı yine kendi kuralıyla yapar. Rotalar yüklenemezse listeler boş kalır ve bunu yazar (2. turda değişti, ilk sürümde 81 il gösteriliyordu).

## Ne yapıldı

### Sunucu

- **`Contracts/Trips/TripContracts.cs`:** `RouteConnectionDto(int OriginCityId, IReadOnlyList<int> DestinationCityIds)`.
- **`Application/Trips/TripSearchService.cs`:** `GetConnectionsAsync`:
  - `BookableTrips(now)` üzerinde `Select(OriginCityId, DestinationCityId).Distinct()` çalıştırır. Sorgu SQL'de çalışır.
  - Çiftleri bellekte kalkışa göre gruplar. Kalkışlar ve varışlar artan kimlik sırasındadır.
- **`Api/Controllers/TripControllers.cs`:** `GET api/trips/connections`, anonim. Parametresi olmadığı için 400 dönmez.

### İstemci

- **`Api/BusTicketApi.cs`:** `GetRouteConnectionsAsync`.
- **`Api/RouteNetworkCache.cs` (yeni):**
  - Cevabı `RouteNetwork` olarak 5 dakika tutar (`TimeProvider` ile).
  - Hata cevabını tutmaz, bir sonraki çağrı yeniden dener.
  - `Program.cs`'te tekil olarak kayıtlıdır.
- **`Ui/RouteNetwork.cs` (yeni):**
  - `Origins(cities, destinationId)` ve `Destinations(cities, originId)` listelenecek illeri verilen sırada döndürür. `Connects(origin, destination)` bir rotanın satışta olup olmadığını söyler.
  - `EmptyNote` boş listenin metnini verir: "Van'a satışta sefer yok.", "Van'dan satışta sefer yok.", "Yazdığınıza uyan, seferi olan bir il yok.".
  - Kalkışı ile varışı aynı olan çift yok sayılır. Sunucu böyle bir sefere zaten izin vermez.
- **`Ui/TurkishGrammar.cs`:** `Dative` ("Ankara'ya", "İzmir'e", "Muş'a", "Rize'ye"), Faz 11'deki `Ablative`'in eşi.
- **`Ui/SearchDate.cs` (yeni):**
  - `Initial`: formun ilk günü. Adresteki gün geçmişse ya da takvimin dışındaysa bugündür.
  - `LastDay`: takvimin son günü, gün şeridinin ulaştığı 360. gün.
  - `MonthRequest`: bir ay için `api/trips/dates`'e sorulacak aralık (bugünden ya da ayın 1'inden ay sonuna).
  - `DayClass`: takvim gününün işaret sınıfı (`trip-day`, dolu günlerde `trip-day--full`).
- **`Components/TripDayPicker.razor` (yeni):**
  - `MudDatePicker`, `PickerVariant.Inline`, salt okunur alan olarak çalışır. Alan "16 Aralık 2026 Çar" biçimini gösterir. Tıklanınca takvim açılır, gün seçilince kapanır (`AutoClose`).
  - Hafta pazartesiyle başlar. Takvim bugünden `LastDay`'e kadardır.
  - `PickerOpened` ve `PickerMonthChanged` gösterilen ayın günlerini yükler. Her ay rota başına bir kez istenir.
  - Rota değişince işaretler silinir. Eski rotanın geç gelen cevabı bir sürüm sayacıyla atılır.
  - Takvimin altında açıklama durur: "Seferi olan gün" / "Hepsi dolu". Şehirler seçilmemişse ya da yükleme sürüyorsa bunu söyler.
  - Yanında **Bugün | Yarın** düğmeleri (`role="group"`, `aria-pressed`) vardır.
- **`Components/SearchForm.razor`:**
  - İki listenin `SearchFunc`'ı `RouteNetwork` ile süzer. Boş listede `NoItemsTemplate` nedenini yazar.
  - Formun günü `_date`'tir. Yalnızca adresteki gün değişince sıfırlanır, böylece yeniden çizimde kullanıcının seçimi korunur.
  - **Sefer ara** iki il seçili ve farklıysa sonuç adresine gider. Değilse eksik alan kırmızı olur ve "Aramak için kalkış ve varış şehrini seçin." uyarısı çıkar.
  - Gün şeridi artık formun gününü işaretler (`Selected="_date"`).
- **`Ui/TurkishMudLocalizer.cs` (yeni):** MudBlazor'un kendi düğmelerinin ekran okuyucu adlarını Türkçeleştirir:
  - × → "Temizle"
  - takvimin okları → "Önceki ay" / "Sonraki ay"
  - tarih alanının simgesi → "Takvimi aç"
  - sayfalayıcı ve kapatma düğmeleri
  Çeviri yoksa MudBlazor'un İngilizce metni kalır. `Program.cs`'te `MudLocalizer` olarak kayıtlıdır.
- **`wwwroot/css/app.css`:**
  - **Yerleşim:** Geniş ekranda tek satır: Nereden ⇄ Nereye | Tarih, Bugün/Yarın, Sefer ara. 1200 pikselin altında tarih ve düğme ikinci satıra iner. 600 pikselin altında tarih tam satırdır, altında Bugün/Yarın ile Sefer ara yan yana durur. `.day-picker` burada `display: contents` olur, böylece parçaları düğmeyle aynı satırlara yerleşir.
  - **×:** Yuvarlak, renkli zeminli, 28 piksel. Üzerine gelince marka rengine döner, basılınca hafifçe küçülür.
  - **Bugün | Yarın:** Alan yüksekliğinde (56 px) tek bir kontrol. Seçili olan marka renginde.
  - **Takvim:** Seferli günün altında 5 piksellik yeşil nokta, dolu günde gri nokta. Seçili günde nokta yazı rengini alır.
- **Metinler:** Ana sayfanın "Nasıl çalışır?" adımı ve sonuç sayfasının boş durum metinleri yeni akışa göre güncellendi.

## Uçtan uca iz: Nereden'e tıklamaktan sonuçlara

1. **Sayfa:** `Pages/Home.razor` → `<SearchForm OriginCityId=… DestinationCityId=… RouteChanged="SetRoute" />`. `SearchForm.OnParametersSetAsync` formun gününü `SearchDate.Initial(null, bugün)` ile bugüne kurar, illeri `CityCache`'ten alır.
2. **Liste açılır:** Kullanıcı **Nereden**'e tıklar. `MudAutocomplete` `SearchOriginsAsync("")`'i çağırır.
   - `RouteNetworkCache.GetAsync()` ilk çağrıda `BusTicketApi.GetRouteConnectionsAsync()` ile `GET api/trips/connections` ister.
   - API'de `TripsController.Connections` → `TripSearchService.GetConnectionsAsync` çalışır. `BookableTrips(clock.UtcNow)` aktif firmanın, kalkışı gelecekte olan `Scheduled` seferleridir (firma izolasyon filtresi bilinçli olarak kapalıdır). EF bunu `SELECT DISTINCT OriginCityId, DestinationCityId` sorgusuna çevirir, SQLite sonucu döner.
   - Servis çiftleri kalkışa göre gruplar: `[{originCityId: 6, destinationCityIds: [7, 34, 35, 55, 61]}, …]`. Cevap JSON olarak döner.
   - İstemcide `RouteNetwork.From` iki sözlük kurar (kalkış → varışlar, varış → kalkışlar). `Origins(cities, null)` seferi olan kalkış illerini döner: Ankara, İstanbul, İzmir, Trabzon. `CitySearch.Filter` metne göre süzer.
3. **Kalkış seçilir:** Kullanıcı Ankara'yı seçer.
   - `SetOrigin` → `ReportAsync`: Home'daki `_route` güncellenir, harita (Faz 11) Ankara'nın bu haftaki rotalarını çizer.
   - **Nereye** açılınca `SearchDestinationsAsync` önbellekteki ağdan `Destinations(cities, 6)` ister: Antalya, İstanbul, İzmir, Samsun, Trabzon.
4. **Varış seçilir:** Kullanıcı İstanbul'u seçer.
   - `SearchForm` `<TripDateStrip … Selected="_date" />` çizer, şerit Faz 10'daki gibi `GET api/trips/dates` ile günleri yükler.
   - `TripDayPicker` yeni rotayı (6, 34) görür ve eski işaretleri siler.
5. **Takvim:** Kullanıcı **Tarih** alanına tıklar.
   - `PickerOpened` → `ShowSelectedMonthAsync` → `LoadMonthAsync(Aralık)`.
   - `SearchDate.MonthRequest` bugünden ay sonuna kadar olan aralığı verir: 8 Aralık, 24 gün.
   - `GET api/trips/dates?originCityId=6&destinationCityId=34&from=2026-12-08&days=24` gelen günleri `_tripDays`'e koyar.
   - MudBlazor her gün için `AdditionalDateClassesFunc` → `SearchDate.DayClass` çağırır, seferli günlere `trip-day` sınıfı (yeşil nokta) eklenir.
6. **Gün seçilir:** Kullanıcı 16'yı seçer.
   - `PickAsync` → `ValueChanged` → `SearchForm.SetDate` formun gününü değiştirir.
   - Takvim kapanır, alan "16 Aralık 2026 Çar" yazar. Şerit 16 Aralık kartını çerçeveyle işaretleyip ortalar.
7. **Arama:** Kullanıcı **Sefer ara**'ya basar.
   - `Search` → `NavigationManager.NavigateTo(TripDateCard.SearchHref(6, 34, 16 Aralık))` → `seferler?kalkis=6&varis=34&tarih=2026-12-16`.
   - `Pages/Search.razor` `GET api/trips?…&date=2026-12-16` ile o günün seferlerini listeler (Faz 5). Sayfanın `SearchForm`'u aynı rota ve günle açılır.

## Kararlar ve nedenleri

- **Ayrı uç, haftalık uç değil:** `GET api/trips/routes` yalnızca bu haftayı ve boş koltuklu seferleri sayıyor, tek bir kalkış için çalışıyor. Arama kutusu ise aramanın bulabileceği her rotayı bilmeli, iki yönden de süzebilmeli.
- **Uç kalkışa göre gruplar:** Düz bir çift listesi en kötü durumda 6 480 nesne olurdu. Gruplu hâli aynı bilgiyi çok daha küçük taşır.
- **5 dakikalık önbellek:** Rotalar sık değişmez ama firma uygulama açıkken sefer ekleyip iptal edebilir. Sayfalar arasında gezerken yeniden istek gitmez, eskime en çok 5 dakika sürer.
- **MudBlazor'un tarih seçicisi:** Tıklanınca açılan takvim, klavye ile gezinme, ay ve yıl geçişi, Türkçe ay ve gün adları, en erken ve en geç gün hazır geliyor. Seferli günler `AdditionalDateClassesFunc` ile yalnızca bir CSS sınıfıyla işaretlendi. Özel bir takvim bileşeni yazılmadı.
- **Tarih alanı diğer alanlar gibi:** Kullanıcı "seçili tarihi gösteren bir buton" istedi. Çerçeveli, etiketli ve takvim simgeli bir alan hem düğme gibi davranır (her yerine tıklanınca takvim açılır, elle yazılmaz) hem de Nereden ve Nereye ile aynı görünür.
- **Bugün/Yarın yalnızca günü seçer:** Arama **Sefer ara** ile başlar (karar 1). Böylece önce tarih, sonra şehir seçen kullanıcı da yarım bir arama başlatmaz.
- **Şerit formun gününü işaretler:** Takvimden ya da Bugün/Yarın'dan seçilen gün şeritte de görünür ve fiyatı okunur. Sonuç sayfasında bu gün sayfanın günüyle başlar.
- **Yer değiştirme serbest:** ⇄ seferi olmayan bir yönü de kurabilir (İstanbul → Trabzon var, Trabzon → İstanbul yok). Bu durumda gün şeridi "sefer yok" der. Düğmeyi o yönde devre dışı bırakmak, neden çalışmadığını anlatmadan bir seçeneği gizlerdi.
- **MudBlazor metinlerinin Türkçeleştirilmesi:** İstek × düğmesini anıyordu, düğmenin ekran okuyucu adı "Clear" idi. MudBlazor'un çeviri noktası (`MudLocalizer`) ile yalnızca düğme adları çevrildi, ek paket gerekmedi.

## Eklenen paketler

Yok.

## Testler

Toplam 912 test, hepsi yeşil (önceki 874 + 38). Derleme uyarısız.

- **Entegrasyon (`IntegrationTests/Trips/TripConnectionTests.cs`, 4 test):**
  - Her kalkış seferlerinin gittiği yerleri listeler: aynı rotanın birden çok seferi tek kez, 90 gün sonraki sefer ve bütün koltukları dolu sefer de sayılır.
  - İptal edilmiş, kalkmış ve pasif firmanın seferleri sayılmaz. Saat ilerletilip tek seferi kalkan il kalkış listesinden düşer.
  - Listelenen rotanın seferi aramada bulunur.
  - Uç giriş gerektirmez.
- **Web birim (`Web.Tests/SearchBoxTests.cs`, 34 test):**
  - `RouteNetwork`:
    - Hiç il seçilmemişken iki liste.
    - Kalkış seçilince varışlar, varış seçilince kalkışlar.
    - Rotanın yönü.
    - Kendine dönen çiftin yok sayılması.
    - Boş liste metinleri.
  - `TurkishGrammar.Dative`: 12 il.
  - `SearchDate`:
    - Formun ilk günü: geçmiş ve takvim dışı gün bugüne döner.
    - Takvimin gün şeridiyle aynı yere kadar uzanması.
    - Ay istekleri, son ay dahil.
    - Gün işaretleri.
  - `RouteNetworkCache`: 5 dakika içinde tek istek, süre dolunca yeniden istek, hatanın saklanmaması.
  - `TurkishMudLocalizer`: çevrilen ve çevrilmeyen anahtarlar.
- **Tarayıcıda (seed verisiyle, http profili):**
  - **İl listeleri:**
    - Nereden 4 kalkış ilini gösterdi.
    - İzmir seçilince Nereye yalnızca Ankara ve İstanbul'u gösterdi.
    - Önce Trabzon seçilince Nereden Ankara ve İstanbul'u gösterdi.
    - "Van" yazınca boş liste metni çıktı.
  - **× ve uyarı:**
    - × alanı temizledi, ekran okuyucu adı "Temizle".
    - Eksik şehirle Sefer ara alanı kırmızı yaptı ve uyarıyı gösterdi.
  - **Tarih:**
    - Yarın düğmesi alanı ve şeritteki kartı birlikte değiştirdi.
    - Takvimde 9–22 Aralık noktalıydı, 1–7 Aralık seçilemiyordu.
    - 16 seçilince takvim kapandı ve Sefer ara `seferler?kalkis=35&varis=34&tarih=2026-12-16` adresini açtı ("1 sefer bulundu").
  - **Ekran boyutları ve temalar:** 1280, 768 ve 375 piksel genişlikte, sabah ve gece temalarında yerleşim denetlendi. Telefonda tarih metninin kesildiği görüldü, düzeltildi.

## Varsayımlar

- **Önbellek:** Rotalar istemcide 5 dakika saklanır.
- **Yüklenemeyen rotalar:** İlk sürümde listeler sessizce 81 ili gösteriyordu. 2. turda bu kaldırıldı, bkz. aşağıda.
- **Formun ilk günü:** Adresteki gün geçmişse ya da takvimin dışındaysa form bugünle açılır. Sonuç sayfasının başlığı adresteki günü göstermeye devam eder.
- **Takvimin sınırı:** Takvim bugünden gün şeridinin sınırı olan 360. güne kadardır.
- **Alanın biçimi:** "16 Aralık 2026 Çar". Yıl yazılır, çünkü takvim bir yıla kadar ileri gider.
- **Önce gelen il listesi kuralı:** Bir alan doluyken öbür listede yalnızca ona bağlı iller çıkar. Başka bir kalkış seçmek için önce varış × ile temizlenir.
- **Harita seçimleri değişmedi:** Haritada seferi olmayan bir ile tıklamak onu yine kalkış yapar (Faz 11). Varış listesi o zaman "…'dan satışta sefer yok." der. (2. turdan sonra demo verisinde her ilin seferi var. Kalkışa yeniden tıklamak artık seçimi kaldırır.)
- **Yer değiştirme:** ⇄ seferi olmayan yönü de kurabilir. Gün şeridi bunu söyler.

## Bilinen eksikler ve notlar

- **Takvimdeki noktalar yalnızca görseldir.** Ekran okuyucu seferli günleri gün şeridinden öğrenir. Takvim yalnızca gösterdiği ayı ve yalnızca iki il seçiliyken işaretler.
- **Eskimiş liste:** İl listeleri 5 dakikaya kadar eski kalabilir. Bu sürede iptal edilen bir rota listede görünür, araması "sefer yok" der.
- **Sayılı metinler:** MudBlazor'un sayı taşıyan birkaç metni (sayfalayıcının "Page {0}") İngilizce kalır.
- **Büyük veri:** `GET api/trips/connections` gün sınırı olmadan `DISTINCT` sorgusu yapar. Büyük bir sefer tablosunda indeks ya da sunucu önbelleği gerekebilir.
- **Gizli tarayıcı paneli:** Doğrulama sırasında tarayıcı paneli gizliydi. Açılır kutuların konumu ve geçişleri orada donar. Takvimin görüntüsü panel ekranda değilken yarı saydam yakalandı, bu bir test ortamı durumudur.

## 2. tur: her ile sefer, boş liste ve haritada seçimi kaldırma

İki istek geldi:

- "her ile en az birtane sefer koy ve sana diyorum ki eğer sefer yoksa nereye bölümünde o iller listelenmesin"
- "bir de haritada ilk tıkladığım alanın üstüne bir daha tıklarsam seçimi iptal etmeli"

### Neden seferi olmayan iller görünmüştü

Kullanıcının sekmesi, web sunucusu Faz 12 için yeniden başlatılmadan önce yüklenmişti. Bu eski sürüm `GET api/trips/connections` hiç çağırmıyor ve 81 ili listeliyordu. Sayfa yenilenince yeni sürüm gelir. Bunun dışında yeni sürümde iki açık bulundu ve kapatıldı:

1. Rotalar yüklenemezse listeler 81 ili gösteriyordu.
2. Bir liste açık kalırken öbür alanın ili değişirse (tarayıcı panelinde Nereye listesi açıkken Nereden'den Van seçildi), açık liste eski illeri göstermeye devam ediyordu. Kapatılıp açılınca doğru listeyi gösteriyordu.

### Ne yapıldı

- **Demo verisi (`Infrastructure/Persistence/Seed/DemoCatalog.cs`):**
  - Ana güzergâhların tek yönlü uçlarına dönüş eklendi: Eskişehir → İstanbul, Antalya → Ankara, Bursa → İstanbul, Çanakkale → İstanbul, Samsun → Ankara. Hepsi gidişi yapan otobüsle, aynı gün döner.
  - **Bölgesel hatlar:** Ana güzergâhlarda olmayan 72 ilin her biri en yakın merkeze bağlandı (`RegionalLine(Hub, Province, Minutes)`). Merkezler: Ankara, İstanbul, İzmir, Bursa, Eskişehir, Antalya, Samsun, Trabzon ve zincirle Konya, Kayseri, Malatya, Elazığ, Adana, Gaziantep, Diyarbakır, Zonguldak, Erzurum, Kars, Van. Hatlar bölgeye göre üç firmaya dağıtıldı: Anadolu Ekspres 32, Ege Yıldızı 18, Karadeniz Hatları 22 hat. Tam liste README'de.
  - Her hatta bir otobüs var. Merkezden 07:00, 08:30, 10:00, 11:30 ya da 13:00'te (sırayla) kalkar, varıştan bir saat çeyrek sonra sonraki çeyrek saatte döner (`ReturnAfter`). En uzun hat 7 saat (Ankara → Adana) olduğu için dönüş sonraki günün kalkışından önce biter, çakışma olmaz.
  - Fiyat ₺150 artı dakika başına ₺1,10, ona yuvarlanır (`RegionalFare`). Her firmanın her altıncı hattında merkezden kalkan sefer indirimlidir, indirimsiz fiyat %20 yüksektir. Böylece haritada ana güzergâhlardan uzakta da indirim görünür.
  - Toplam: 87 otobüs, günde 167 sefer, 14 günde 2.338 sefer. 17 günlük sefer indirimli. Firma, otobüs tipi ve hesap sayısı değişmedi.
- **Boş liste (`Components/SearchForm.razor`, `Ui/RouteNetwork.cs`):** Rotalar yüklenemezse liste boş döner ve `RouteNetwork.UnavailableNote` yazar: "Seferi olan iller yüklenemedi. Listeyi yeniden açın ya da sayfayı yenileyin." Önbellek hatayı tutmadığı için listenin sonraki açılışı yeniden sorar.
- **Açık listenin yenilenmesi (`SearchForm.razor`):** İki listenin açık olup olmadığı `OpenChanged` ile izlenir. `OnAfterRenderAsync` kalkış ya da varışın değiştiğini görünce öbür alanın açık listesini MudBlazor'ın `OpenMenuAsync` yöntemiyle yeniler ("açıksa listeyi yeniler"). Yalnızca öbür alanın listesi yenilenir, çünkü seçim yapılan liste o anda kapanmaktadır.
- **Haritada seçimi kaldırma (`Ui/MapClick.cs` yeni, `Components/RouteExplorer.razor`, `Components/TurkeyMap.razor`, `app.css`):**
  - `MapClick.OnProvince`: kalkış yoksa tıklanan il kalkış olur. Kalkışa yeniden tıklamak seçimi tamamen kaldırır (`RoutePick(null, null)`), varış da gider. Seçili varışa yeniden tıklamak bütün rotalara döner (Faz 11'deki gibi). Başka bir il varış olur.
  - `MapClick.OnPin`: "Kalkış" etiketine tıklamak da seçimi kaldırır. Seçili varışın etiketi bir şey yapmaz, fiyatı okumak için tıklayan seçimini kaybetmez.
  - Kalkış ilinin üzerinde "… · Seçimi kaldırmak için yeniden tıklayın" ipucu (SVG `title`) ve kalkış etiketinde aynı ipucu görünür, etiketin imleci artık el işaretidir.

### Uçtan uca iz: haritada kalkışa yeniden tıklamak

1. `TurkeyMap.razor`: ilin `<path>` öğesi `@onclick` ile `OnProvinceClick`'i il kimliğiyle çağırır.
2. `RouteExplorer.PickProvinceAsync`: `MapClick.OnProvince(OriginCityId, DestinationCityId, city)` sonucunu `RouteChanged` ile bildirir. Kalkışa tıklandığı için sonuç `RoutePick(null, null)`.
3. `Pages/Home.razor` `SetRoute`: `_route`'u boşaltır ve iki bileşene yeni parametreleri verir.
4. `SearchForm.OnParametersSetAsync`: yeni rota sayfanınkinden farklı olduğu için iki alanı boşaltır.
5. `RouteExplorer.OnParametersSetAsync`: kalkış yok, rota ve fiyat isteklerini sıfırlar. `RouteMapView.Build` boş görünüm üretir. Harita yayları siler ve "Haritadan kalkış şehrinizi seçin" der, liste "Bu hafta nereye gidebilirsiniz?" açıklamasına döner.
6. Sunucuya istek gitmez.

### Kararlar ve nedenleri

- **Merkezli ağ:** Her ili büyük şehirlere bağlamak yerine en yakın merkeze bağlandı. Süreler kısa kalır, tek otobüs her gün gidip dönebilir. İstanbul ve Ankara'nın haritası da 81 yaya boğulmaz (İstanbul 16, Ankara 20 varış).
- **Mevcut firmalar:** Yeni bir firma eklenmedi. Bölgesel hatlar bölgeye göre üç firmaya dağıtıldı. Böylece demo hesapları ve belgelerdeki firma listesi aynı kaldı.
- **Mevcut otobüs tipleri:** Bölgesel hatlar firmanın mevcut tipini kullanır (Suit, Standart, Ekonomi). Yeni tip, testlerdeki tip listesini ve koltuk düzeni anlatımını gereksiz yere değiştirirdi.
- **Her gün:** Bölgesel hatlar da her gün çalışır. Böylece her il haritada "bu hafta" görünür ve gün şeridi her gün sefer gösterir.
- **Kalkışa tıklamak her şeyi kaldırır:** Kalkış olmadan varışın haritada anlamı yoktur. Arama kutusunda yalnızca varışı tutmak isteyen kullanıcı Nereden'in × düğmesini kullanır.

### Testler

Toplam 917 test, hepsi yeşil (önceki 912 + 5). Derleme uyarısız.

- **Entegrasyon (`DemoSeedTests`):**
  - Yeni test: `GET api/trips/connections` 81 ilin hepsini hem kalkış hem varış olarak döner.
  - Sayılar güncellendi: 87 otobüs, `(23 + 2 × 72) × 14` sefer, `(4 + 13) × 14` indirimli sefer, Anadolu Ekspres'in kendi seferleri `(8 + 2 × 32) × 14`.
  - Otobüs çakışması testi yeni hatları da kapsar.
- **Web birim (`SearchBoxTests.cs`, `MapClickTests`, 4 test):** ilk il kalkış, sonraki varış; kalkışa yeniden tıklamak (il ve etiket) seçimi kaldırır; seçili varışa yeniden tıklamak bütün rotalara döner; varışın etiketi onu seçer, seçili varışın etiketi bir şey yapmaz.
- **`TurkeyMapTests`:** İstanbul'un demo haftası testi ana güzergâhların listesiyle kaldı. Açıklaması, bölgesel hatların etiketlerinin noktaya dönebileceğini söyleyecek şekilde düzeltildi.
- **Tarayıcıda (yeni seed, http profili):**
  - Nereden 81 il gösterdi. Van seçilince Nereye yalnızca Bitlis, Erzurum ve Hakkari'yi gösterdi.
  - Nereye listesi açıkken Nereden'den Van seçildi: açık liste hemen Bitlis, Erzurum, Hakkari'ye indi. Nereden'in listesi seçimden sonra kapandı, yeniden açılmadı.
  - Haritada Van seçiliyken Van'a tıklamak seçimi kaldırdı. Ankara → İstanbul seçiliyken Ankara'ya tıklamak ikisini de kaldırdı. "Kalkış Ankara" etiketine tıklamak da kaldırdı.
  - 1280 piksel genişlikte Ankara (20 rota, 4 indirimli) ve İstanbul (16 rota, 5 indirimli) haritaları denetlendi. Etiketler üst üste binmedi.

### Varsayımlar

- **Süreler ve fiyatlar yaklaşıktır.** Süreler kara yolu sürelerinden yuvarlanarak yazıldı, fiyatlar süreden hesaplandı.
- **Plakalar:** Bölgesel hattın otobüsü bağlı ilin plaka koduyla başlar (`18 ABC 401`). Uydurmadır.
- **Zincirleme merkezler:** Bazı merkezler kendileri de bir merkezin hattıdır (Adana Ankara'ya, Gaziantep Adana'ya, Diyarbakır Gaziantep'e, Van Erzurum'a bağlı). Arama yalnızca doğrudan seferi bulduğu için Van'dan İstanbul'a sefer yoktur.
- **İndirim seçimi:** Her firmanın 1., 7., 13. … hattı. Hangi hatların indirimli olduğu README'de kalınla gösterildi.

### Bilinen eksikler ve notlar

- **Demo verisi büyüdü:** 2.338 sefer ve her seferin koltuk kayıtları. Demo verisi testleri (yükleme dahil) bu makinede 15 saniyeden 24 saniyeye çıktı. API'nin ilk açılışındaki yükleme de o kadar uzar. Bu yalnızca Development'ta ve boş veritabanında bir kez olur.
- **Kalabalık haritalarda etiketler:** Etiketler önce indirimlilere, sonra ucuzlara verilir. İstanbul'dan Yalova, Sakarya ve Ankara'nın etiketi yer bulamaz, yalnızca yayı ve noktası görünür. İle ya da alttaki karta tıklanarak yine seçilir.
- **Açık liste yenilemesi:** Gerçek bir tarayıcıda bir alana tıklamak öbür listeyi zaten kapatır. Yenileme, listenin açık kaldığı durumlar (örneğin gizli tarayıcı paneli) için bir güvencedir.
