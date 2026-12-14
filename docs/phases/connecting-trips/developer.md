# BusTicket · Aktarmalı seferler · Aşama A

## Teslim

9 Aralık 2026. Depo `BatuhanHasdemir/c--otob-s`. Başlangıçta temiz `main`, yerel `origin/main` ve Planner bazı aynı commit'teydi. Çalışma dalı `feat/connecting-trips`, HEAD `ea5aba54bbbea315efc46b74045b41f1d8b5f644`. Teslim çalışma ağacında, commit oluşturulmadı. Dış planın ve depo kopyasının SHA-256 özetleri eşleşti.

| Katman | Değişen yollar |
| --- | --- |
| Sözleşme | `src/BusTicket.Contracts/Trips/ConnectingTripContracts.cs` |
| Application | `src/BusTicket.Application/Trips/` altında `ConnectingTripSearchService.cs`, `ConnectingTripSearchOptions.cs`, `ConnectingTripMatcher.cs` |
| API | `src/BusTicket.Api/Controllers/ConnectingTripsController.cs`, `Extensions/ConnectingTripsExtensions.cs`, `Program.cs` içinde bir DI çağrısı |
| Web | `src/BusTicket.Web/Api/BusTicketApi.ConnectingTrips.cs`, `Components/ConnectingLeg.razor`, `Pages/ConnectingTrips.razor` ve `Pages/ConnectingTrips.razor.css` |
| Test | `tests/BusTicket.UnitTests/Trips/ConnectingTripMatcherTests.cs`, `tests/BusTicket.IntegrationTests/Trips/ConnectingTripSearchTests.cs` |
| Belgeler | `docs/phases/connecting-trips/{plan,developer}.md` |

## Kabul kanıtı

| Davranış | Gözlenen sonuç |
| --- | --- |
| Anonim arama | `GET /api/connecting-trips` için ayrı controller ve `no-store`. İki aşamalı projeksiyon aynı UTC saatiyle çalışıyor. Eşleştirici ikinci ayakları aktarma iline göre grupluyor, kalkış zamanını ikili aramayla buluyor. Son varış, ilk kalkış ve iki sefer kimliği kesin sayfa sırasını belirliyor. |
| Zaman ve fiyat | Birim testlerinde 29/30/360/361 dk, negatif bekleme, sınırın bir tick dışı, gece geçişi, yinelenen kimlik ve döngü. HTTP testinde İstanbul gece yarısı ve tam kalkış anı. Geçerli yolculukta ikinci ayak zorunlu olarak ilk kalkıştan sonra başlar. İki aday sorgusu da aynı gelecek zaman koşulunu kullanır. |
| Envanter ve yetki | İki farklı firma, her ayakta ayrı ayrı iptal, pasif firma, boş envanter, bütün koltukların Pending veya Sold olması sınandı. Tam dolu sefer doğrudan aramada sıfır boş koltukla görünür. Anonim cevap yalnızca şehir, şirket, sefer, saat, ücret ve boş koltuk alanlarını taşır. |
| API doğrulaması ve sayfalama | Geçersiz veya aynı iller, eksik, hatalı biçimli veya taşan tarih ve geçersiz sayfa/boyut için 400. Son adayda eşleşme, eşit zamanlı seferlerde iki ayrı sayfa, aralık dışı boş sayfa ve aynı toplam doğrulandı. |
| Sınırlar | Her iki ayakta 2.001 uygun aday ve 10.000'i aşan kombinasyon ayrı HTTP testlerinde 422 ve `connecting_search_limit` verdi. Aynı fixture'da alt eşiği 31 dakikaya almak 30 dakikalık bağlantıyı kaldırdı. |
| Web | Gerçek Edge (headless), Blazor WASM ve geçici SQLite kullanan Kestrel. 10 Aralık 2026 Trabzon 20.00 → Ankara 08.00, ertesi gün Ankara 08.30 → İstanbul 14.00. Kartta Karadeniz Hatları ve Anadolu Ekspres, 39 ve 30 boş koltuk, 30 dk aktarma, 18 sa ve ₺1.500,00 görüldü. Boyut 1 ile ikinci sayfada 240 dk bekleme vardı. Alt eşik 31 olan ikinci API yalnız 240 dk seçeneğini döndürdü. |
| Web durumları | Aynı il hatası, Edirne → Hakkari boş sonucu, yükleniyor durumu, önceki/sonraki düğmeleri doğrulandı. 375 px ekranda ayaklar tek sütundaydı, yatay taşma yoktu. İlk HTTP yanıtı tarayıcıda geciktirilirken ikinci arama yapıldı ve boş sonuç korundu. Bağlantı kesintisi ve 422 sunumları tarayıcı ağı üzerinden simüle edildi. |
| Regresyon | Mevcut doğrudan arama, koltuk haritası, satın alma, idempotency, koltuk yarışı ve iptal testleri tam süitte geçti. Edge'de Ankara → İstanbul doğrudan araması, koltuk haritası, geçici yolcu kaydı, simüle ödeme ile tek bilet satın alma ve rezervasyon ayrıntısına yönlendirme çalıştı. |

## Komutlar ve ortam

- `dotnet test --project tests/BusTicket.IntegrationTests -c Release --filter-class '*ConnectingTripSearchTests'` ilk odaklı koşuda **14 geçti, 0 başarısız, 0 atlandı**. Ardından iki entegrasyon senaryosu eklendi.
- `dotnet build BusTicket.slnx -c Release -v:q` son koşuda **0 uyarı, 0 hata**. İlk tam derlemede xUnit analizörü üç test çağrısında iptal belirteci istedi. Çağrılar testin belirtecini geçiriyor.
- `dotnet test --solution BusTicket.slnx -c Release --no-build` **746 geçti, 0 başarısız, 0 atlandı** (21,258 sn). Üç test projesi, yeni 7 birim ve 16 HTTP senaryosu dahil.
- SDK 10.0.404. Mevcut HTTPS geliştirme sertifikası geçerli. Açık API Debug DLL'lerini kilitlediği için Debug API derlemesi kopyalama aşamasında başarısız oldu. Release derlemesi ve bağımsız demo bu kilidi aşarak çalıştı.
- Docker kullanılmadı. Entegrasyon testleri factory'nin geçici SQLite dosyalarında çalıştı. Manuel demo, yoğunluk ve satın alma deneyi için sistemin geçici klasöründe ayrı `connecting-stage-a-3878d969e0b44556861fa491d97198ea/demo.db` oluşturuldu. Test portları API 5180/5181 ve Web 5190 kapatıldı. Mevcut geliştirme süreçleri 7080/7090'da dinlemeye devam ediyordu. Edge testinde istemcinin yapılandırılmış API adresi tarayıcı istek yönlendirmesiyle geçici API'ye bağlandı.

## SQL ve ölçüm

- EF komut günlüğünde demo araması iki parametreli SELECT, ilk ayağı boş arama tek SELECT üretti. Her sorgu firma ve şehirleri join ile aldı, boş koltuğu EXISTS ile süzdü ve COUNT ile saydı. Aday sınırı SQL'de LIMIT 2001. Aramayı beş kez yineledikten sonra rezervasyon/bilet/ödeme sayıları başlangıçtaki **3/6/3** değerlerindeydi.
- Üretilen iki SELECT, demo veritabanında SQLite `EXPLAIN QUERY PLAN` ile incelendi. İlk sorgu rota indeksinin kalkış ili bölümünü kullandı. İkinci sorgu aynı indeksin kalkış ili, varış ili ve kalkış zamanı bölümlerini kullandı. Her iki koltuk alt sorgusu `IX_TripSeats_TripId_SeatNumber` üzerinden aradı.
- EF, aday sorgularındaki sırasız LIMIT için çalışma zamanı uyarısı verdi. Bu sınır taşmayı algılar. Bütçe içindeki tüm kayıtlar eşleştiriciye gider ve sıralama eşleşmeden sonra yapılır. Taşan veri için kısmi sonuç yayınlanmaz.
- Yerel HTTP'de tek ölçümde 100 × 100 aday **16,7 ms** içinde 200 ve tam 10.000 toplam verdi (sayfa boyutu 1). 100 × 101 aday **42,1 ms** içinde 422 döndürdü. Eşzamanlı yük ve üretim gecikme yüzdelikleri ölçülmedi.

## Bağımsız incelemeye devir

Öncelikli tekrar noktaları demo rotasında `size=1`, sonra `ConnectingTrips__MinimumTransferMinutes=31`; yoğun veri için `Each_budget_returns_422_without_partial_results`; açık sayfada hızlı ardışık iki arama. İki SQL okuması arasında koltuk veya tarife değişebilir. Gösterilen uygunluk anlıktır. Aktarma il düzeyindedir ve terminal/gecikme garantisi yoktur. Sayfa elle `/aktarmali-seferler` üzerinden açılır. İki biletin birlikte satın alınması ayrı aşamadır.

DEVELOPER STATUS: IMPLEMENTED — READY FOR INDEPENDENT REVIEW
