# B4 Remediation 02 · Geliştirici teslimi

12 Aralık 2026 · `feat/connecting-trips-purchase` · HEAD `31fbef9d73adfec48bbeee50e9a5e66a9667d338` · Bağımsız inceleme bekliyor

B4-R06 için açık çıkışta ilgili hesabın bu sekmedeki aktarmalı satın alma kayıtları temizleniyor. Release derlemesi, 833 çözüm testi ve üç Chromium senaryosu geçti. Önceki B4 çalışma ağacı değişiklikleri ile dört geliştirici ve inceleme raporu korundu.

## Kök neden ve değişen dosyalar

`JourneyAttempt` her hesap ve sıralı sefer çifti için ayrı kayıt kullanıyordu. Hesap değiştiğinde bileşen isteklerini durduruyor, diğer hesap kendi kaydını okuyordu. Açık çıkış ise yalnız yenileme token’ını depodan siliyordu. Kapanmış checkout sayfalarının kayıtları dahil eski niyetler ham tarayıcı deposunda kalıyordu.

| Bu teslimde değişen yol | Değişiklik |
|---|---|
| `src/BusTicket.Web/Auth/SessionManager.cs` | Açık çıkıştaki sahibi yakalıyor. Oturum değişikliğini bildirdikten sonra aynı sekmedeki yeni girişi bekleten kilit bırakılmadan temizliği çağırıyor. |
| `src/BusTicket.Web/Auth/SessionStorage.cs` | `ISessionStorage` ve `BrowserSessionStorage` üzerinden kullanıcı kimliğiyle temizleme çağrısı ekliyor. |
| `src/BusTicket.Web/wwwroot/js/session.js` | Anahtarların anlık listesinden yalnız `connection:<kullanıcı N>:<ilk N>:<ikinci N>` biçimine uyanları siliyor. Her sefer kimliği 32 küçük onaltılık karakter. |
| `src/BusTicket.Web/Pages/ConnectingCheckout.razor` | Etkin hesap ile sayfanın o rota ve oturum için oluşturduğu iptal belirtecini birlikte denetliyor. Harita yenilemesinden sonra eski hata iletisini engelliyor. |
| `src/BusTicket.Web/Purchase/ConnectingCheckout.cs` | Gecikmiş yanıtları işlerken, durum sorgusunda ve depoya her yazma veya silme öncesinde kapsamı doğruluyor. |
| `tests/BusTicket.Web.Tests/TestDoubles.cs` | Oturum deposuna temizleme çağrısını gözlemleme ve hata benzetimi desteği ekliyor. |
| `tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs` | Beş yeni vaka ile çıkış ve geç POST yanıtlarını sınar. Mevcut 401 testinde temizleme yapılmadığını ve anahtarın korunduğunu da denetler. |
| `tests/BusTicket.Web.Tests/b4-logout-browser.cjs` | Gerçek Blazor, tarayıcı deposu, API ve SQLite ile A/B/C regresyonlarını çalıştırır. |
| `docs/phases/connecting-trips-purchase/b4-remediation-02-developer.md` | Bu teslim ve bağımsız inceleme kanıtı. |

Temizlik yalnız `LogoutAsync` içindedir. Otomatik yenileme, reddedilen yenileme, gezinme ve bileşenin kaldırılması kaydı silmez. Mevcut `Changed`, abonelikten çıkma ve yinelenebilir `EndScope` davranışı korundu. Önceki kapsam iptal edilirse ya da sahibi değişirse geç gelen başarılı ve hatalı sonuçlar depo güncellemesine ulaşamaz. Kayıt değeri hâlâ yalnız idempotency anahtarı ve varsa işlem kimliğidir. JWT, ödeme token’ı ve yolcu bilgisi eklenmedi. Sunucu, sahiplik, ödeme, iptal ve iade kodu değişmedi.

## Tek geçişli Release doğrulaması

.NET SDK 10.0.405 ve Microsoft.Testing.Platform ile depo kökünde iki komut birer kez çalıştı.

| Komut | Çıkış | Sonuç |
|---|---:|---|
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | PASS · 0 uyarı, 0 hata · 11,40 sn |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | PASS · 833 başarılı, 0 başarısız, 0 atlandı · 38,738 sn |

Unit, Web ve Integration projeleri geçti. Yeni iki çıkış vakasında normal ve JS hatalı temizleme ile art arda iki çıkışta tek doğru logout POST’u denetlendi. Geç 200, 402 ve 409 POST yanıtları için üç vakada istek belirteci bilerek canlı bırakıldı. Eski hesap sonucu kabul etmedi ve yeni hesabın kaydı aynı kaldı. Mevcut sunucu token ailesi iptali testi de tam koşuya dahildi.

## Chromium kanıtı

Development HTTP profilleri, API 5080 ve Web 5090, Release `--no-build`, Node 24.21.0, playwright-core 1.64.1 ve Chromium 156.0.8078.4 kullanıldı. `ConnectionStrings__Default` ve `B4_DB` aynı geçici `demo.db` dosyasını gösterdi. Üç firma, 140 sefer, beş hesap ve üç rezervasyon yüklendi. Her senaryo ayrı tarayıcı bağlamında çalıştı. İki sunucu durduruldu.

İlk başlatmada Node geçici dizini `WINDOW~1`, SQLite yolunu `Windows11` ile gördü. Betik satır 13’te dizin kontrolünde çıkış 1 verdi. Chromium açılmadı, senaryo çalışmadı. Günlük `%TEMP%\busticket-b4r02-bc3716b3a7\browser.log` içinde saklandı. Yalnız süreç ortamında TMP ve TEMP aynı uzun yola ayarlandı. Kod değişmeden yeni izole dosyada `node tests/BusTicket.Web.Tests/b4-logout-browser.cjs` çıkış 0 verdi. A/B/C birer kez çalıştı. Günlük ve SQLite dosyası `%TEMP%\busticket-b4r02-bc3716b3a7-chromium\` altında. Üç senaryoda da sayfa hatası veya işlenmemiş yaşam döngüsü istisnası görülmedi.

### A · PASS · Aynı sekmede hesap değişimi

A’nın gerçek 201 satışı `01A26B2F-55DC-7D73-AD90-239EA016057C` için tek tahsilat oluşturdu. Aynı checkout’a dönüldüğünde yetkili GET’in gerçek 200 Confirmed gövdesi ve A’nın yolcu adı tarayıcıda doğrulandı. Yanıt `fetch` dönüşünde bekletildi. Çıkış iptal sinyalini tetikledi. B aynı belge ve sefer çiftinde boş ad ve sıfır seçimle başladı. B’nin bağımsız POST’u 202 ve `01A26B2F-617D-725C-B6DD-C6313288DE8F` üretti.

A’nın yanıtı serbest bırakıldı ve dönüşü gözlendi. B’nin yolcu adı, 15/16 koltukları, bekleyen işlem bağlantısı, kart seçimi, düğme durumları ve checkout metni aynı kaldı. A’nın adı ve onay metni görünmedi. B’nin yenileme satırı hâlâ etkin, A’nın kalıcı satışı hâlâ Confirmed idi.

Ham `Object.entries(sessionStorage)` karşılaştırmasında A’nın tek kaydı çıkışla `{}` oldu. Yanıtın bırakılmasından önce ve sonra yalnız B’nin aynı anahtar ve değer çifti vardı. İzlenen `setItem`, `removeItem` ve `clear` çağrısı sayısı salımdan sonra sıfırdı. İki hesabın farklı idempotency anahtarları POST başlıklarıyla, işlem kimlikleri SQLite ile karşılaştırıldı.

### B · PASS · Yenileme, süre dolumu ve aynı kullanıcıyla kurtarma

A’nın 202 Pending işlemi `01A26B2F-6CB0-7BEE-B170-60626AE777A9` sayfa yenilendiğinde refresh 200 ve yetkili GET 200 ile açıldı. İzole veride yalnız bu tarayıcının güncel `RefreshTokens.Id = 01A26B2F-7465-7558-96EA-BA9FA319AF2C` satırının `ExpiresAtUtc` değeri geçmişe alındı. Sonraki sayfa yüklemesinde gerçek refresh 401 döndü. Yerel yenileme token’ı silindi ve ham niyet değeri korundu. Aynı hesapla tekrar girişte aynı işlem kimliğine yetkili GET 200 geldi. İlk anahtar ve işlem kimliği değişmedi. Toplam satın alma POST’u 1, otomatik ek POST 0, çıkış POST’u 0, tahsilat 0.

### C · PASS · İki sefer çifti ve Biletlerim’den çıkış

İlk çiftte `01A26B2F-84FB-7462-8BFF-8E0EF4A9105B` Pending kaldı. İkinci çiftte sunucunun gerçek 201 yanıtı Playwright üzerinden tarayıcı sınırında kesildi. Aynı anahtarla GET `/by-key` 200 üzerinden `01A26B2F-8921-7FD5-AA7D-FAFBFB0C723F` bulundu. SQLite’ta tek 153.000 kuruşluk başarılı Charge vardı.

Biletlerim’de checkout DOM’dan kalkmışken ham depoda beş girdi vardı. Çıkışta A’nın iki geçerli çifti de silindi. B’ye ayrılmış kontrol kaydı, `unrelated` ve A önekiyle başlayan `preferences` girdisinin üçü de değerleriyle birlikte aynı kaldı. Temizleme tekrar çağrıldığında sonuç değişmedi. A yeniden giriş yaptığında Biletlerim iki işlem bağlantısını ve onaylı yolcu bilgisini gösterdi. İki sunucu durumu ve tek tahsilat korundu. Ham depoda yine yalnız üç kontrol kaydı vardı.

### Açık çıkışların sunucu kanıtı

Tarayıcıdaki yenileme token’ı ve logout gövdesindeki token SHA-256 ile eşleştirildi. Aynı özetle bulunan SQLite satırının A’ya ait olduğu ve `RevokedAtUtc` alanının başlangıçta NULL olduğu doğrulandı. İki çıkışta da yerel yenileme token’ı silindi.

| Senaryo | POST /api/auth/logout | RefreshTokens.Id | RevokedAtUtc (UTC) |
|---|---|---|---|
| A | 1 × 204 | `01A26B2F-5354-7ED8-A45C-031D1BD82110` | 2026-12-12 16:56:36.0670047 |
| C | 1 × 204 | `01A26B2F-8344-7D1E-BB8D-749EDAC54212` | 2026-12-12 16:56:48.7943847 |

## Regresyon sınırı ve bağımsız inceleme

B4-R01 için gerçek çıkış ve bileşen kaldırma, R02 için liste ve PNR istemci yolları, R03 için ayak bazlı seçim, R04 için bozuk yanıtlar ve aynı anahtarla kurtarma geçti. R05 kapsamında iki haritada Space ve Enter ile seçim çalıştı. Önceki PNR/PDF kesintileri, mobil düzen, yön tuşları ve tek harita ağ kesintisinin geniş Chromium turu bu odaklı koşuda tekrarlanmadı. [Önceki bağımsız inceleme](b4-remediation-01-reviewer.md) bu kontrollerin kapsamını kaydeder.

B4-R06 kapsamındaki istenen senaryolardan uygulanmayan yok. Tarayıcı sekme deposuna erişimi engellerse fiziksel silme garanti edilemez. Bu durumda uyarı kaydedilir ve sunucu iptali sürer. Temizlik çıkışın yapıldığı sekmeye aittir. B2-R03, B2-R04, B3-R01 ve B3-R02 ayrı kaldı. Bağımsız incelemede A/B/C için yeni geçici veride ham kayıtlar, gecikmiş yanıt ve doğru token satırı yeniden karşılaştırılabilir. Kabul kararı verilmedi. Commit, push, merge veya dağıtım yapılmadı.
