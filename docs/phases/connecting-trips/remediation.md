# Aktarmalı seferler · Düzeltme devri

11 Aralık 2026 · `feat/connecting-trips`

| Bulgu | Değişen dosya | Uygulama |
| --- | --- | --- |
| CT-A-01 | `src/BusTicket.Web/wwwroot/index.html` | Mevcut iki stil bağlantısının arkasına üretilen `BusTicket.Web.styles.css` bağlantısı eklendi. |
| CT-A-02 | `src/BusTicket.Web/Pages/ConnectingTrips.razor` | İlk sayfadan sonraki istek boş döner ve toplam hâlâ pozitifse ilk sayfa bir kez yeniden istenir. İkinci istek aynı iptal belirtecini kullanır. Yalnızca etkin istek sonucu ekrana yazabilir. |
| CT-A-03 | `src/BusTicket.Api/Controllers/ConnectingTripsController.cs` | Tek bir öneksiz ISO tarihi zorunlu. Denetleyici bu tarihi ayrıştırır ve servise iletilen tarihle eşitliğini doğrular. |
| CT-A-03 | `tests/BusTicket.IntegrationTests/Trips/ConnectingTripSearchTests.cs` | Bildirilen eğik çizgili önekli tarih, iki farklı ISO tarih ve yinelenen öneksiz tarih için HTTP 400 ve hata kodu denetlendi. |

CT-A-04 için SQL değişikliği yapılmadı. Bu devir belgesi beşinci dosyadır.

## Tek geçişte doğrulama

| Kontrol | Sonuç | Kanıt |
| --- | --- | --- |
| Odaklı Release birim testi | PASS | `ConnectingTripMatcherTests` 7/7 |
| Odaklı Release entegrasyon testi | PASS | `ConnectingTripSearchTests` 19/19 |
| Release çözüm derlemesi | PASS | `dotnet build BusTicket.slnx -c Release -v:q` · 0 uyarı, 0 hata |
| Tam Release test paketi | PASS | `dotnet test --solution BusTicket.slnx -c Release --no-build` · 749 geçti, 0 başarısız, 0 atlandı |
| Tarayıcı ortamını başlatma | FAIL | Otomatik yürütme denetimi geçici API ve Web süreçlerini başlatma komutunu “blocked by policy” ile reddetti. |
| Normal tarayıcı yüklemesi, yerleşim ve envanter azalması | SKIP | Ortam başlatılamadığı için tarayıcı ölçümü alınmadı. |
| Ayrı çalışan API üzerinde HTTP kontrolü | SKIP | Çalıştırma ortamı engelinde duruldu. HTTP regresyonları entegrasyon paketinde geçti. |
| Son Git diff ve kapsam kontrolü | SKIP | Tek geçişte hata sonrası durma kuralı. |

## Bağımsız yeniden inceleme

1. Release Web'de normal gezinmeyle stil paketinin 200 döndüğünü doğrulayın. Sonuç kartının hesaplanan kenarlığını ve iç boşluğunu, 1280 px'de üç ve 375/320 px'de tek sütunu ölçün.
2. İzole veride iki sonuç ve sayfa boyutu 1 ile başlayın. İkinci yolculuğu kullanılamaz yapıp **Sonraki** düğmesine basın. Boş ikinci sayfanın ardından ilk sayfanın bir kart ve **Sayfa 1 / 1** gösterdiğini doğrulayın.
3. Çalışan API'de standart ISO tarih için 200, eğik çizgili, çelişkili ve yinelenen tarihler için 400 bekleyin. Özellikle inceleme raporundaki tam URL'yi deneyin.
4. Önceden var olan izlenmeyen özellik dosyalarını da dahil ederek Git kapsamını kontrol edin. Tarayıcı kabulü ve bağımsız inceleme açık.
