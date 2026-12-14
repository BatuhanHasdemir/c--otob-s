# BusTicket B4 bağımsız kabul incelemesi

12 Aralık 2026 · `feat/connecting-trips-purchase`

Release derlemesi ile 820 çözüm testi geçti. Bağımsız Chromium turunda tek tahsilat, iki ayrı rezervasyon ve PNR, iki PDF, tek bilet iptali ve 612 TL iade doğrulandı. Checkout ekranından çıkış, sunucudaki yenileme oturumunu açık bıraktığı için B4 kabul edilemez. Tek harita yenilemesi, PNR erişimi, bozuk hata gövdesi ve klavye işletimi için ek düzeltmeler gerekiyor.

## Git kapsamı

- İnceleme tabanı ve HEAD `31fbef9d73adfec48bbeee50e9a5e66a9667d338` (B2-R02 düzeltmesi). İzlenen origin dalıyla fark 0/0. Stage B ortak tabanı `ec3dfbeea60bbf0832def0c3ace58c5b14c7e119`. Staging alanı boştu. Uygulanabilir `AGENTS.md` bulunmadı.
- Plan §4 ve §6 B4, geliştirici teslimi ve önceki iki bağımsız kabul kaydı esas alındı. Değişiklik dört izlenen Web dosyası, izlenmeyen beş Web dosyası, bir Web test dosyası ve geliştirici tesliminden oluşuyordu. Paket, konfigürasyon, migration, API ve B1–B3 uygulama farkı yok. Bu incelemenin depodaki tek yazısı bu rapordur. [Plan](plan.md) · [B4 geliştirici teslimi](b4-developer.md) · [B3 incelemesi](b3-reviewer.md) · [B2-R02 incelemesi](b2-r02-reviewer.md)

| Dosya | Git durumu | İncelenen içerik kimliği |
| --- | --- | --- |
| [ApiException.cs](../../../src/BusTicket.Web/Api/ApiException.cs) | Değişmiş | `f93671528321` |
| [BookingDetail.razor](../../../src/BusTicket.Web/Pages/BookingDetail.razor) | Değişmiş | `ea60af13d6ee` |
| [ConnectingTrips.razor](../../../src/BusTicket.Web/Pages/ConnectingTrips.razor) | Değişmiş | `5096b34def57` |
| [MyBookings.razor](../../../src/BusTicket.Web/Pages/MyBookings.razor) | Değişmiş | `4ddeeb020053` |
| [BusTicketApi.ConnectingPurchases.cs](../../../src/BusTicket.Web/Api/BusTicketApi.ConnectingPurchases.cs) | İzlenmiyor | `5c78079fcf54` |
| [ConnectingCheckout.razor](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor) | İzlenmiyor | `990b3e5f1b52` |
| [ConnectingCheckout.razor.css](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor.css) | İzlenmiyor | `4175a1429bf7` |
| [ConnectingPurchaseDetail.razor](../../../src/BusTicket.Web/Pages/ConnectingPurchaseDetail.razor) | İzlenmiyor | `149908d5ee71` |
| [ConnectingCheckout.cs](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs) | İzlenmiyor | `d507b326b0cd` |
| [ConnectingCheckoutTests.cs](../../../tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs) | İzlenmiyor | `2c1af988b2b8` |

## Bağımsız doğrulama

| Komut | Çıkış | Bağımsız sonuç |
| --- | ---: | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | 0 uyarı, 0 hata · 3,15 sn |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | 820 başarılı, 0 başarısız, 0 atlandı · 28,04 sn |
| `dotnet test --test-modules BusTicket.Web.Tests.dll --root-directory tests/BusTicket.Web.Tests/bin/Release/net10.0 -- --filter-class '*ConnectingCheckoutTests'` | 0 | 16 başarılı, 0 başarısız, 0 atlandı · 1,35 sn |
| `git diff --check HEAD` | 0 | Boşluk hatası yok. Git dört izlenen dosya için LF → CRLF uyarısı verdi. |

.NET SDK 10.0.405 ve Microsoft.Testing.Platform kullanıldı. Tam koşu plan §6 G'nin zorunlu kapısı olduğu için bağımsız tekrarlandı. Geliştirici teslimi de 820 ve 16 vaka bildiriyor. Yukarıdaki sayılar bu incelemenin kendi çıktılarıdır. Yeni testlerde yolcu kimliği, anahtar, HTTP yöntemi, iade ve PNR denetimleri anlamlı. Bununla birlikte oturum testi `JourneyAttempt` ve taklit oturum hizmetini çalıştırıyor. Blazor bileşeninin çıkışta kaldırılmasını içermiyor. Doğrudan PNR testi elle çağrılan API yollarını denetliyor ve PNR bileşeninin ek liste isteğine bağımlılığını çalıştırmıyor. [Oturum testi](../../../tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs#L194) · [PNR testi](../../../tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs#L275)

README'nin Development HTTP profilleriyle API 5080 ve Web 5090'da çalıştırıldı. `ConnectionStrings__Default` bu inceleme için açılan `%TEMP%\busticket-b4-review-d5fd92d4bf5a\demo.db` dosyasına yönlendirildi. Üç firma, 140 sefer, beş demo hesap ve üç demo rezervasyon yüklendi. Playwright Chromium, ayrı tarayıcı bağlamları ve yalnız bu dosya kullanıldı. Bir fiyat değişimi izole SQLite'ta oluşturuldu. İstek kesme ve yanıt şekli deneyleri yerel Chromium'da uygulandı. Diğer koşularda canlı yerel API yanıtları kullanıldı.

```powershell
dotnet run --project src/BusTicket.Api --launch-profile http -c Release --no-build
dotnet run --project src/BusTicket.Web --launch-profile http -c Release --no-build
$probe = Join-Path $env:TEMP 'busticket-b4-review-d5fd92d4bf5a'
node (Join-Path $probe 'flow.cjs')
node (Join-Path $probe 'extra.cjs')
node (Join-Path $probe 'detail.cjs')
node (Join-Path $probe 'privacy.cjs')
node (Join-Path $probe 'verify.cjs')
node (Join-Path $probe 'last.cjs')
node (Join-Path $probe 'edge.cjs')
```

`verify.cjs` ve `edge.cjs` çıkış kodu 0 ile tamamlandı. Birleşik tarayıcı koşularında Playwright bekleme ve yanıt gövdesi okuma hataları oluştu. Bu koşulardan loglanan veya ayrı turda doğrulanan kontroller kanıt olarak kullanıldı. İptal sonrasındaki Türkçe metin, PNR ve PDF ayrı turda DOM ve gerçek HTTP ile yeniden okundu.

## Yolcu akışı ve sunucu kanıtı

| Denetim | Gözlenen sonuç |
| --- | --- |
| Arama ve checkout URL'si | İzmir → Ankara → Trabzon kartı iki sıralı sefer GUID'sini checkout'a taşıdı. Girişten sonra aynı adrese döndü. Örnek ekranda Ege Yıldızı Turizm 10.00–19.00 ve Karadeniz Hatları 21.00–ertesi gün 09.00. Ankara aktarması 2 saat, ayak fiyatları 680 ve 850 TL. Sayfa açılışı yalnız iki sefer haritası GET'i yaptı. |
| Yolcu sırası ve iki harita | Sayı 1–5 arasında değiştirilirken ilk yolcunun iki seçimi kaldı. İki yolcu ile Deniz İnceleme 3/1, Ekin İnceleme 1/3 seçti. İkinci yolcunun ilk yolcuya atanmış koltuğu alması reddedildi. Sunucu her ayağı kendi koltuk sırasında döndürdü, ad ve koltuk eşleşmeleri korundu. Beş yolculu 7.650 TL satışta iki ayakta beşer biletin tüm ad/koltuk eşleşmeleri ayrı ayrı karşılaştırıldı. |
| Fiyat ve koltuk yarışı | İnceleme ile ödeme arasında ikinci ayakta +25 TL değişim, gerçek 409 `trip_changed` ve `legIndex=2` üretti. Form iki seçimi korudu ve 1.555 TL için yeniden inceleme istedi. Başka hesap ikinci ayak 12. koltuğu alınca gerçek 409 `seat_unavailable` geldi. Yalnız ikinci seçim silindi. Kısıtlanan 11. koltuk kadın için reddedildi, erkek için seçildi, ardından cinsiyet tekrar değiştirildiğinde özet açılmadı ve odak ikinci haritaya gitti. Tek haritanın HTTP hatasındaki ayrı veri kaybı B4-R03'tedir. |
| Ödeme ve iki PDF | 3.060 TL işlemlerde API 201, `Confirmed` ve iki PNR verdi. `6TECD2` ve `CX8WGM` üzerinden UI'da alınan iki PDF 200 ve `%PDF-` başlıklıydı, 43.735 ve 45.624 bayt. |
| Biletlerim, eski PNR ve iptal | `VBVBKD` ve `9Z4XF9` aynı grup kartındaydı. Doğrudan kartlarda yinelenmedi. İki eski PNR URL'sinde şirket, yolcu, koltuk ve grup politikası görüldü. `VBVBKD` koltuk 3 iptal teklifi karşı ayağın PNR'sini ve kalan biletleri gösterdi. İptal 200, iade %90 ve 612 TL `Succeeded`. SQLite'ta üst işlem için tek 306.000 kuruşluk başarılı tahsilat ve tek 61.200 kuruşluk bilet iadesi vardı. İptal edilen PDF 409, diğer ayağın aktif koltuk 1 PDF'si 200 ve 45.047 bayttı. |
| Doğrudan regresyon | Doğrudan checkout 680 TL, koltuk 12, POST 201, PNR `U7YM7A`. Biletlerim'de tek kart ve eski PNR'de 44.340 baytlık geçerli PDF. Yardımcı liste 503 verdiğinde görülen yeni PNR regresyonu B4-R02'dedir. |

Her yolcu satırı koltuk çiftini kendisi taşıyor. `SeatSelection` listelerinin farklı sıralanması eşleştirme kaynağı olarak kullanılmıyor. İki ayak sunucuya ayrı gözden geçirilmiş fiyat ve zaman bilgisiyle iletiliyor. [Yolcu satırı ve yeniden yükleme](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L27) · [İstek oluşturma](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L102)

## Ödeme durumu, kayıp yanıt ve oturum

- **Kayıp POST yanıtı.** Chromium isteğini araya alıp gerçek API'ye ilettim. Sunucunun 201 ve `Confirmed` gövdesi geldiğinde Chromium'a `ERR_CONNECTION_RESET` verildi. İlk GET `/by-key` de bağlantı hatası aldı. Arayüz onay göstermedi ve durum kontrolü sundu. İkinci GET aynı anahtarla gerçek işlemi buldu. Gözlenen iz bir POST ve iki salt okunur by-key isteğiydi. Sayfa yenilemesi kimlikle GET yaptı. SQLite'ta tek tahsilat vardı. Bu kesinti tarayıcı sınırında uygulandı. API'ye yanıt iletilirken işletim sistemi düzeyinde TCP kesintisi sınanmadı. [POST ve kayıt yönetimi](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L227)
- **404 ve aynı niyet.** API'ye ulaşmadan kesilen POST sonrası gerçek by-key 404, yenileme sonrası tekrar 404. Form aynı anahtarla yeniden girildi ve beş yolculu sipariş 201 aldı. Aynı gövde ve anahtarla API tekrarı 200 ve `Idempotent-Replayed: true`, değiştirilmiş gövde 422 `idempotency_key_reuse` verdi. Canlı 202 `Pending/Unrecorded` denemesinde aynı sekmede bilinçli tekrar 200 ve iki PNR üretti. İki POST aynı anahtarı ve ödeme seçimi dışında aynı gövdeyi taşıdı. Odaklı bariyerli test çift gönderimin tek POST verdiğini doğruladı. [404 davranışı ve tekrar sınırı](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L198) · [Çift gönderim testi](../../../tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs#L154)
- **Durumlar.** Canlı tarayıcıda 202 bekleme ekranı onay göstermedi. 402 yetersiz bakiye ekranı ret gösterdi ve yeni satın alma için ayrı eylem sundu. Fiyat ve stok 409'ları yeniden inceleme gerektirdi. `Expired`, `CompensationPending`, `Compensated`, `CompensationFailed`, kayıtlı 409/422/502 ve bilet iadesinin `Pending`/ `Succeeded`/ `Failed` metinleri odaklı otomatik vakalar ile kaynakta doğrulandı. Tam tazminat hatası ve bekleyen/başarısız bilet iadesi için ayrı canlı tarayıcı senaryosu çalıştırılmadı. Başarılı bilet iadesi canlı DOM'da doğrulandı. Onay kontrolü iki onaylı Booking, iki farklı PNR ve her ayakta bilet arıyor. [Ödeme durumu metinleri](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L121) · [Terminal ve iade testleri](../../../tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs#L226)
- **Depo ve hesap yalıtımı.** `sessionStorage` içinde `connection:<kullanıcı>:<ilk sefer>:<ikinci sefer>` karşılığında sadece anahtar ve bilinen işlem GUID'si görüldü. Yolcu adı, ödeme token'ı ve JWT yoktu. Mevcut kimlik doğrulamanın opak yenileme token'ı ayrı `localStorage` kaydıdır. Bekleyen GET tutulup A hesabından çıkıldı. Aynı sekmede B hesabı boş form gördü. Eski yanıt bırakılınca B hesabında A'nın formu veya sonucu görünmedi. B ile satın alma detayı, by-key, iki PNR, aktif PDF ve iade teklifi 404 verdi. A yeniden girdiğinde bekleyen kayıt GET ile bulundu ve yenileme yeni POST üretmedi. Sunucudaki oturum iptali ayrıca başarısızdır. [Sekme anahtarı ve depo](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L151) · [Sahiplik filtresi](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs#L79)
- **İstemci uyumluluğu.** Ortak bearer istemcisi, idempotency başlığı ve iptal token'ı kullanılıyor. Yeni istemci satın alma gövdesi, JWT veya ödeme token'ı günlüğe yazmıyor. Hata yanıtındaki satın alma kimliği ayrıntı okumak için kullanılıyor. Arayüzde görünür durum ve finans verisi yetkili detaydan geliyor. Beklenmeyen ProblemDetails tiplerindeki ayrıştırma kusuru B4-R04'tedir. [İstemci](../../../src/BusTicket.Web/Api/BusTicketApi.ConnectingPurchases.cs#L23) · [Yetki başlığı](../../../src/BusTicket.Web/Auth/AuthMessageHandler.cs#L14)

## Tarayıcı, mobil ve erişilebilirlik

1360×900 görünümde iki haritanın üst konumu 834 px ve belge genişliği 1360 px idi. Beş yolcuyla 360×800 görünümde haritalar dikey olarak 2333/3072 px konumlarında, iki haritanın görünür ve içerik genişlikleri 304 px idi. Belge 360 px kaldı. Türkçe saat, tarih ve para metinleri, gece yarısını aşan ikinci ayak dahil gerçek DOM'da görüldü. Tab, Space ve Enter ile iki haritadan seçim yapıldı. Boş özette odak birinci ad soyad alanına, cinsiyet değişimiyle uyuşmazlıkta ikinci harita başlığına taşındı. `role=status`, `aria-live=polite` ve hata için `role=alert` DOM'da mevcut. Ok tuşu ve harita bağlamı açığı B4-R05'tedir. Fiziksel mobil cihaz ve ekran okuyucu ses çıktısı ölçülmedi. [Harita yerleşimi](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor.css#L8) · [Odak ve canlı durum](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L289)

## Bulgular

### B4-R01 · P1 · Checkout'tan çıkış sunucudaki oturumu iptal etmiyor

**Beklenen.** Çıkışta checkout istekleri sonlandırılır ve normal oturum kapatma akışı sunucudaki yenileme ailesini iptal eder. **Gözlenen.** Kimlik durumu bildirimi yetkili sayfayı kaldırıp `Dispose` çalıştırabiliyor. Aynı `Session.Changed` çağrısındaki checkout dinleyicisi ardından kapatılmış `_scope` üzerinde `Cancel` çağırıyor. `SetCurrent(null)` sırasında yükselen istisna sunucu çıkış çağrısına ulaşılmasını engelliyor. [Dinleyici](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L191) · [Dispose](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L378) · [Kimlik bildirimi](../../../src/BusTicket.Web/Auth/JwtAuthenticationStateProvider.cs#L78) · [Sunucu çıkış çağrısı](../../../src/BusTicket.Web/Auth/SessionManager.cs#L86)

**Yeniden üretim ve etki.** Checkout'ta `Çıkış yap` seçildi. Gerçek 202 sonrasında gecikmiş durum GET'iyle ve ayrıca istek yokken tekrarlandı. Chromium `ObjectDisposedException: CancellationTokenSource_Disposed` yazdı. Tarayıcı yerel token kaydını sildi ve `/giris` adresine gitti. `POST /api/auth/logout` sayısı **0**. İstek olmayan turda o oturumun SQLite `RefreshTokens.RevokedAtUtc` değeri çıkış sonrasında hâlâ NULL idi. Kontrol olarak Biletlerim'den çıkış bir POST yaptı ve ilgili satır iptal edildi. Checkout çıkışı, açılmış yenileme oturumunu kullanıcının çıkış eylemine rağmen sunucuda geçerli bırakıyor. İkinci hesabın eski işlemi gördüğüne dair bulgu yok.

**Hedefli tekrar.** Kimlik bildirimi ve kaldırılmış bileşenin iptal işlemini güvenli, yinelenebilir hale getirin. Bekleyen GET ile ve boş formda çıkışı tarayıcıdan tekrar edin. Her koşuda sıfır bileşen istisnası, bir çıkış POST'u, sunucu kaydının iptali ve aynı sekmede ikinci hesabın form yalıtımı doğrulansın.

### B4-R02 · P2 · Yardımcı sorgular geçerli eski PNR'yi kullanılamaz hale getiriyor

**Beklenen.** Sahibi için 200 veren PNR, yardımcı liste kesintisinde de doğru yolcu ve biletleri göstermeli. Grup üyeliği geçici olarak çözülemiyorsa ilgili iptal bağlamı güvenli biçimde ayrıca ele alınmalı. **Gözlenen.** PNR, bütün doğrudan listeye ve gerektiğinde özet ile grup detaylarına bağlanıyor. Tek yardımcı hata tüm PNR görünümünü kapatıyor. En yeni gruptan başlayarak yapılan sıralı tarama, hedefle ilgisiz ilk hatada da duruyor. [PNR ve grup araması](../../../src/BusTicket.Web/Pages/BookingDetail.razor#L181) · [Hata görünümü](../../../src/BusTicket.Web/Pages/BookingDetail.razor#L16)

**Yeniden üretim ve etki.** Chromium'da `GET /api/bookings/U7YM7A` gerçek 200 iken yalnız `GET /api/bookings` için 503 verildi. Genel hata gösterildi ve PDF düğmesi kayboldu. Eski `6TECD2` grup PNR'sinde yalnız hedefle ilgisiz daha yeni grubun detayına 503 verildiğinde de aynı sonuç çıktı. Var olan doğrudan ve aktarmalı biletler, ilgisiz uç geçici olarak hata verince kullanılamıyor. PDF API'sinin kendi sahiplik koruması geçerli.

**Sorgu maliyeti.** Sekiz kayıtlı gerçek geçmişte Biletlerim iki listeye ek sekiz detay GET'i yaptı. Bileşen aynı kimlikle tekrar çizildiğinde yeni GET gözlenmedi. Sayfaya yeniden giriş örnekteki 10 isteği yeniden başlatır. En eski onaylı PNR için üç ön okuma ve dört sıralı grup detayı gözlendi. Geçmiş büyüdükçe maliyet liste ekranında tüm gruplarla, eski PNR'de hedef öncesindeki onaylı gruplarla büyür. Üst sınır veya ertelenmiş yükleme yok. Bir kartın detay hatası kart seviyesinde kalıyor ve tekrar eylemi var. Grup listesi geciktirilip doğrudan liste boş döndürüldüğünde yüklenme göstergesi kaldı ve yanlış boş durum görülmedi. İptal sonrası ilgili kartın detayı yeniden okundu ve 612 TL iade ile diğer aktif bilet birlikte görüldü. Büyük üretim geçmişinde gecikme ölçülmedi. Bu ölçekte kabul sorunu istek sayısından önce gerçekleşen PNR erişim kaybıdır. [Kart başına detay](../../../src/BusTicket.Web/Pages/MyBookings.razor#L17) · [Aynı kimlikle yükleme denetimi](../../../src/BusTicket.Web/Pages/ConnectingPurchaseDetail.razor#L81)

**Hedefli tekrar.** Başarılı PNR okumasını yardımcı sorguların hata yolundan ayırın ve grubun iptal politikasını ek güvenli bir durum olarak ele alın. Doğrudan liste ve ilgisiz grup detayı için ayrı 503 deneylerinde mevcut bilet/PDF erişimini, başarısız iptal bağlamını, başarılı yenilemeyi ve artan geçmişte istek sayısını doğrulayın. Bu bulgu tek başına yeni bir backend sözleşmesi gerektirmiyor.

### B4-R03 · P2 · Bir haritanın yenileme hatası iki ayağın seçimlerini siliyor

**Beklenen.** Bir ayaktaki hata, diğer ayaktaki seçim ve yolcu bilgilerini korumalı. Etkilenen haritanın durumu yeniden doğrulanabilmeli. **Gözlenen.** `Task.WhenAll` içindeki tek HTTP hatası `Run` yoluna ulaşıyor. Ödeme henüz başlamadığı için `_form = null` oluyor. [İki haritanın yüklenmesi](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L245) · [Formu silen hata yolu](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L345)

**Yeniden üretim ve etki.** Geçerli yolcu ve ilk ayakta 12. koltuk varken `Koltukları yenile` tıklandı. Sadece ikinci harita GET'ine Chromium bağlantı kesintisi verildi. Form bütünüyle kayboldu ve tekrar sonrası ad ile iki koltuk boştu. Özellikle beş yolculu checkout'ta geçici bağlantı sorunu tüm yeniden girişi gerektiriyor. İki GET başarılı olup yalnız koltuk doluluğu değiştiğinde model doğru ayağı temizliyor.

**Hedefli tekrar.** Mevcut formu tutun ve yenilemenin başarısız olduğu ayağın tekrar denenmesini sağlayın. İkinci ayakta tek kesinti, birinci ayakta seçimin korunması, ardından başarılı yenileme ve gerçek koltuk kaybı aynı turda doğrulansın.

### B4-R04 · P2 · Hatalı ProblemDetails alanı yerelleştirilmiş hata yolunu kesiyor

**Beklenen.** Tanınmayan veya yanlış türdeki isteğe bağlı hata alanları atlanıp anlamlı bir checkout mesajı gösterilmeli. **Gözlenen.** Yeni `purchaseId` ve `legIndex` tür denetiminden geçiyor. Ortak ayrıştırıcı `errors` dizisinin elemanlarında doğrudan `GetString()` çağırıyor. `seatNumbers` okunurken `Number` türü kontrol edilse de tamsayıya sığma kontrolü yok. [ProblemDetails okuyucu](../../../src/BusTicket.Web/Api/ApiException.cs#L68) · [Alan hataları](../../../src/BusTicket.Web/Api/ApiException.cs#L94) · [Checkout geri dönüşü](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L352)

**Yeniden üretim ve etki.** Chromium'da kontrollü HTTP 409, `purchaseId: {}`, `legIndex: "two"` ve `errors: {"test":[7]}` içerdi. Blazor `InvalidOperationException: JsonElementHasWrongType, String, Number` verdi ve checkout uyarısı görünmedi. Ayrı 409 deneyinde kesirli bir `seatNumbers` elemanı ödeme hatası yerine sekme deposu hatasına düşen `FormatException` üretti. İki durumda da bozuk yanıt kullanıcıyı doğru ödeme sonucuna yönlendiremiyor. Normal yerel API bu bozuk gövdeleri üretmedi. Bu ortak ayrıştırma davranışı tabanda da vardı ve B4 ödeme yolunda tekrarlanabilir.

**Hedefli tekrar.** Alan dizilerinde tür ve aralık denetimi yapın. Geçersiz GUID, sınır dışı veya kesirli koltuk, sayısal alan mesajı, boş ve JSON olmayan gövdeyle ödeme hatasını tekrar deneyin. Uygun genel uyarıyı, geçerli diğer alanların korunmasını ve durum sorgusuna erişimi doğrulayın.

### B4-R05 · P2 · Ok tuşları koltuklar arasında dolaşmıyor

**Beklenen.** İstenen klavye davranışı iki haritada da Tab, yön tuşları ve Space/Enter ile seçim, ayak ve etkin yolcu bağlamının erişilebilir olmasıdır. **Gözlenen.** Koltuklar bağımsız yerel düğmeler. Harita düzeyinde yön tuşu davranışı yok. İç grupların ikisi de `Koltuk haritası` adını taşıyor. Koltuk adı seçimi veya kısıtı içeriyor ama ait olduğu yolcuyu belirtmiyor. Dış ayak başlıkları ve yolcu form etiketleri mevcut. [Harita DOM'u](../../../src/BusTicket.Web/Components/SeatMap.razor#L3) · [Checkout harita ve yolcu bağlamı](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L133)

**Yeniden üretim ve etki.** Chromium'da birinci ayak 3. koltuğa odaklanıp Sağ Ok verdim. Odak aynı koltukta kaldı. Tab, 4. koltuğa geçti ve Space/Enter etkinleştirdi. Harita bu yolla kullanılabiliyor fakat iki dolu haritada koltuklar arasında gitmek uzun bir Tab dizisi gerektiriyor. Seçili koltuğun adı `Koltuk 1: seçili` idi ve aktif yolcu değişince hangi yolcuya ait olduğu düğme adından anlaşılmadı.

**Hedefli tekrar.** İki haritada seçilebilir koltuklar için yön tuşu hareketi ve ayak/yolcuya özgü erişilebilir bağlam sağlayın. 360 px'de beş yolcuyla iki harita arasında Tab, yön tuşu, Space/Enter ve ilk hataya odak regresyonunu DOM'da tekrar edin.

## Önceki bulgular ve zorunlu düzeltme

B2-R02 kapalı. B2-R03 (P3, gerçek HTTP iletim kesintisi için kalıcı regresyon), B2-R04 (P3, bağlantı açılışında iptal temizliği), B3-R01 (P2, eşzamanlı kurtarmada eski firma iade özeti) ve B3-R02 (P3, geçmiş iade taramasının maliyeti) önceki derecelerinde. Bu incelemedeki geçici Chromium kesinti deneyi B2-R03 için kalıcı test oluşturmadı. [B2-R02 yeniden inceleme](b2-r02-reviewer.md) · [B3 incelemesi](b3-reviewer.md)

B4-R01 P1 kabul engelidir. B4-R02 eski PNR erişimi, B4-R03 tek ayak yenilemesi, B4-R04 bozuk hata ayrıntısının işlenmesi ve B4-R05 klavye gereksinimi için başarısız kontroller de düzeltme sonrası yeniden gösterilmeli. Release ve tam çözüm kapıları başarılı olsa da B4 kullanıcı kabulüne hazır değil.

CHANGES REQUIRED — NOT READY
