# Faz 20 — Aktarmalı arama

Bu faz PLAN.md'de yoktu, sonradan istendi. İstek:

> "transfer yolculuğu için ayrı bir sekme istemiyorum seçilen iki nokta arası eğer bir sefer yoksa aktarmalı bir şekilde seçilen noktaya ulaşmayı sağlayan özel bir sefer oluştursun"

Aktarmalı seferlerin ne zaman çıkacağı kullanıcıya soruldu. Cevap: **yalnızca o gün güzergâhta hiç doğrudan sefer yoksa**. Dolu seferler de sefer sayılır. Doğrudan seferlerin hepsi doluysa listede yine yalnızca onlar görünür.

Kapsam:

- **Kaldırılanlar:**
  - Üst çubuktaki "Aktarmalı Seferler" bağlantısı.
  - `/aktarmali-seferler` sayfası (`Pages/ConnectingTrips.razor`).
  - İstemcideki `SearchConnectingTripsAsync` (`Api/BusTicketApi.ConnectingTrips.cs`).
- **Eklenenler:**
  - `GET api/journeys` ucu ve arkasındaki `IJourneySearchService`.
  - İl listeleri için rota hesabı `ConnectingRoutes`.
  - Arkadaşın aramasından ayrılan `ConnectingTripLegs`.
  - Arama satırı `ConnectingJourneyRow` ve testler.
- **Değişenler:**
  - `GET api/trips/dates` ve `GET api/trips/connections` cevaplarına birer alan eklendi: `kind` ve `connectingDestinationCityIds`.
  - Arama sonuçları sayfası, arama kutusunun il listeleri, gün şeridi ve takvim.
  - Aktarmalı satın almadaki "Seferlere dön" bağlantısı.
- **Değişmeyenler:**
  - Arkadaşın `GET api/connecting-trips` ucu ve eşleştirme kuralları: 30–360 dakika aktarma, iki seferde de boş koltuk, aktif firma ve aramanın sınırları.
  - Aktarmalı satın alma ve işlem sayfaları, veri modeli.
  - Migration yok, yeni paket yok.
- PLAN.md'ye dokunulmadı.

## Akış ve nedeni

Yolcu iki il ve bir gün seçer. Sunucu önce o günün doğrudan seferlerine bakar. Hiç yoksa arkadaşın aktarmalı aramasıyla aynı kuralla iki seferlik yolculukları bulur ve aynı cevapta döner. Bu "özel sefer" aslında iki ayrı seferdir: aktarma noktasına giden ve oradan kalkan. Tek ödemeyle alınır, iki ayrı PNR olur (Faz 19'daki satın alma).

Karar sunucuda verilir, çünkü:

- **Tek kural.** Aynı kural üç yerde kullanılır: sonuç listesi, gün şeridi ve il listeleri. Şeritte "aktarmalı" görünen gün aranınca aktarmalı sefer çıkar. İl listesinde "aktarmalı" etiketli bir ile en az bir yolculuk vardır.
- **İş kuralı Blazor'a girmez** (CLAUDE.md). Blazor'da iki isteği sırayla atmak (önce `api/trips`, boşsa `api/connecting-trips`) kuralı istemciye taşırdı. Üstelik iki istek arasında veri değişebilirdi.
- **Eski uçlar bozulmaz.** `GET api/trips`'in cevabı değişseydi mevcut istemci ve testler bozulurdu. Yeni uç `api/journeys` eski iki ucu olduğu gibi bırakır.

## Ne yapıldı

### Sunucu

- **`Contracts/Trips/JourneyContracts.cs` (yeni):**
  - `JourneyKind`: `Direct` ya da `Connecting`.
  - `JourneySearchResultDto(Kind, Trips, Connections)`. Yalnızca `Kind`'ın söylediği liste doldurulur ve sayfalanır. `Connecting`'de `Trips` boş bir sayfadır (toplam 0), `Direct`'te `Connections` boştur.
- **`Contracts/Trips/TripContracts.cs`:**
  - **`TripDateDto` → `Kind`:** varsayılanı `Direct`. Aktarmalı bir günde `TripCount` yolculuk sayısıdır, `LowestPrice` en ucuz yolculuğun kişi başı toplamıdır. `AvailableSeatCount` bir yolculukta alınabilecek en çok koltuktur: her yolculuk için iki ayağın boş koltuklarının küçüğü, günün en iyisi. Bu sayı 0 olamaz, çünkü iki ayakta da boş koltuk aranır.
  - **`RouteConnectionDto` → `ConnectingDestinationCityIds`:** kalkışın hiçbir seferinin gitmediği, ama aktarmalı bir yolculuğun ulaştığı iller.
  - **`TripSearchQuery.Validate`:** `date=9999-12-31` artık 400. Önceden 500 dönüyordu: `TurkeyTime.DayRangeUtc` günün sonunu `AddDays(1)` ile buluyor, son günün ertesi yok.
- **`Application/Trips/JourneySearchService.cs` (yeni), `IJourneySearchService`:**
  - **`SearchAsync`:**
    - Önce `ITripSearchService.SearchAsync` çağrılır. Doğrudan sefer varsa (`TotalCount > 0`, dolular dahil) cevap `Direct`'tir.
    - Yoksa aynı gün, sayfa ve boyutla `IConnectingTripSearchService.SearchAsync` çağrılır, cevap `Connecting`'dir.
  - **`GetDatesAsync`:**
    - Doğrudan seferli günler eskisi gibi `ITripSearchService.GetDatesAsync`'ten gelir.
    - Aralıkta, bugünden önce olmayan ve doğrudan seferi olmayan günler "açık" günlerdir. Yalnızca onlar için aktarmalı yolculuklar aranır.
    - Arama (`JourneysAsync`) üç adımlıdır:
      1. Varışa sefer kalkan iller, yani olası aktarma noktaları.
      2. Kalkıştan bu illere, açık günlerin içinde kalkan ilk ayaklar.
      3. Aktarma penceresine düşen ikinci ayaklar. Sonra arkadaşın `ConnectingTripMatcher.Match`'i eşleştirir.
    - Yolculuklar ilk ayağın Türkiye'deki kalkış gününe göre gruplanır. Her açık gün için bir `TripDateDto(..., Connecting)` oluşur.
    - Sınır aşılırsa (`connecting_search_limit`) yalnızca doğrudan seferli günler döner.
  - **`GetConnectionsAsync`:**
    - Doğrudan rotalar eskisi gibi hesaplanır (`PublicTrips.Bookable`, gün sınırı yok, dolular dahil).
    - Aktarmalı rotalar `ConnectingRoutes.Find` ile bulunur. Doğrudan rotası olanlar çıkarılır.
    - Bu metot `TripSearchService`'ten buraya taşındı.
- **`Application/Trips/ConnectingRoutes.cs` (yeni):**
  - Hangi (kalkış, varış) çiftine gelecekte en az bir aktarmalı yolculuk olduğunu bulur. Bir A→B seferi, B'den kalkıp 30–360 dakika sonra C'ye giden bir seferle birleşir (C, A olamaz).
  - Kalkışlar kalkış iline göre gruplanıp sıralanır. Pencerenin başı ikili aramayla (tick'ler üzerinden) bulunur: `O(n log n)` ve `DateTime.MaxValue` yakınında taşma yok.
  - Her yolculuğu değil, her rotayı bir kez bulur. Bu yüzden arkadaşın aday ve eşleşme sınırları burada yoktur.
- **`Application/Trips/ConnectingTripLegs.cs` (yeni, arkadaşın kodundan ayrıldı):**
  - `Eligible`: ayak olabilecek seferler. Planlı, kalkışı gelecekte, boş koltuklu ve firması aktif.
  - `ReadAsync`: ayakların okunması ve aday sınırı.
  - Arkadaşın araması ve yeni servis bunu paylaşır. Böylece "uygun ayak" kuralı tek yerdedir.
- **`Application/Trips/ConnectingTripSearchService.cs`:** yalnızca `ConnectingTripLegs`'i kullanacak biçimde değişti, davranışı aynı.
- **`Application/DependencyInjection.cs`:** `IJourneySearchService` kaydı.
- **`Api/Controllers/JourneysController.cs` (yeni):** `GET api/journeys`, `TripSearchQuery` ile.
  - Girişsiz ve `no-store`.
  - Durumlar: 200, 400 ve 422 (`connecting_search_limit`).
- **`Api/Controllers/TripControllers.cs`:** `dates` ve `connections` artık `IJourneySearchService`'ten. Adresler aynı.

### Web

- **`Pages/Search.razor`:**
  - Artık `BusTicketApi.SearchJourneysAsync` ile `api/journeys`'i çağırır.
  - Doğrudan seferler eskisi gibi listelenir.
  - **Aktarmalı cevapta:**
    - Listenin üstünde bir not durur: "**Bu tarihte doğrudan sefer yok.** İzmir'den Trabzon'a aktarmalı seferle gidebilirsiniz…". Notta tek ödeme, aktarma garantisinin olmadığı ve biletlerin ayrı iptali de yazar.
    - Notun altında "N aktarmalı sefer bulundu · varış saatine göre sıralı" satırı ve yolculuk satırları gelir.
    - Sayfalama iki listede de aynıdır.
  - **Boş sonuç:** ikisi de yoksa boş durumda "…aktarmalı bir yol da bulunamadı" yazar.
- **`Components/ConnectingJourneyRow.razor` (yeni):** Faz 19'da kaldırılan sayfanın arama satırı buraya taşındı. Görünüşü aynı:
  - İki firma ve rota çizgisi.
  - Kişi başı fiyat, "Koltuk seç" ya da "Satışta değil".
- **`Components/SearchForm.razor` ve `Ui/RouteNetwork.cs`:**
  - İl listeleri aktarmayla ulaşılan illeri de sunar. Bunların yanında küçük bir "aktarmalı" etiketi durur, ekran okuyucu "Trabzon aktarmalı" diye okur.
  - Hangi ilin etiket alacağına `RouteNetwork.ViaTransfer` ve `OnlyViaTransfer` karar verir.
  - Cevapta `ConnectingDestinationCityIds` yoksa (alanı bilmeyen eski bir API) boş sayılır, listeler eskisi gibi çalışır.
- **Gün şeridi ve takvim:**
  - **`Ui/TripDateCard.cs`:**
    - Aktarmalı gün "2 aktarmalı" ve en düşük toplam fiyatla, menekşe renginde yazar. Hiçbir zaman dolu sayılmaz.
    - Ekran okuyucu metni: "doğrudan sefer yok, 2 aktarmalı sefer, en düşük fiyat ₺1.530".
  - **`Ui/SearchDate.cs`:** takvimdeki aktarmalı güne `trip-day--connecting` sınıfını verir. Bu sınıf menekşe bir halka çizer.
  - **`Components/TripDayPicker.razor`:** takvimin açıklamasına "Aktarmalı" yalnızca yüklenen günlerde aktarmalı bir gün varsa eklenir.
- **`Layout/MainLayout.razor`:** "Aktarmalı Seferler" bağlantısı kaldırıldı.
- **`Pages/ConnectingCheckout.razor`:**
  - "Seferlere dön" artık o güzergâhın, ilk ayağın kalkış gününün arama sonuçlarına gider: `seferler?kalkis=35&varis=61&tarih=2026-12-16`.
  - Haritalar yüklenmeden önce `seferler`'e gider.
- **`Api/BusTicketApi.cs`:** `SearchJourneysAsync` eklendi. `Api/BusTicketApi.ConnectingTrips.cs` silindi.
- **`Api/ErrorMessages.cs`:** `connecting_search_limit` için Türkçe metin. Arama sayfası bu hatayı artık bu metinle gösterir.
- **`wwwroot/css/app.css`:**
  - Eklenenler: takvimdeki menekşe halka, açıklamadaki nokta, şeritteki aktarmalı gün yazısı, il listesindeki etiket (`.city-option`) ve not (`.transfer-note`).
  - Silinenler: kaldırılan sayfanın formuna ait `.journey-search` kuralları.

## Uçtan uca iz: İzmir → Trabzon, 16 Aralık 2026

Demo verisinde İzmir'den Trabzon'a doğrudan sefer yok. Ankara ve İstanbul üzerinden aktarmalı yolculuklar var.

1. **İl listesi:**
   - Ana sayfada `SearchForm`, `RouteNetworkCache` üzerinden `GET api/trips/connections`'ı ister ve cevaptan `RouteNetwork`'ü kurar. Cevap uygulamanın belleğinde 5 dakika tutulur (Faz 12).
   - Sunucuda istek `TripsController.Connections` → `JourneySearchService.GetConnectionsAsync` yolunu izler.
   - Bu metot doğrudan rotaları `PublicTrips.Bookable` ile, aktarmalı rotaları `ConnectingTripLegs.Eligible` + `ConnectingRoutes.Find` ile bulur. Veri SQLite'taki `Trips` tablosundan okunur.
   - İzmir'in kaydı: doğrudan `[6, 9, 20, 34, 45, 48, 64]`, aktarmalı `[7, 55, 61]`.
   - Nereden İzmir seçilince Nereye listesinde Antalya, Samsun ve Trabzon "aktarmalı" etiketiyle çıkar.
2. **Gün şeridi:**
   - Trabzon seçilince arama kutusunun altındaki gün şeridi (`Components/TripDateStrip.razor`) `GET api/trips/dates?originCityId=35&destinationCityId=61&from=…&days=30` ister. Takvim (`TripDayPicker`) de aynı ucu kullanır.
   - İstek `TripsController.Dates` → `JourneySearchService.GetDatesAsync` yolunu izler.
   - Doğrudan gün yok, bütün günler açık. `JourneysAsync` önce Trabzon'a sefer kalkan illeri, sonra İzmir'den onlara gidenleri, sonra pencereye düşen ikinci ayakları okur. `ConnectingTripMatcher.Match` eşleştirir.
   - Cevapta her gün `{"date":"2026-12-16","tripCount":2,"lowestPrice":1530,"availableSeatCount":39,"kind":"Connecting"}` gibidir.
   - `TripDateCard` bunu "2 aktarmalı · ₺1.530" diye menekşe yazar.
3. **Arama:**
   - "Sefer ara" `/seferler?kalkis=35&varis=61&tarih=2026-12-16`'yı açar.
   - `Search.razor`, `BusTicketApi.SearchJourneysAsync` ile `GET api/journeys?originCityId=35&destinationCityId=61&date=2026-12-16&page=1&size=20` ister.
4. **Sunucu:**
   - `JourneysController.Search` → `JourneySearchService.SearchAsync`.
   - `TripSearchService.SearchAsync` 0 sefer bulur.
   - `ConnectingTripSearchService.SearchAsync` o gün İzmir'den kalkan ilk ayakları ve aktarma penceresindeki ikinci ayakları `ConnectingTripLegs.ReadAsync` ile okur. `ConnectingTripMatcher.Match` onları varış saatine göre eşleştirir.
5. **Cevap:** `{"kind":"Connecting","trips":{"items":[],…,"totalCount":0},"connections":{"items":[…],…,"totalCount":2}}`. İki yolculuk gelir:
   - Ankara aktarmalı: Ege Yıldızı Turizm + Karadeniz Hatları, ₺1.530.
   - İstanbul aktarmalı: ₺1.870.
6. **Sayfa:**
   - Önce not ve "2 aktarmalı sefer bulundu · varış saatine göre sıralı" satırı gelir.
   - Altında iki `ConnectingJourneyRow` durur. Rota çizgisini Faz 19'daki `JourneyLine` çizer.
7. **Satın alma ve geri dönüş:**
   - "Koltuk seç" `/aktarmali-satin-al/{ilk sefer}/{ikinci sefer}`'i açar; satın alma Faz 19'daki gibidir.
   - Oradaki "Seferlere dön" bu sonuçlara geri getirir.
8. **Karşılaştırma:**
   - İzmir → Ankara aynı istekle `kind: "Direct"` döner; sayfa eskisi gibi doğrudan seferleri listeler, not çıkmaz.
   - İzmir → Van'a ne doğrudan ne aktarmalı sefer var; boş durum görünür.

## Kararlar ve nedenleri

- **Aktarmalı seferler yalnızca hiç doğrudan sefer yoksa çıkar.**
  - Bu kullanıcının seçimiydi. Dolu bir doğrudan seferin listede kalması yolcuya güzergâhın olduğunu ve o günün dolduğunu söyler. Gün şeridi başka günleri gösterir.
  - Şerit de aynı kurala uyar. Doğrudan seferi olan ama hepsi dolu bir gün "Dolu" görünür, aktarmalı değil.
- **Yeni bir uç: `GET api/journeys`.**
  - Sorgusu `GET api/trips`'inkiyle aynıdır (`TripSearchQuery`): aynı doğrulama, aynı sayfa sınırları.
  - Cevap iki listeyi ayrı taşır. Doğrudan sefer ve aktarmalı yolculuk farklı şeylerdir: farklı alanları ve farklı satın alma sayfaları var.
- **Gün şeridi ve il listeleri aynı kuralı kullanır.** Aktarma penceresi ve boş koltuk kuralı tek yerde: `ConnectingTripSearchOptions` ve `ConnectingTripLegs`. Böylece yolcuya gösterilen bir gün ya da il, aranınca boş çıkmaz. Test: `The_date_strip_adds_the_days_only_connecting_journeys_fill` şeridi aramayla karşılaştırır.
- **İl listeleri için ayrı ve hafif bir hesap (`ConnectingRoutes`).**
  - Bir rotanın listede çıkması için bir yolculuk yeter, hepsini eşleştirmeye gerek yok.
  - Demo verisinde 81 kalkış ili, 165 doğrudan ve 140 aktarmalı rota var. Hesap tek istekte bitiyor ve istemci sonucu 5 dakika saklıyor (Faz 12).
- **Gün şeridinde önce aktarma illeri bulunur.** Bir aylık aralıkta kalkıştan çıkan bütün seferleri okumak yerine yalnızca varışa sefer kalkan illere gidenler okunur. Böylece aday sayısı arkadaşın sınırının (2000) altında kalır.
- **Sınır aşılırsa şerit yalnızca doğrudan günleri gösterir.**
  - Şerit hata vermek yerine bildiğini gösterir.
  - Tek günün araması kendi seferlerini eşleştirir. O da sınırı aşarsa 422 `connecting_search_limit` döner, sayfa Türkçe metni gösterir.
- **Ayrı sekme ve sayfa kaldırıldı, API ucu kaldı.**
  - İstek ayrı bir sekme istemiyordu. `/aktarmali-seferler` artık "Sayfa bulunamadı" der.
  - Arkadaşın `GET api/connecting-trips` ucu ve testleri duruyor. Arama aynı servisi (`IConnectingTripSearchService`) kullanır. Tarayıcı betikleri (`b4-browser.cjs`, `b4-logout-browser.cjs`) bu uca istek atıyor.
- **Arama satırı bileşene taşındı (`ConnectingJourneyRow`).** Faz 19'un satırı silinen sayfanın içindeydi. Böylece görünüşü değişmeden arama sonuçlarına geldi.
- **Aktarmalı günlerin rengi menekşe.**
  - Faz 18'in altı renginden biri.
  - Takvimdeki seferli günlerin yeşil noktasıyla, hafta sonunun mercanıyla ve dolu günlerin rengiyle karışmaz.
  - Düğmeler eski renklerinde.

## Testler

- **`tests/BusTicket.UnitTests/Trips/ConnectingRoutesTests.cs` (yeni, 10 test):**
  - Pencerenin iki ucu dahildir, bir tick dışarısı değildir.
  - Kalkışa geri dönen rota yoktur, yanlış ildeki sefer aktarma olmaz.
  - Her rota bir kez bulunur, her aktarma ili denenir.
  - `DateTime.MaxValue` yakınında taşma yoktur.
- **`tests/BusTicket.IntegrationTests/Trips/JourneySearchTests.cs` (yeni, 16 test), gerçek HTTP ve geçici SQLite dosyasıyla:**
  - **Gün türü:**
    - Doğrudan seferli gün `Direct` döner.
    - Bütün doğrudan seferleri dolu gün yine `Direct` döner.
    - Doğrudan seferi olmayan gün `Connecting` döner. Ayaklar, 60 dakika bekleme, 360 dakika süre ve ₺750,50 toplam denetlenir.
    - İkisi de yoksa boş döner.
  - **Sayfalama:** en erken varış önce.
  - **Doğrulama:** altı geçersiz sorgu 400 döner, `9999-12-31` dahil.
  - **Erişim:** giriş gerekmez, cevap saklanmaz (`no-store`).
  - **Gün şeridi:** yalnızca aktarmalı günler eklenir, şerit aramayla tutarlıdır ve aralığın dışına çıkmaz.
  - **İl listeleri:** yalnızca aktarmayla ulaşılan iller.
  - **Sınır:** 2000 kopya seferle tek günün araması 422 döner, şerit doğrudan günlerini korur.
- **Diğer entegrasyon testleri:**
  - `TripSearchTests`: `date=9999-12-31` için bir satır (önceden 500'dü).
  - `TripTestHelpers.CloneTripsAsync`: arkadaşın testindeki yardımcı ortak yardımcılara taşındı, iki test sınıfı da kullanıyor.
- **Web testleri:**
  - `SearchBoxTests`: aktarmalı illerin listeye girmesi ve etiketi, `OnlyViaTransfer`, takvim sınıfı, `connectingDestinationCityIds`'i olan cevabın ve bu alanı bilmeyen eski API'nin cevabının okunması.
  - `TripDateCardTests`: aktarmalı günün yazısı ve ekran okuyucu metni.
  - `ApiTests`: her hata kodunun Türkçe metni denetlenirken `ConnectingTripErrors` kodları da sayılır.
- **Testin gerçekten kırılabildiği:** `JourneySearchService.SearchAsync`'teki koşul bir kez bilerek bozuldu. "Doğrudan sefer varsa" yerine "boş koltuklu doğrudan sefer varsa" yazıldı. `A_day_whose_direct_trips_are_all_full_still_lists_only_them` kırıldı (16 testten 1'i). Koşul geri alındı.

Sonuç:

- `dotnet build BusTicket.slnx` uyarısız.
- `dotnet test --solution BusTicket.slnx` yeşil: 1210 test (önceden 1176). 283'ü birim, 409'u entegrasyon, 518'i web testi.

Tarayıcı kontrolleri:

- **Ortam:** Debug derlemesi, geçici bir demo veritabanı. API ve Web bu oturumda ayrı portlarda çalıştı. Genişlikler 800 ve 390 piksel; sabah ve gece teması.
- **İzmir → Trabzon, 16 Aralık:**
  - Başlık, gün şeridinde menekşe "2 aktarmalı ₺1.530" ve not görünüyor.
  - "2 aktarmalı sefer bulundu" ve iki satır var: Ankara ₺1.530, İstanbul ₺1.870.
  - Üst çubukta "Aktarmalı Seferler" yok.
- **Takvim:** 16–29 Aralık menekşe halkalı. Açıklamada "Seferi olan gün / Hepsi dolu / Aktarmalı" yazıyor.
- **İl listesi:** İzmir seçiliyken Nereye listesinde Antalya, Samsun ve Trabzon "aktarmalı".
- **Diğer güzergâhlar:**
  - İzmir → Ankara: doğrudan seferler, not yok.
  - İzmir → Van: boş durum.
  - `/aktarmali-seferler`: "Sayfa bulunamadı".
- **Satın alma:** demo yolcusuyla aktarmalı satın alma sayfası açıldı. "Seferlere dön" `seferler?kalkis=35&varis=61&tarih=2026-12-16`'ya götürdü ve sonuçlar geldi.
- **Konsol:** hata yok.
- **Telefon (390 piksel):** not ve satırlar sarılıyor, taşma yok. Gece temasında da okunuyor.

## Varsayımlar

- **Aktarmalı yolculuğun günü ilk ayağın Türkiye'deki kalkış günüdür.** Arkadaşın aramasıyla aynı. İkinci ayak ertesi gün olabilir; çizgi "+1" yazar (Faz 19).
- **Şeritteki aktarmalı günün sayıları:**
  - Sefer sayısı yerine yolculuk sayısı ("2 aktarmalı").
  - Fiyat yerine en ucuz yolculuğun kişi başı toplamı.
  - Boş koltuk yerine bir yolculukta alınabilecek en çok koltuk.
- **İl listelerinde iki kural yan yana duruyor.** Doğrudan rotalar dolu seferleri de sayar (Faz 12). Aktarmalı rotalar yalnızca iki ayağı da boş koltuklu yolculukları sayar (arkadaşın kuralı). Bir aktarmalı rota, aranınca bir yolculuk verecekse listelenir.
- **"Seferlere dön" o güzergâhın ve günün sonuçlarına gider.** Eskiden `/aktarmali-seferler`'e gidiyordu.
- **Aktarma yalnızca bir kez.** Arkadaşın kuralı. İki aktarma gereken yerler (İzmir → Van gibi) boş görünür.
- **Arayüz metinleri:**
  - Not: "Bu tarihte doğrudan sefer yok. İzmir'den Trabzon'a aktarmalı seferle gidebilirsiniz: aktarma noktasına giden ve oradan kalkan iki seferi tek ödemeyle alırsınız. Aktarma garantisi yoktur; satıştan sonra her bilet ayrı iptal edilir."
  - Sayı satırı: "N aktarmalı sefer bulundu · varış saatine göre sıralı".
  - Boş durum: "Seçtiğiniz tarihte bu güzergâhta satışta sefer yok, aktarmalı bir yol da bulunamadı. Yukarıdaki günlerden birini seçin."
  - Etiketler: il listesinde "aktarmalı", gün şeridinde "N aktarmalı", takvimin açıklamasında "Aktarmalı".
  - Hata: "Bu güzergâh ve tarih için aktarmalı seferler aranamadı: eşleştirilecek sefer çok fazla. Başka bir tarih deneyin."

## Bilinen eksikler ve notlar

- **Veri büyüyünce şerit aktarmalı günleri gösteremeyebilir.** Bir aylık aralıktaki ilk ayaklar arkadaşın sınırını (2000) aşarsa şerit yalnızca doğrudan günleri gösterir. Tek günün araması yine çalışır.
- **Türkiye haritası yalnızca doğrudan rotaları çizer** (Faz 11). Haritada aktarmalı varışlar yok. Harita bu haftanın fiyatlarını gösteriyor, aktarmalı fiyatlar başka bir hesap ister.
- **`api/journeys` tarihi standart bağlamayla okur.** Arkadaşın `api/connecting-trips` ucu `date`'i yalnızca `yyyy-MM-dd` biçiminde kabul ediyor. `api/journeys` ise `api/trips` gibi ASP.NET'in standart bağlamasını kullanır: okunamayan tarih 400 döner, ama `yyyy-MM-dd` dışındaki bazı biçimler de kabul edilebilir.
- **Aktarma garantisi yok.** Bir ayak gecikir ya da iptal edilirse öbürü kendiliğinden değişmez. Not bunu yazıyor; iptal kuralları Faz 19'daki gibidir.
- **Çalıştırma ayarları:** tarayıcı kontrolleri için `.claude/launch.json`'a iki ayar eklendi (`api-journeys`, `web-journeys`). Dosya git'te izlenmiyor, sırlar ayarın dışında geçici dosyalarda.
