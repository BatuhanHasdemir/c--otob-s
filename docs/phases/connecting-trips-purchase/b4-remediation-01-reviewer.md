# BusTicket B4 Remediation 01 bağımsız yeniden incelemesi

12 Aralık 2026 · `feat/connecting-trips-purchase`

Önceki beş bulgunun temel davranışları düzeltildi. Üç checkout çıkışında sunucu doğru yenileme oturumunu iptal etti. Gerçek 12 işlemlik geçmişte bütün kartlara ve en eski PNR’ye ulaşıldı. A’nın geciken yanıtı salındığında B’nin ekranı ve işlem durumu sabit kaldı. Açık çıkıştan sonra A’nın satın alma anahtarı ve işlem kimliği B’nin kullandığı sekmenin ham `sessionStorage` kaydında okunabildi. Bu yeniden incelemede istenen saklı niyet yalıtımı bu nedenle başarısızdır (B4-R06).

## Git kapsamı ve zorunlu kapılar

HEAD, izlenen origin dalı ve B4 inceleme tabanı `31fbef9d73adfec48bbeee50e9a5e66a9667d338`. Dal farkı `0/0`, staging alanı boştu. Stage B ortak tabanı `ec3dfbeea60bbf0832def0c3ace58c5b14c7e119`. Uygulanabilir `AGENTS.md` bulunmadı. Remediation 01 ayrı bir commit olarak bulunmadığından önceki B4 incelemesindeki dosya kimliklerini mevcut çalışma ağacıyla karşılaştırdım. İnceleme B4 uygulama ve test farklarıyla sınırlıydı. Başlangıç teslimleri ve önceki inceleme kaydı da okundu. [Plan §4 ve §6](plan.md) · [B4 geliştirici teslimi](b4-developer.md) · [B4 ilk inceleme](b4-reviewer.md) · [Remediation 01 geliştirici teslimi](b4-remediation-01-developer.md)

| Remediation 01 dosyası | Durum | İncelenen Git blob öneki |
| --- | --- | --- |
| `src/BusTicket.Web/Api/ApiException.cs` | Değişmiş | `88f60b8d7dc3` |
| `src/BusTicket.Web/Components/SeatMap.razor` | Değişmiş | `a92ec609ac9c` |
| `src/BusTicket.Web/Pages/BookingDetail.razor` | Değişmiş | `396526b002fc` |
| `src/BusTicket.Web/Pages/MyBookings.razor` | Değişmiş | `5b4e6eea9032` |
| `src/BusTicket.Web/wwwroot/index.html` | Değişmiş | `12673c560e3a` |
| `src/BusTicket.Web/Pages/ConnectingCheckout.razor` | İzlenmiyor | `c804e359fdd1` |
| `src/BusTicket.Web/Purchase/ConnectingCheckout.cs` | İzlenmiyor | `4e1107467f03` |
| `src/BusTicket.Web/wwwroot/js/seat-map.js` | İzlenmiyor | `0ffe2f7d37d9` |
| `tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs` | İzlenmiyor | `c07150e38e8f` |
| `tests/BusTicket.Web.Tests/b4-browser.cjs` | İzlenmiyor | `da81b1017f41` |

B4’ten gelen `ConnectingTrips.razor` (`5096b34def57`), `BusTicketApi.ConnectingPurchases.cs` (`5c78079fcf54`), `ConnectingCheckout.razor.css` (`4175a1429bf7`) ve `ConnectingPurchaseDetail.razor` (`149908d5ee71`) önceki inceleme içeriğiyle aynı. Akış bağımlılıkları olarak incelendi. Sunucu, migration, paket veya yapılandırma değişikliği yoktu. Bu incelemenin depodaki tek yazısı bu rapordur.

| Bağımsız komut | Çıkış | Sonuç |
| --- | ---: | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | PASS · 0 uyarı, 0 hata · 5,60 sn |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | PASS · 828 başarılı, 0 başarısız, 0 atlandı · 40,00 sn |
| `dotnet test --test-modules BusTicket.Web.Tests.dll --root-directory tests/BusTicket.Web.Tests/bin/Release/net10.0 -- --filter-class '*ConnectingCheckoutTests'` | 0 | PASS · 24 başarılı, 0 başarısız, 0 atlandı |
| `git diff --check HEAD` | 0 | PASS · Boşluk hatası yok. Git LF → CRLF uyarıları verdi. |

Tam çözüm, plan §6 G kapısı için .NET SDK 10.0.405 ve Microsoft.Testing.Platform ile tekrarlandı. Odaklı testlerde yakalanmış dinleyicinin `Dispose` sonrasında çağrılması, iki çıkış döngüsü, aynı idempotency anahtarıyla GET ve karma alanlardan geçerli değerlerin korunması için sonuç denetimleri var. Bileşenin gerçek yaşam döngüsü ayrıca Chromium’da çalıştırıldı. [Web testleri](../../../tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs#L24)

## Tarayıcı ortamı

README Development HTTP profilleri, Node 24.21.0 ve Playwright Core 1.64.1 Chromium kullanıldı. `ConnectionStrings__Default`, inceleme için açılan `%TEMP%\busticket-b4r01-independent-3341c3d82b\demo.db` dosyasına yönlendirildi. Üç firma, 140 sefer, beş demo hesap ve üç rezervasyon yüklendi. Satış, iptal ve oturum kayıtları bu dosyada oluştu. Deneyler ayrı Chromium bağlamlarında, hesap değiştirme ise aynı sekme ve belge içinde yürütüldü. Aşağıdaki geçici betiklerin son koşuları çıkış 0 verdi. İlk deneylerde mobil haritaların merkez hizası ve SQLite’taki kuruş birimi için hatalı test beklentileri düzeltildi. İptal edilen biletin sahibine verilen PDF yanıtı gerçek sözleşmeye göre 409 olarak doğrulandı.

İnceleme için başlatılan iki sunucu durduruldu. İzole SQLite dosyası saklandı.

```powershell
dotnet run --project src/BusTicket.Api --launch-profile http -c Release --no-build
dotnet run --project src/BusTicket.Web --launch-profile http -c Release --no-build
$probe = Join-Path $env:TEMP 'busticket-b4r01-independent-3341c3d82b'
node (Join-Path $probe 'logout.cjs')
node (Join-Path $probe 'logout-restore.cjs')
node (Join-Path $probe 'history.cjs')
node (Join-Path $probe 'seats.cjs')
node (Join-Path $probe 'payments.cjs')
node (Join-Path $probe 'price.cjs')
node (Join-Path $probe 'rate.cjs')
```

## B4-R01 · P1 · CLOSED · Sunucu oturumunun iptali

**PASS.** Her çıkış öncesinde tarayıcıdaki yenileme token’ının SHA-256 özetiyle `RefreshTokens.TokenHash` eşleştirildi, satırın `AspNetUsers` sahipliği ve başlangıçta `RevokedAtUtc = NULL` doğrulandı. Üç senaryoda da yerel token silindi, kimlik görünümü değişti ve tek `POST /api/auth/logout` 204 ile tamamlandı. Yakalanan sayfa hatası ve işlenmemiş yaşam döngüsü istisnası sıfırdı. `EndScope` iptalden önce referansı ayırıyor. Tekrarlanan `Dispose` ve daha önce yakalanmış dinleyici testi geçti. [Bileşen yaşam döngüsü](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L209) · [Scope temizliği](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L436) · [SessionManager](../../../src/BusTicket.Web/Auth/SessionManager.cs#L86)

| Checkout durumu | SQLite yenileme satırı | Çıkış POST / HTTP | SQLite `RevokedAtUtc` (UTC) |
| --- | --- | --- | --- |
| A, boş form | `01A26B19-50C6-7EB7-A989-76E86B6FF84B` | 1 / 204 | `2026-12-12 16:32:31.7443274` |
| A, durum GET’i bekliyor | `01A26B19-5C6A-70CA-A934-4CDE9753611C` | 1 / 204 | `2026-12-12 16:32:37.2777265` |
| B, gerçek 402 ve ret görünümü sonrası | `01A26B19-6BD8-77CD-96E6-660E4CAE3064` | 1 / 204 | `2026-12-12 16:32:40.3096019` |

### Geciken yanıt ve hesap yalıtımı

**PASS · Ekran ve uygulama durumu.** A’nın checkout POST’u gerçek 202 üretti. Aynı anahtarla sunucuda kesinleştirilen işlemin A kimlikli durum GET’i, A’nın yolcu adını içeren gerçek `200 Confirmed` döndürdü. Chromium’da yalnız bu GET’in yanıtını `fetch` dönüşünde tuttum. Çıkış özgün isteğin iptal sinyalini tetikledi. B aynı belge ve aynı iki seferde giriş yaptığında boş form açıldı. B’ye bir ad ve 15/16 koltukları girildikten sonra A’nın gecikmiş yanıtını serbest bıraktım ve `fetch` dönüşünü gözledim. B’nin DOM’u, yolcu alanları, koltukları, işlem durumu ve kart seçici görünümü aynı kaldı. B’nin checkout’u girişten sonra yalnız kendi depolama anahtarını okudu. Yanıt salındıktan sonra depoya yazım olmadı. A’nın SQLite satırı iptal edilmişti ve B’nin satırı etkin kaldı. A geri giriş yaptığında kendi işlemini aynı sekmede durum GET’iyle açabildi.

**FAIL · Ham sekme deposu.** B etkin oturumdayken A’nın kaydı doğrudan `sessionStorage` üzerinden okunabiliyordu. Bu sonuç, istenen saklı satın alma niyeti yalıtımı dahil değerlendirildiğinde hesap değiştirme senaryosunun tamamını başarısız kılar. A’nın kayıtlı konumu ve değeri B’nin girişinden önce ve gecikmiş yanıt salındıktan sonra aynıydı. Ayrıntılar B4-R06’da. [Kullanıcıya göre depo anahtarı ve değer](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L151)

## B4-R02 · P2 · CLOSED · PNR ve PDF erişimi

**PASS.** Doğrudan PNR 200 ve doğrudan rezervasyon listesi 503 iken bilet gösterildi, PDF 200 ve `%PDF-` başlıklı 44.909 bayt döndü. İptal kapalı kaldı. Tekrar eylemi yalnız listeyi okudu ve iptali açtı. Aktarmalı PNR 200 iken ilgisiz daha yeni grup 503 döndü. Arama hedefe devam etti, doğru bağlam bulundu ve 45.454 baytlık PDF indirildi. Eşleşen grubun kendisi 503 verdiğinde iptal kapalı kaldı ve 45.398 baytlık PDF erişilebilirdi. Tekrar yalnız başarısız grup detayını okudu, grup politikası ve iptal açıldı. Diğer demo hesap için iki yabancı PNR, grup detayı ve PDF HTTP 404 döndü. Yabancı PNR sayfası yardımcı sorgu göndermedi ve bilet, şirket veya yolcu bilgisi göstermedi. [Birincil PNR ve yardımcı arama](../../../src/BusTicket.Web/Pages/BookingDetail.razor#L201)

### 12 gerçek satın alma · PASS

Bir ayrı yolcu hesabına gerçek API üzerinden 12 onaylı aktarma satın alındı ve SQLite’ta sayıldı. Chromium’da 12 kartın ve 24 PNR bağlantısının tamamı görüldü. Sayaçlar tarayıcıdaki bilet ve aktarmalı işlem GET’lerini kapsar. Doğrudan koleksiyon, grup özet koleksiyonu, birincil PNR ve grup detayı ayrı sayıldı.

| Eylem | Doğrudan liste | Grup özeti | Birincil PNR | Grup detayı |
| --- | ---: | ---: | ---: | ---: |
| Biletlerim ilk yükleme | 1 | 1 | 0 | 5 |
| Doğrudan listeyi tekrar deneyip aynı kullanıcıyla yeniden çizim | 1 | 0 | 0 | 0 |
| Başarısız tek grup kartını tekrar deneme | 0 | 0 | 0 | 1 |
| Kartları 5’ten 10’a çıkarma | 0 | 0 | 0 | 5 |
| Kartları 10’dan 12’ye çıkarma | 0 | 0 | 0 | 2 |
| Sayfadan ayrılıp geri gelme | 1 | 1 | 0 | 5 |
| En eski PNR, ilk adım, en yeni grup 503 | 1 | 1 | 1 | 5 |
| En eski PNR, ikinci adım | 0 | 0 | 0 | 5 |
| En eski PNR, üçüncü adım, eşleşme | 0 | 0 | 0 | 2 |

En eski PNR’de ilk adım ve PDF indirmesi 838 ms içinde tamamlandı. İki devam eylemi dahil eşleşme 1.070 ms sürdü. Bunlar yerel tek koşu süreleri. Grup özeti tek çağrıda tüm geçmişi taşıyor. Kartlar her gruba bir detay isteği gönderiyor. Eski PNR araması her adımda en fazla beş sıralı detay okuyor ve en eski kayıt için toplam iş geçmişle doğrusal büyüyor. Bu ölçekte birincil bilet ve PDF erişimi bu işten ayrıldığı, devam düğmesi son gruba kadar çalıştığı ve tekrar bir detaya indiği için ayrı bir kabul bulgusu açılmadı. Üretim gecikmesi ölçülmedi. [Kart sınırı](../../../src/BusTicket.Web/Pages/MyBookings.razor#L17) · [Kartın kimlik denetimi](../../../src/BusTicket.Web/Pages/ConnectingPurchaseDetail.razor#L81) · [Beşli PNR araması](../../../src/BusTicket.Web/Pages/BookingDetail.razor#L266)

## B4-R03 · P2 · CLOSED · Tek ayak yenilemesi

**PASS.** Hem bir hem beş yolcuyla yalnız ikinci harita GET’i `net::ERR_FAILED` aldı. Adlar, cinsiyetler ve iki ayaktaki seçimler aynen kaldı. İkinci ayak doğrulanmamış olarak gösterildi. Özet düğmesi devre dışıydı, ödeme düğmesi yoktu ve satın alma POST sayısı sıfırdı. İlk yenileme ve ikinci ayağın yeniden denenmesi boyunca birinci/ikinci harita GET sayıları sırasıyla `1/2` idi. Başarılı tekrar bütün geçerli seçimleri korudu. Ayrı hesabın gerçek 201 satışından sonra yenileme yalnız ikinci ayaktaki 1. koltuğu, beş yolculu turda yalnız ikinci ayaktaki 5. koltuğu kaldırdı. Sağlam ayak ve diğer yolcular aynı kaldı. Özet denemesi ikinci harita başlığına odaklandı ve POST oluşmadı. Ayrı fiyat deneyinde gerçek 409 sonrası ₺1.530,00 → ₺1.580,00 gösterildi, form korundu ve yeni tutar yeniden onay isteyene kadar ödeme düğmesi açılmadı. [Harita durumu ve tekrar](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L272) · [Ödeme koşulu](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L377)

## B4-R04 · P2 · CLOSED · Hata gövdesi ve ödeme belirsizliği

**PASS.** Chromium’da on ayrı 409 gövdesi verildi. Boş, HTML, eksik JSON, dizi, metin ve `null` kökler, `errors.test: [7]`, hatalı `purchaseId`, hatalı ayak değeri ve kesirli, negatif veya Int32 dışı koltuk değerleri işlendi. Karma gövdede geçerli ayak ve koltuklar ile geçerli/geçersiz hata mesajları birlikte verildi. Her vakada tek POST’u, aynı idempotency anahtarıyla otomatik by-key GET ve Türkçe “Ödeme sonucu doğrulanamadı” durumu izledi. GET 404 iken kesin ret veya yeni satın alma eylemi sunulmadı. Karma vakada manuel sorgu da aynı anahtarı kullandı ve POST sayısı bir kaldı. Odaklı test geçerli GUID, ayak, koltuklar ve alan mesajının ayrıştırmada korunduğunu doğruladı. Doğrudan satışta bozuk 409, geçerli `Koltuk: 3` bilgisini Türkçe hata mesajında gösterdi. Ardından doğrudan satış ve PDF başarılı oldu. [Ortak ayrıştırıcı](../../../src/BusTicket.Web/Api/ApiException.cs#L55) · [Belirsiz ödeme yolu](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L237) · [Karma alan testi](../../../tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs#L66)

## B4-R05 · P2 · CLOSED · Klavye ve erişilebilirlik

**PASS.** 1360×900’de tek yolcu, 360×800’de beş yolcu ile Chromium’da Tab ve Shift+Tab odağı ileri ve geri taşıdı. Sağ, aşağı, sol ve yukarı oklar birinci haritada `1 → 2 → 6 → 5 → 1`, ikincide `1 → 2 → 5 → 4 → 1` üretti. Space ilk haritada, Enter ikinci haritada düğmeyi seçti. İki grup ayrı ayak ve etkin yolcu adını bildirdi. Beşinci yolcu etkinken birinci yolcunun seçili koltuğu erişilebilir adında sahibini korudu. Gerçekte dolan koltuk devre dışıydı, `aria-pressed=false` idi ve mobil turda Tab sırası üzerinden atlandı. İlk geçersiz ad alanı ve eksik seçimde ikinci harita başlığı odaklandı. Canlı bölgede yolcu, ayak ve seçim metni gözlendi. Mobilde iki harita dikeydi, ikisinde de taşma yoktu ve belge 360 px kaldı. Masaüstünde iki harita yan yanaydı ve belge 1360 px kaldı. Doğrudan haritada ok ve Space çalıştı. Script bir kez belgeye bağlandı. DOM yeniden çizimi ve sayfa geçişleri sırasında dinleyici sayısı bir kaldı. Dinleyici hedef haritayı olay anında buluyor ve düğme referansı saklamıyor. Fiziksel cihaz ve ekran okuyucu ses çıktısı **SKIP**. [Ortak harita](../../../src/BusTicket.Web/Components/SeatMap.razor#L3) · [Klavye olayı](../../../src/BusTicket.Web/wwwroot/js/seat-map.js) · [Script kaydı](../../../src/BusTicket.Web/wwwroot/index.html#L22)

## Chromium otomasyonundaki üç kesinti

| Önceki kesinti | Bağımsız değerlendirme |
| --- | --- |
| 202 gövdesinde `Network.getResponseBody` | Playwright/CDP gövde okuma sorunu. İlk günlükte HTTP 202 ve CDP’nin gövdeye erişemediği görülüyor. Bağımsız Chromium 202, bekleyen ekran, sunucuda işlem kimliği ve sonraki gerçek GET’i doğruladı. Betik 202 gövdesini DevTools’tan sonradan istemek yerine yetkili by-key GET’i veya ağ katmanında önceden yakalanan gövdeyi kullanmalı. Eski CDP zamanlama koşulu ayrıca tetiklenmedi. |
| `Route is already handled` | Playwright istek tutma sıralaması. Çıkış özgün GET’i iptal etti. Devam betiğinin aynı isteğe sonradan `continue()` uyguladığı hata günlüğünde görülüyor. Geç yanıt sınaması tek salım bariyeri ve gerçek yanıtla tamamlandı. Betik iptal edilmiş route’u ikinci kez kullanmamalı ve geciken yanıtın salındığını ayrıca beklemeli. |
| Mobil geçmişte oturum geri yüklenemedi | Varsayılan auth sınırıyla aynı belirti üretildi. 360 px’de ardışık tam sayfa geçişleri sekiz refresh 200’den sonra 429 ve `Retry-After: 60` verdi. `SessionManager` aynı uyarıyı yazdı, girişe yönlendirdi ve refresh token’ı korudu. Önceki günlük HTTP durumunu saklamadığı için o koşunun kesin nedeni açık. Gerçek 12 kayıtlık geçmiş SPA geçişleriyle tamamlandı. Birleşik betik sert gezinmeleri azaltmalı ve auth durumlarını kaydetmeli. |

## Odaklı regresyon ve önceki kanıt

- Gerçek satışta sunucu 201 döndü, Chromium’a POST yanıtı kesildi. Tarayıcı tek POST ve aynı anahtarlı tek GET 200 ile işlemi buldu. SQLite’ta tek `Charge`, 153.000 kuruş vardı. `CMMMCE` ve `HPSZB6` ayrı onaylı rezervasyonlara aitti ve PDF’leri sırasıyla 43.643 ve 44.428 bayttı. Kontrollü aynı gövdeli API tekrarı aynı işlemi 200 ile döndürdü. Değişik gövde 422 verdi ve ikinci tahsilat yazılmadı.
- İlk bilet iptali 200 döndü. DOM’da `%90`, ₺612,00 ve `İade edildi` görüldü. SQLite’ta tek 61.200 kuruşluk `TicketRefund` vardı. İptal edilen PDF sahibi için 409 verdi. İkinci ayak PDF’si 200 ve 44.428 bayt ile erişilebilir kaldı. Doğrudan Chromium satışı 201, PNR `84UMAZ` ve 45.924 baytlık PDF ile tamamlandı.
- B1–B3 sahiplik, yarış ve parasal sınır testleri tam çözüm koşusunda geçti. Şirket kapsamı, migration, restart ve eşzamanlı kurtarmanın ayrı manuel senaryoları yeniden yürütülmedi. Önceki bağımsız kabullerin kapsamı esas alındı. B2-R03 (P3), B2-R04 (P3), B3-R01 (P2) ve B3-R02 (P3) önceki düzeylerinde. [B2-R02 incelemesi](b2-r02-reviewer.md) · [B3 incelemesi](b3-reviewer.md)

## B4-R06 · P2 · OPEN · Çıkıştan sonra önceki hesabın saklı niyeti okunabiliyor

**Beklenen.** Açıkça çıkış yapan A’nın saklı satın alma niyetinin B tarafından kullanılan aynı sekmede okunamaması isteniyor. **Gözlenen.** `JourneyAttempt` hesap ve sefer çiftini anahtara ekliyor. Değer olarak idempotency anahtarı ve satın alma GUID’sini saklıyor. Checkout çıkışı bu değeri silmiyor. B’nin uygulama akışı kendi anahtarını kullanırken A’nın girdisi ham depoda okunabiliyor. Kayıtta ad, cinsiyet, koltuk veya ödeme token’ı bulunmadı. Yetkili sunucu okumaları ve B’nin ekrandaki durumu yalıtıldı. [Depolama ve geri yükleme](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L151) · [Oturum değişimi](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L211)

**Yeniden üretim ve etki.** Aynı sekmede A ile satın alma başlatın ve kayıtlı durum GET’ini bekletin. A’dan çıkın ve B ile aynı checkout’a girin. Geciken A yanıtını salın. `Object.entries(sessionStorage)` içinde A’nın kullanıcı/sefer anahtarı ve önceki `anahtar|işlemKimliği` değeri durur. Bu değer aynı sekmeyi kullanan sonraki kişinin önceki hesaba ait satın alma denemesini tanımlamasına izin verir. Test değeri B’nin uygulama ekranında gösterilmedi ve B adına yetkili bir bilete erişim sağlamadı.

**Hedefli tekrar.** Açık çıkışta önceki hesabın ham sekme kaydının sonraki hesap tarafından okunamadığını, geciken yanıtın bu kaydı yeniden yazamadığını ve oturum süresi dolduktan sonra aynı hesapla işlem durumunun yeniden okunabildiğini Chromium’da gösterin. A için bir çıkış POST’u ve doğru SQLite iptalini yeniden denetleyin.

B4-R01–R05 kapalı. Bu yeniden incelemede açıkça istenen saklı niyet yalıtımı için B4-R06 düzeltmesi ve ardından aynı sekmede iki hesapla doğrulama gerekiyor. 12 işlemlik geçmiş ve diğer zorunlu kapılar başarılı.

CHANGES REQUIRED — NOT READY
