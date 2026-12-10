# BusTicket · Aktarmalı Seferler · Aşama A bağımsız inceleme

## İlk inceleme · 10 Aralık 2026

10 Aralık 2026 · `feat/connecting-trips` · HEAD ve onaylı baz `ea5aba54bbbea315efc46b74045b41f1d8b5f644`

Arama ve API doğrulamaları geçti. Normal sayfa yüklemesinde sonuç kartlarının stilleri ve mobil yerleşim uygulanmadığı için tarayıcı kabul koşulu tamamlanmadı.

## Git ve kapsam

`git status --short --branch --untracked-files=all`, `git rev-list --left-right --count <baz>...HEAD` ve `git diff --check <baz>` kontrol edildi. Commit farkı `0 0`. İzlenen tek kod farkı `Program.cs:11` içindeki DI çağrısı. İzlenmeyen 10 özellik dosyası, 2 test dosyası ve plan ile devir belgesi incelendi. Uygulanabilir `AGENTS.md` bulunmadı. Menü, doğrudan arama, firma yönetimi, veri modeli, migration, rezervasyon ve ödeme dosyaları bazla aynı. Aşama B satın alma akışı eklenmemiş.

## Bağımsız derleme ve testler

| Komut | Sonuç |
| --- | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | Başarılı, 0 uyarı, 0 hata |
| `dotnet test --project tests/BusTicket.UnitTests -c Release --no-build --filter-class '*ConnectingTripMatcherTests'` | 7 geçti |
| `dotnet test --project tests/BusTicket.IntegrationTests -c Release --no-build --filter-class '*ConnectingTripSearchTests'` | 16 geçti |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 746 geçti, yaklaşık 24 sn |

Hiçbir test başarısız olmadı veya atlanmadı. Tam süitte doğrudan arama, koltuk haritası, satın alma, idempotency, koltuk yarışı ve iptal testleri de geçti.

## Algoritma ve API

- İki ayak aynı aktarma ilinde birleşiyor. Aynı sefer ve il döngüleri eleniyor, tekrarlı kimlikler tekilleştiriliyor. İstanbul günü ilk kalkış için yarı açık aralık. Gece geçişi ve kalkış anı odaklı testte doğrulandı. Ayrı HTTP verisinde 30 ve 360 dakika dahil, her eşikten bir tick dışarıdaki seferler hariçti. Fiyat `decimal` olarak toplanıyor, süre beklemeyi kapsıyor. Sabit veri üzerindeki sayfa sırası son varış, ilk kalkış ve iki sefer kimliğiyle belirleniyor.
- İki ayakta planlı sefer, gelecekte kalkış, aktif firma ve en az bir `Available` koltuk koşulları uygulandı. Anonim yanıt `no-store` ve kamuya açık sefer alanları taşıdı. Doğrudan arama ve koltuk haritası `200`, anonim rezervasyon isteği `401` verdi. İzole arama denemelerinde rezervasyon, bilet ve ödeme sayıları `3/6/3` kaldı.
- İstek belirteci iki EF okumasına ve eşleştirme döngülerine aktarılıyor. Edge’de sonuç üreten ilk yanıt tutuldu, ikinci aramanın boş sonucu gösterildi, ilk tarayıcı isteği iptal edildi ve bekletilen yanıt bırakıldığında ekran değişmedi. Yükleniyor, aynı il, eksik tarih, Edirne → Hakkari boş sonucu, gerçek `422` ve simüle bağlantı kesintisi görüldü.

## SQLite sorgu planları

`dotnet BusTicket.Api.dll --urls http://localhost:51176` ile Release API, `dotnet run --project src/BusTicket.Web -c Release --no-build --no-launch-profile --urls http://localhost:51177` ile Release Web çalıştırıldı. Edge/Playwright istekleri tarayıcı içinde geçici API’ye yönlendirildi. Sistem geçici klasöründeki ayrı SQLite dosyasına sentetik adaylar eklendi. EF komut günlüğü açıldı. Gerçek SQL, uygulamanın SQLite 3.53.3 kütüphanesiyle `EXPLAIN QUERY PLAN` üzerinden incelendi.

| Durum | Gözlenen |
| --- | --- |
| Her ayakta ayrı ayrı 2.000 aday, yalnız bir geçerli eşleşme, `size=1` | `200`, tam toplam 1 ve geçerli eşleşme |
| İlk ayakta 2.001 aday | Bir SELECT, `422 connecting_search_limit`, kısmi sayfa yok |
| İkinci ayakta 2.001 aday | İki SELECT, aynı `422` |
| 10.000 ve 10.100 kombinasyon | Sırasıyla `200` ve tam toplam 10.000, ardından `422` |
| Geçmiş gün ve ilk ayağı boş arama | Sırasıyla sıfır ve bir SELECT |

İki sorguda sınır `LIMIT @p` ile SQL’e taşındı. İlk plan rota indeksinin yalnız kalkış ili önekini kullanıyor. Yoğun bir kalkış ilinde 2.001 satır sınırı, tarih ve diğer filtreler için taranabilecek indeks satırlarını sınırlamıyor. Birden fazla aktarma iliyle denenen ikinci plan kalkış ili, varış ili ve kalkış aralığını kullanıyor. Her ayakta koltuk `EXISTS` ve `COUNT` alt sorguları `IX_TripSeats_TripId_SeatNumber` ile çalışıyor.

## Tarayıcı kabulü ve birleştirmeyi engelleyen bulgu

11–12 Aralık Trabzon → Ankara → İstanbul yolculuğunda İstanbul saatleri 20.00 → 08.00 ve 08.30 → 14.00, aktarma 30 dk, toplam 18 sa, fiyat ₺1.500,00 ve koltuk sayıları 39/30 görüldü. Sayfa boyutu 1 ile 1 → 2 → 1 çalıştı. İkinci sonuçta bekleme 240 dk.

**CT-A-01 · P2 · Sonuç kartlarının ve mobil yerleşimin stilleri yüklenmiyor.** `src/BusTicket.Web/wwwroot/index.html:24` iki ortak stil dosyası bağlıyor. `Pages/ConnectingTrips.razor.css:4` ve `:11–14` kurallarını içeren `/BusTicket.Web.styles.css` sunucuda `200 text/css` veriyor fakat HTML’den yüklenmiyor. Release Web’de `/aktarmali-seferler` sayfasını açıp yukarıdaki aramayı 1280, 375 ve 320 px’de yapınca `.legs` her genişlikte `display: block`, `grid-template-columns: none`. Sonuç kartlarında kenarlık ve iç boşluk sıfır. Yatay taşma görülmedi. Beklenen kart stilleri, geniş ekranda üç sütun ve telefonda tek sütun. Dosya yalnızca test tarayıcısına elle bağlandığında üç/tek sütun ve kart stilleri çalıştı. Yeniden testte normal yüklemede stil dosyası isteğini ve 1280/375 px hesaplanan yerleşimi doğrulayın. Ortak HTML girişine dokunulacaksa ilgili ekip sahibiyle koordine edin.

## Engellemeyen gözlemler

- **CT-A-02 · P2 · Envanter azalırken geçersiz sayfa gösterimi.** `src/BusTicket.Web/Pages/ConnectingTrips.razor:34–54` yalnız toplam sıfır olduğunda boş durumu ele alıyor. Trabzon aramasında boyut 1 seçip ilk sayfa açıkken ikinci yolculuğun ikinci ayağındaki 44 boş koltuğu izole DB’de `Pending` yapın. **Sonraki** tıklanınca API sözleşmeye uygun `page=2, totalCount=1, items=[]` döndürdü. Web kart göstermeden **Sayfa 2 / 1** yazdı. Sonuçlar değiştiğinde kullanıcıya geçerli sayfa veya açıklayıcı durum sunulmalı. Aynı envanter düşüşüyle arayüzü yeniden sınayın.
- **CT-A-03 · P3 · Tarih biçimi denetimi aranan değerden ayrışabiliyor.** `src/BusTicket.Api/Controllers/ConnectingTripsController.cs:21–25` ham `date` değerini denetliyor, servis MVC’nin bağladığı `query.Date` değerini kullanıyor. `GET /api/connecting-trips?query.originCityId=61&query.destinationCityId=34&query.date=12%2F12%2F2026&date=2026-12-11` isteği `400` yerine `200` verdi ve 12 Aralık ilk kalkışlarını döndürdü. Biçim denetimi ve arama aynı girdiyle çalışmalı. Standart, eğik çizgili ve çelişkili önekli tarihleri bir HTTP testiyle yeniden doğrulayın.
- **CT-A-04 · P3 · EF Core 10102.** `src/BusTicket.Application/Trips/ConnectingTripSearchService.cs:61–63` için ilk normal istekte iki sırasız `LIMIT` uyarısı görüldü. 2.000 veya daha az satırda tüm adaylar işleniyor, 2.001 satırda istek hata veriyor. Bu nedenle sabit veri üzerinde uyarı sonuç kaybına veya kararsız sayfaya yol açmadı. Sorgu sırası değiştirilirse iki ayak eşiğini ve SQLite planını tekrar doğrulayın.

Tarayıcı iptalinden sonra SQLite işleminin ne kadar sürede sonlandığı, üretim yükü ve tarayıcıdan manuel satın alma bu incelemede ölçülmedi. Kullanıcının açık geliştirme süreçleri ve veritabanları korundu.

**İlk incelemenin kararı.** CT-A-01 giderilene ve normal Release tarayıcı yüklemesi yeniden doğrulanana kadar birleştirme bekletildi.

## Hedefli yeniden inceleme · 11 Aralık 2026

CT-A-01, CT-A-02 ve CT-A-03 için düzeltmeler bağımsız olarak doğrulandı. Tarayıcı kabulü geçti. Açık engelleyici bulgu bulunmadı.

### Git ve kapsam

`feat/connecting-trips` dalında HEAD ve onaylı baz `ea5aba54bbbea315efc46b74045b41f1d8b5f644`, commit farkı `0 0`. `git status --short --branch --untracked-files=all` ve `git diff --check ea5aba54bbbea315efc46b74045b41f1d8b5f644` kontrol edildi. Bu turdaki kaynak farkı ortak `src/BusTicket.Web/wwwroot/index.html:26` dosyasına tek stil bağlantısı ve önceki SHA-256 özetleriyle karşılaştırıldığında mevcut üç izlenmeyen dosyadaki controller, sayfa ve HTTP testi düzeltmeleri. Stil paketi yalnız bu özelliğin yalıtılmış CSS kurallarını içeriyor. Diğer özellik ve paylaşılan kod aynı. Mevcut arama, menü, rezervasyon, ödeme ve Aşama B kapsamına taşan fark görülmedi.

### Bağımsız derleme ve testler

| Komut | Sonuç |
| --- | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | Başarılı, 0 uyarı, 0 hata |
| `dotnet test --project tests/BusTicket.IntegrationTests -c Release --no-build --filter-class '*ConnectingTripSearchTests'` | 19 geçti, 0 başarısız, 0 atlandı. Üç yeni tarih doğrulaması ve mevcut aday/kombinasyon sınırları dahil. |

Bu turda değişmeden kalan eşleştirici için birim testleri ve tam çözüm süiti yeniden çalıştırılmadı.

### CT-A-01 · CSS yalıtımı · Kapatıldı

İzole ortamda `dotnet BusTicket.Api.dll --urls http://localhost:51176` ve `dotnet run --project src/BusTicket.Web -c Release --no-build --no-launch-profile --urls http://localhost:51177` çalıştırıldı. Edge 158.0.4370.61 ve Playwright ile `node review_browser.cjs` geçici klasörden çalıştırıldı. Yalnız API trafiği geçici SQLite kullanan Release API’ye yönlendirildi. Normal `/aktarmali-seferler` gezinmesi `/BusTicket.Web.styles.css` dosyasını bir kez `stylesheet` olarak istedi ve `200 text/css` aldı. Tarayıcıya elle CSS eklenmedi.

| Ekran | Sonuç ayakları | Form | Kart | Belge genişliği |
| --- | --- | --- | --- | --- |
| 1280 px | Grid, 3 sütun | Flex | 1 px kenarlık, 19,2 px iç boşluk | 1280 px |
| 375 px | Grid, 1 sütun | Grid | Aynı | 375 px |
| 320 px | Grid, 1 sütun | Grid | Aynı | 320 px |

375 px ekran görüntüsünde form ve iki ayak okunur biçimde yerleşti. 12–13 Aralık Trabzon → Ankara → İstanbul kartı 30 dk aktarma, 18 sa toplam ve ₺1.500,00 gösterdi.

### CT-A-02 · Envanter değişirken sayfalama · Kapatıldı

`src/BusTicket.Web/Pages/ConnectingTrips.razor:111–117` yalnız etkin istek için ilk sayfayı bir kez yeniden istiyor ve aynı iptal belirtecini taşıyor. Edge’de gerçek API yanıtları ve geçici DB envanter değişiklikleriyle şu istek dizileri görüldü.

| Durum | Gözlenen |
| --- | --- |
| Sabit veri, iki sonuç, boyut 1 | 1 → 2, her sayfa için tek istek |
| İkinci sonuç tükendi, ilk sayfadan Sonraki | 2 boş, toplam 1 → 1 tek kart. **Sayfa 1 / 1** |
| Üç sonuçtan ikisi tükendi, ikinci sayfa açıkken Sonraki | 3 boş, toplam 1 → 1 tek kart. **Sayfa 1 / 1** |
| Tüm sonuçlar tükendi | Sonraki isteği toplam 0 döndürdü, boş durum gösterildi. Ek istek yok. |
| Eski ikinci sayfa veya ilk sayfaya dönüş yanıtı bekletilirken yeni arama | İki ayrı denemede eski istek `net::ERR_ABORTED`, yeni Edirne → Hakkari boş sonucu ekranda kaldı. İkinci sayfa yanıtı iptal edildiğinde eski aramanın ilk sayfa isteği hiç başlamadı. |

### CT-A-03 · Tarih doğrulaması · Kapatıldı

`src/BusTicket.Api/Controllers/ConnectingTripsController.cs:23–27` tek öneksiz ISO değeri denetliyor ve bağlanan tarihle eşitliğini doğruluyor. Canlı Release API üzerinde `python review_http.py` ile 14 ve 15 Aralık 2026 için ayrı ayrı `200` alındı. Her iki istekte de dönen ilk kalkışların İstanbul tarihleri istenen gündü. Eğik çizgili ve eksik basamaklı tarih, yalnız önekli tarih, aynı veya farklı önekli tarihle birleştirilmiş tarih, farklı harf büyüklüğü ve aynı ya da farklı değerin yinelenmesi dahil dokuz geçersiz istek `400 validation_failed` verdi. İlk rapordaki tam `query.date=12%2F12%2F2026&date=2026-12-11` vakası da `400` döndürdü.

### CT-A-04 · EF Core 10102 · Açık, engellemiyor

Release günlüğünde iki sırasız `LIMIT` uyarısı tekrar görüldü. SQL servisi ve eşleştiricinin SHA-256 özetleri ilk incelemeyle aynı. İlk ayak, ikinci ayak ve kombinasyon taşmalarını kapsayan odaklı testler geçti. İlk incelemenin SQL planı bu turda tekrar alınmadı. Yeni bir doğruluk sorunu görülmedi.

Geçici Release süreçleri kapatıldı. Kullanıcının geliştirme süreçleri ve veritabanları korundu. Tarayıcı iptalinden sonra SQLite işleminin sonlanma süresi bu turda ölçülmedi.

APPROVED — READY FOR USER DECISION
