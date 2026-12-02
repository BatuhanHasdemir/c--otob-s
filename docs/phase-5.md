# Faz 5 — Blazor yolcu akışı

**Durum:** tamamlandı.

- `dotnet build`: 0 uyarı, 0 hata.
- `dotnet test`: 449/449 yeşil (150 birim, 207 entegrasyon, 92 Web).
- Faz sonunda tam çözüm testi 9 kez koşuldu. Bunlardan birinde 1 entegrasyon testi kırmızı oldu. Çıktı kısaltıldığı için hangi test olduğu kaydedilemedi. Sonraki 8 tam koşu ve paralel yük altında 6 entegrasyon koşusu yeşil. Ayrıntı "Bilinen eksikler" bölümünde.

## Faz başında alınan kararlar

| Konu | Karar |
|---|---|
| DTO paylaşımı (PLAN.md §13) | **Ortak `BusTicket.Contracts` projesi.** HTTP sözleşmeleri (istek/cevap kayıtları, enum'lar, `ErrorCodes`, `ContractLimits`) Application'dan bu projeye taşındı. Proje hiçbir pakete bağımlı değil. Application da Web de ona referans veriyor, böylece iki taraf aynı tipleri ve aynı sınırları kullanıyor. |
| Web testleri | **Küçük `BusTicket.Web.Tests` projesi.** Blazor arayüz testi yok (§11). Arayüzün arkasındaki mantık (oturum, 401 sonrası yenileme, idempotency anahtarı, koltuk seçimi, hata eşleme, biçimlendirme) bileşenlerden ayrı sınıflara konup birim testleriyle doğrulandı. |

## Ne yapıldı

- **Contracts (`src/BusTicket.Contracts`):** `Application/Contracts/*` buraya taşındı (namespace `BusTicket.Contracts.*`). Davranış değişmedi: testlerde yalnızca `using` satırları değişti ve hepsi geçti.
- **API'de iki küçük ek:**
  - **Koltuk haritasında `RestrictedToGender`.** `SeatSelectionPolicy.RequiredGender` (`src/BusTicket.Domain/Bookings/SeatSelectionPolicy.cs`) boş bir koltuğa hangi cinsiyetin oturabileceğini söyler: yanındaki dolu koltuğun yolcusunun cinsiyeti, yoksa `null`. `TripSearchService.GetSeatMapAsync` bunu her koltuk için doldurur. Böylece §5.1 kuralı istemcide yeniden yazılmadı.
  - **Domain hata kodları sözleşmede.** Domain'deki sabitler (`SeatLayout.ErrorCode`, `PlateNumbers.ErrorCode`, `TripSeat.UnavailableCode`, `SeatSelectionPolicy.GenderRuleCode`) `ErrorCodes` ile aynı olmak zorunda. `ErrorCodeContractTests` bunu ve kodların biçimini denetler.
- **Web (`src/BusTicket.Web`):**
  - **Oturum (`Auth/`):** `SessionManager`, `AuthMessageHandler`, `JwtAuthenticationStateProvider`, `BrowserSessionStorage` + `wwwroot/js/session.js`. Ayrıntısı aşağıdaki izde.
  - **API istemcisi (`Api/`):**
    - `AuthApi` (giriş, kayıt, yenileme, çıkış; token eklemeyen düz `HttpClient`) ve `BusTicketApi` (şehirler, arama, koltuk haritası, satın alma, biletlerim, parola değiştirme).
    - `ApiException.FromResponseAsync`: `ProblemDetails` gövdesinden `code`, `detail`, `seatNumbers` ve alan hatalarını okur. JSON olmayan cevapta da çökmez.
    - `ErrorMessages`: her `ErrorCodes` sabitinin Türkçe metni, ağ hatası ve zaman aşımı metinleri.
    - `ApiAddress`: API adresini yapılandırmadan seçer. `CityCache`: şehir listesini bir kez yükler, hatayı önbelleğe almaz.
  - **Satın alma yardımcıları (`Purchase/`):** `SeatSelection` (seçim, koltuk görünümü, yolcu girişleri, eksik kontrolü, harita tazeleme) ve `PurchaseAttempt` (Idempotency-Key yaşam döngüsü, test kartları).
  - **Görüntüleme (`Ui/Display.cs`):** Türkçe kültür, Europe/Istanbul saati, ₺ biçimi, süre ("5 sa 30 dk"), Türkçe harf katlamalı arama (`Fold`), enum'ların Türkçe adları.
  - **Sayfalar:**

    | Adres | Sayfa | Erişim |
    |---|---|---|
    | `/` | `Home.razor` (`SearchForm`) | herkes |
    | `/seferler?kalkis=&varis=&tarih=&sayfa=` | `Search.razor` | herkes |
    | `/sefer/{tripId}` | `Trip.razor` (`SeatMap`, yolcu formu, test kartı, satın alma) | harita herkese, satın alma yolcuya |
    | `/biletlerim` | `MyBookings.razor` | yolcu |
    | `/biletlerim/{pnr}` | `BookingDetail.razor` | yolcu |
    | `/giris`, `/kayit` | `Login.razor`, `Register.razor` (`returnUrl` destekli) | herkes |
    | `/hesap/parola` | `ChangePassword.razor` | giriş yapmış herkes |

  - **Yerleşim:** `MainLayout` (rol menüsü, hesap menüsü), `App.razor` (`AuthorizeRouteView`; giriş yoksa `RedirectToLogin`, rol uymuyorsa uyarı).
  - **Güvenlik başlıkları:** `wwwroot/index.html` içinde sıkı CSP ve `referrer` meta etiketi (aşağıda).
- **`scripts/demo-data.ps1`:** Demo verisini (firma, firma yöneticisi, otobüs tipi, 2 otobüs, 14 günlük 42 sefer, 3 dolu koltuk) yalnızca API üzerinden oluşturur. Windows PowerShell 5.1 ile çalışır, parolaları gizli olarak sorar.
- **`docs/demo.md`:** manuel demo senaryosu.
- **`tests/BusTicket.Web.Tests`:** 92 test (aşağıda).

## Uçtan uca iz: koltuk seçip satın alma

1. **Harita:** `Trip.razor` `OnParametersSetAsync` → `BusTicketApi.GetSeatMapAsync` → `GET /api/trips/{id}/seats` → `TripsController` (`src/BusTicket.Api/Controllers/TripControllers.cs`, anonim) → `TripSearchService.GetSeatMapAsync`:
   - Koltuklar `TripSeats`'ten okunur, her biri için `SeatSelectionPolicy.RequiredGender` çağrılır.
   - Cevap `SeatMapDto`: her koltukta durum, dolu ise yolcu cinsiyeti, boş ise `restrictedToGender`.
   - Web'de `new SeatSelection(map)`. `SeatMap.razor` her koltuğu `SeatSelection.Describe` ile çizer: CSS sınıfı (`seat--only-female` ...) ve ekran okuyucu etiketi ("Koltuk 3: boş, yalnızca kadın yolcu ...").
2. **Seçim:** Koltuğa tıklama → `Trip.ToggleSeatAsync`:
   - Kullanıcı `Passenger` değilse yalnızca mesaj gösterilir (UX; sunucu zaten 403 döner).
   - `SeatSelection.Toggle`: dolu ya da bilinmeyen koltuk `Unavailable`, 5'ten fazlası `LimitReached`. Eklenen koltuk için `PassengerEntry` oluşur. `RequiredGender` doluysa cinsiyet önceden seçilir, diğer seçenek kapatılır.
3. **Gönderim:** **Satın al** → `Trip.BuyAsync`:
   1. `SeatSelection.Problems()`: ad uzunluğu, cinsiyet ve kısıt kontrolü. Sorun varsa istek gitmez.
   2. `SeatSelection.ToRequest(paymentToken)` → `CreateBookingRequest` (adlar kırpılmış).
   3. `PurchaseAttempt.KeyFor(request)`: isteğin JSON parmak izi bir öncekiyle aynıysa ve sonuç belirsiz kaldıysa eski anahtar, değilse yeni GUID.
   4. `BusTicketApi.PurchaseAsync` → `POST /api/bookings`, `Idempotency-Key` başlığıyla.
4. **Token:** `AuthMessageHandler.SendAsync` → `SessionManager.GetAccessTokenAsync`. Token'ın bitmesine 30 sn'den az kaldıysa önce yenilenir (sonraki iz). Gövde tamponlanır ve `Authorization: Bearer` eklenir.
5. **Sunucu:** `BookingsController.Create` → `BookingService.PurchaseAsync` → `SeatSelectionPolicy.Evaluate`, TX-1, ödeme simülatörü, TX-2. Bu kısım Faz 4'teki gibidir (`docs/phase-4.md`, "Uçtan uca iz").
6. **Başarı:** `201` + `BookingDto` → `PurchaseAttempt.Complete()` anahtarı unutur → `NavigateTo("biletlerim/{pnr}?yeni=1")` → `BookingDetail.razor` → `GET /api/bookings/{pnr}` → bilet, İstanbul saatiyle.
7. **Hata:** `ApiException.FromResponseAsync` → `PurchaseAttempt.Complete(exception)`:
   - **Kesin cevap** (4xx, `502`) → anahtar unutulur, sonraki deneme yeni anahtarla gider. Aynı anahtarla gitse sunucu ilk hatayı tekrar döndürürdü.
   - **Belirsiz sonuç** (ağ hatası, zaman aşımı, `5xx`, `409 request_in_progress`) → anahtar korunur. Tekrar deneme aynı satın almayı sorar, iki kez para çekilmez.

   Ardından `ErrorMessages.ForException` Türkçe metni üretir ("... (Koltuk: 9)"). `401`/`400` dışındaki hatalarda `RefreshSeatsAsync` → `SeatSelection.Reload`: artık boş olmayan koltuklar seçimden çıkar, kalanlar yeni kısıtı alır.

## Uçtan uca iz: süresi dolmuş access token

1. **Sayfa açılışı:** `JwtAuthenticationStateProvider.GetAuthenticationStateAsync` → `SessionManager.EnsureRestoredAsync` (tek seferlik `Lazy<Task>`) → `RestoreCoreAsync`. localStorage'da `busticket.refreshToken` yoksa hiçbir istek gitmez. Varsa yenilemeyle oturum sessizce geri gelir.
2. Bir istek `401` alır (örneğin API yeni imza anahtarıyla yeniden başlatıldı) → `AuthMessageHandler` → `SessionManager.RefreshAsync(staleAccessToken)`.
3. **Sekme içi tek uçuş:** `SemaphoreSlim` kapısı. İçerideyken token zaten değişmişse (başka bir istek yenilemiş) sunucuya gitmeden yeni token döner.
4. **Sekmeler arası tek uçuş:** `ISessionStorage.RunExclusiveAsync` → `session.js` `runExclusive` → `navigator.locks.request("busticket.refresh")`. Refresh token kilidin **içinde** okunur. Başka bir sekme az önce döndürdüyse yenisi kullanılır.
5. `AuthApi.RefreshAsync` → `POST /api/auth/refresh` → `AuthService` (Faz 1): token döner, eskisi iptal edilir. Yeni refresh token kilit altında yazılır. `SetCurrent` → `Changed` → `NotifyAuthenticationStateChanged`.
6. Handler isteği `CloneAsync` ile kopyalar (yöntem, adres, başlıklar dahil `Idempotency-Key`, gövde) ve yeni token'la **bir kez** tekrar gönderir. İkinci `401` olduğu gibi döner. Yenileme reddedilirse (`401`) oturum biter ve localStorage temizlenir.

## Kararlar ve nedenleri

- **Access token yalnızca bellekte, refresh token localStorage'da (§7).** Sayfa yenilenince oturum kalsın diye refresh token saklanmalı. Access token hiçbir yere yazılmaz, böylece kalıcı depoda yalnızca refresh token durur. Onu da sıkı CSP ve döndürme/yeniden kullanım tespiti (Faz 1) korur.
- **İki katmanlı tek uçuş.** Refresh token tek kullanımlık ve yeniden kullanımı bütün aileyi iptal ediyor (Faz 1). Aynı sekmede eşzamanlı iki `401` ya da iki sekmenin aynı anda yenilemesi kullanıcının oturumunu düşürürdü. `SemaphoreSlim` sekme içini, Web Locks sekmeler arasını sıralar. Token'ı kilit içinde okumak, kilidi bekleyen sekmenin eski token'ı göndermesini engeller.
- **Kısıtı sunucu hesaplar.** Kural domain'de tek yerde (`SeatSelectionPolicy`) duruyor. İstemci yalnızca sonucu çizer, satın almada sunucu kuralı yine değerlendirir. Kural iki yerde yazılsaydı zamanla ayrışabilirdi.
- **Idempotency anahtarı bileşende değil `PurchaseAttempt`'te.** "Ne zaman yeni anahtar" kararı test edilebilir olsun diye ayrı sınıfta. Parmak izi `paymentToken`'ı da içerir: reddedilen karttan sonra başka kartla deneme yeni istektir.
- **Hata metinleri tek tabloda.** `ErrorMessages` her kodu eşler. Test, sözleşmedeki her kodun eşlendiğini ve tabloda sözleşmede olmayan kod olmadığını denetler. Yeni bir hata kodu eklenip çevirisi unutulursa build değil test kırılır.
- **Sıkı CSP.** `script-src 'self' 'wasm-unsafe-eval'`, `connect-src` yalnızca API adresleri, `object-src 'none'`, `frame-src 'none'`, `base-uri 'self'`, `form-action 'self'`. Refresh token localStorage'da durduğu için XSS'e karşı asıl önlem bu. MudBlazor satır içi stil kullandığı için `style-src 'unsafe-inline'` gerekli. Bu, betik çalıştırmaya izin vermez.
- **Import map yok, framework dosyaları parmak izsiz (`WasmFingerprintAssets=false`).** .NET 10 şablonu `index.html`'e satır içi bir import map koyuyor, CSP bunu engelliyor. Import map kaldırılınca yayın çıktısında yalnızca parmak izli `dotnet.<hash>.js` kalıyordu ve uygulama açılmıyordu (geliştirme sunucusu iki adı da verdiği için yalnızca yayında görünür). Parmak izi kapatılınca `dotnet.js` düz adla yayınlanıyor. Yayın çıktısı ayrıca sunulup açılış ve CSP hatası olmadığı doğrulandı. Alternatif, CSP'ye import map'in hash'ini eklemekti, ama hash her derlemede değişir.
- **Türkçe kültür ve saat.** `DefaultThreadCurrentCulture = tr-TR` ve `BlazorWebAssemblyLoadAllGlobalizationData`: tarih, para ve takvim Türkçe. Saatler `Display.ToTurkeyTime` ile Europe/Istanbul'a çevrilir. "Bugün" de İstanbul'a göre hesaplanır (geçmiş günler takvimde kapalı).
- **Türkçe harf katlamalı şehir araması.** "istanbul", "ISTANBUL" ve "İstanbul" aynı şehri bulmalı. `Fold` Türkçe küçük harfe çevirip aksanları atar.

## Eklenen paketler

| Paket | Sürüm | Lisans | Neden |
|---|---|---|---|
| `Microsoft.AspNetCore.Components.Authorization` | 10.0.15 | MIT | `AuthenticationStateProvider`, `AuthorizeView`, `AuthorizeRouteView` ve sayfalarda `[Authorize]`. Microsoft'un kendi paketi, Blazor WebAssembly şablonunda kimlik doğrulama için kullanılan paket. |

## Testler

| Proje | Test sınıfı | Kanıtladığı |
|---|---|---|
| Web.Tests | `SessionManagerTests` (12) | Kayıtlı token yoksa istek yok. Açılışta tek yenileme ve döndürme. Reddedilen token siliniyor. API'ye ulaşılamazsa token korunuyor. Giriş token'ı kilit altında yazıyor. **Aynı eski token için eşzamanlı yenilemeler tek sunucu çağrısı yapıyor.** Zaten değişmiş token için çağrı yok. Başka sekmenin döndürdüğü token kullanılıyor. Reddedilen yenileme oturumu bitiriyor. Süre dolmadan önce yenileme. Çıkış yerelde ve sunucuda, sunucu yoksa da yerelde |
| Web.Tests | `AuthMessageHandlerTests` (6) | Anonim istekte token yok. `401` → yenileme → aynı gövde ve `Idempotency-Key` ile **bir kez** tekrar. İkinci `401` olduğu gibi dönüyor. Reddedilen yenileme `401`'i döndürüp oturumu bitiriyor. Diğer hatalara dokunulmuyor. Kopya yöntem, adres, başlık, seçenek ve gövdeyi taşıyor |
| Web.Tests | `SeatSelectionTests` (12) | Koltuk sırası, dolu/bilinmeyen koltuk, 5 koltuk sınırı. Kısıtlı koltukta cinsiyet önceden seçiliyor ve kilitli. Eksik listesi. Aynı satın almada iki boş komşu kısıtsız. `Reload` dolan koltuğu çıkarıyor, yeni kısıtı alıyor. İstekte kırpılmış adlar ve token. Harita etiketleri |
| Web.Tests | `PurchaseAttemptTests` (12) | Aynı istek aynı anahtar, değişen istek yeni anahtar. Belirsiz sonuçlardan (ağ hatası, zaman aşımı, 500, `409 request_in_progress`) sonra anahtar korunuyor. Kesin cevaplardan (`402`, `502`, `409 seat_unavailable`, `422`) ve başarıdan sonra yeni anahtar. Test kartları simülatör token'ları |
| Web.Tests | `ErrorMessagesTests` (7), `ApiExceptionTests` (3) | **Sözleşmedeki her hata kodunun Türkçe karşılığı var**, fazlası yok. Koltuk numaraları metne ekleniyor. Bilinmeyen kodda durum koduna göre metin. Ağ hatası ve zaman aşımı metinleri. `ProblemDetails` okuma, JSON olmayan gövde |
| Web.Tests | `ApiAddressTests` (7), `ReturnUrlTests` (10) | http sayfada `Api:HttpBaseUrl`, https'te `Api:BaseUrl`. Eksik ya da geçersiz adresle uygulama hemen hata verir. `returnUrl`: `//evil.example/`, `/\evil.example/`, `https://evil.example/`, göreli adres, kontrol karakteri reddediliyor (açık yönlendirme yok) |
| Web.Tests | `JwtClaimsTests` (8), `DisplayTests` (15) | JWT yükünden ad, rol (dizi de olsa) ve firma. Bozuk token oturumsuz sayılıyor. Durum sağlayıcı oturumu izliyor. İstanbul saati: UTC'de gece geç saat Türkiye'de ertesi gün, "bugün" İstanbul takvimine göre. ₺ biçimi, süre, Türkçe katlama ("ISTANBUL" → "istanbul", "Çanakkale" → "canakkale", "Şanlıurfa" → "sanliurfa") |
| UnitTests | `SeatSelectionPolicyTests` (+2) | `RequiredGender` satın alma kuralıyla aynı sonucu veriyor (§11 tablosu üzerinden). Dolu ve komşusuz koltukta kısıt yok |
| UnitTests | `ErrorCodeContractTests` (2) | Domain sabitleri sözleşmedeki kodlarla aynı. Kodlar benzersiz ve `lower_snake_case` |
| IntegrationTests | `SeatMapTests` (güncellendi) | HTTP cevabında `restrictedToGender` doğru: kadın yolcunun yanındaki boş koltuk yalnızca kadın, diğerleri kısıtsız |

**Testin gerçekten başarısız olabildiğinin kanıtı (§11 yöntemi):** `SessionManager.RefreshAsync` içindeki "token zaten değişmişse çağrı yapma" koruması geçici olarak etkisiz hale getirildi (`if (staleAccessToken.Length < 0)`). İki test kırmızı oldu: eşzamanlı 5 yenileme 5 sunucu çağrısı yaptı. Koruma geri konunca yeşile döndü.

**Tarayıcıda elle doğrulama.** Uygulama Claude'un yerleşik tarayıcısında http profilleriyle (Web 5090, API 5080) ve geçici bir veritabanıyla çalıştırıldı:
- Arama: "ankara" / "ISTANBUL" eşleşiyor. Takvim Türkçe, geçmiş günler kapalı. ₺650,00 ve "+1 gün" görünüyor.
- Koltuk haritası: dolu kadın/erkek koltuklar ve kesikli "yalnızca" koltuklar doğru.
- Kayıt: Türkçe doğrulama mesajları. Kayıttan sonra sefer sayfasına dönülüyor. Kısıtlı koltuklarda cinsiyet kilitli.
- Reddedilen kart Türkçe mesaj verdi. Başarılı kart PNR sayfasına götürdü (İstanbul saatiyle). Biletlerim'de onaylı bilet ve başarısız deneme var.
- Sayfa yenileme oturumu korudu. localStorage'da yalnızca `busticket.refreshToken` var, JWT yok.
- API yeni imza anahtarıyla yeniden başlatıldı: `GET /api/bookings/{pnr}` 401 → `POST /api/auth/refresh` 200 → `GET` 200 (tekrar).
- Sunucu cinsiyet kuralı: başka kullanıcı API ile 8'e erkek yolcu aldı, tarayıcıda 9'a kadın yolcu → 422, Türkçe mesaj "(Koltuk: 9)", harita tazelendi.
- Çıkış localStorage'ı temizledi, `POST /api/auth/logout` 204. Anonim `/biletlerim` → `giris?returnUrl=%2Fbiletlerim`. `returnUrl=//evil.example` → `/`. Yanlış parola genel Türkçe mesaj verdi.
- Yayın çıktısı (`dotnet publish`) ayrıca sunuldu: uygulama açıldı, konsolda CSP hatası yok.
- **API log'larında `tok_`, `eyJ` (JWT) ve yönetici parolası hiç geçmiyor.**

## Varsayımlar

1. **http ile geliştirme adresi (`Api:HttpBaseUrl`).** Web düz http sayfasından açılırsa API'nin http adresine gider (`wwwroot/appsettings.Development.json`). Geliştirme sertifikasına güvenmeden denemek için. Yayın ayarında yalnızca https `Api:BaseUrl` var.
2. **CSP `connect-src` adresleri sabit.** `https://localhost:7080` ve `http://localhost:5080` `index.html`'e yazılı. Gerçek bir dağıtımda API adresiyle birlikte değiştirilmeli (Faz 8 cilasında yapılandırılabilir hale getirilebilir).
3. **Roller ve claim adları Web'de sabit (`JwtClaims`).** Sunucudaki adlarla aynı. Contracts'a taşınmadı, çünkü sözleşmenin parçası olan JSON değil token içeriği.
4. **Türkçe adresler ve sorgu anahtarları** (`/seferler?kalkis=&varis=&tarih=`, `/sefer/{id}`, `/biletlerim`, `/giris`, `/kayit`, `/hesap/parola`). Arayüz Türkçe olduğu için.
5. **Koltuk haritası giriş yapmadan görülebilir**, seçim yapılamaz. API'deki harita zaten anonim.
6. **Biletlerim iki bölüm:** onaylı biletler ve "Tamamlanmayan işlemler" (başarısız/askıdaki denemeler, PNR'siz). Faz 4 raporunda bu seçim Faz 5'e bırakılmıştı.
7. **Satın almadan sonra yönlendirme:** `biletlerim/{pnr}?yeni=1`, başarı mesajı yalnızca bu parametreyle görünür.
8. **Test kartı seçimi radyo düğmesi, varsayılan "Başarılı ödeme".** Kart numarası istenmez, yalnızca simülatör token'ı gönderilir (§6.3).
9. **Giriş başarısız olunca form yeniden kurulur, e-posta korunur.** Parola alanını boşaltmak doğrulamayı tetikleyip "Parola gerekli." gösteriyordu.
10. **Tarayıcı konsolunda yetkilendirme bilgi log'ları kapalı** (`Microsoft.AspNetCore.Authorization` → `Warning`). Her yönlendirmede "Authorization failed" yazıyordu.
11. **Demo betiği:** firma yöneticisi e-postası `firma.yonetici@example.com` (parametreyle değişir). Dolu koltuklar için `doluluk.yolcusu@example.com` hesabı rastgele parolayla oluşturulur, parola hiçbir yere yazılmaz. Betik tekrar çalıştırılırsa aynı firmayı ikinci kez oluşturmaya çalışır ve hata verir (boş veritabanıyla kullanılmak üzere).
12. **Tema:** ana renk `#0b5cad`, MudBlazor varsayılanları.

## Bilinen eksikler ve notlar

- **Sekmeler arası çıkış eşitlenmiyor.** Bir sekmede çıkış yapılınca öbür sekme, bellekteki access token'ın süresi dolana kadar (en fazla 15 dk) açık görünür. Sonraki yenilemede oturum biter. `storage` olayıyla eşitlemek Faz 8 cilasına bırakıldı.
- **Girişe yönlendirmede koltuk seçimi kaybolur.** Anonim kullanıcı önce giriş yapmak zorunda, seçim girişten sonra yeniden yapılır.
- **Otomatik Blazor arayüz testi yok** (plan gereği, §11). Akış `docs/demo.md` ile elle doğrulanır.
- **Tek seferlik kırmızı entegrasyon testi.** Faz sonu koşularından birinde 1 entegrasyon testi başarısız oldu. Çıktı kısaltıldığı için adı kaydedilemedi. Ardından 8 tam koşu ve paralel yükte 6 entegrasyon koşusu yeşil kaldı. Bu fazda sunucu tarafında yalnızca koltuk haritası değişti. Yine de bir zamanlama hassasiyeti olabilir. Tekrar görülürse adıyla birlikte incelenecek.
- **Framework dosyaları parmak izsiz.** Tarayıcı önbelleği yeni sürümü dosya adından değil önbellek doğrulamasından anlar. Ders projesi ölçeğinde sorun değil.
- **Tarayıcı doğrulaması http profiliyle yapıldı.** Geliştirme sertifikasına sizin adınıza güvenmedim. https profili aynı kodu kullanır (yalnızca adres farklı). `dotnet dev-certs https --trust` sonrası https://localhost:7090 ile de denenebilir.
- **İptal/iade arayüzü yok** (Faz 6). Yönetici arayüzleri Faz 7'de.
