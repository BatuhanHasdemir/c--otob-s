# BusTicket B4 Remediation 02 bağımsız yeniden incelemesi

12 Aralık 2026 · `feat/connecting-trips-purchase` · **B4-R06 OPEN**

Normal açık çıkış, birden çok sefer çiftinden temizleme, gecikmiş yanıt yalıtımı ve süre dolumu sonrası kurtarma bağımsız Chromium doğrulamasından geçti. Satın alma kaydı silinirken oluşan JavaScript hatasında sunucu çıkışı da geçti. Yenileme token’ı tarayıcıdan silinirken oluşan JavaScript hatasında çıkış POST’u gönderilmedi, SQLite oturumu etkin kaldı ve erişilebilir sekme deposundaki satın alma kaydı korunmaya devam etti. İstenen çıkış hata yolu karşılanmadığı için B4 ve Stage B kullanıcı kabulüne hazır değil.

## Git tabanı ve incelenen değişiklikler

HEAD, upstream ve B4 commit tabanı `31fbef9d73adfec48bbeee50e9a5e66a9667d338`. Dal farkı `0/0`, staging alanı boştu. Stage B ortak tabanı `ec3dfbeea60bbf0832def0c3ace58c5b14c7e119`. Uygulanabilir `AGENTS.md` bulunmadı. Remediation 02 ayrı bir commit olarak bulunmadığından HEAD üzerindeki izlenen farkları, izlenmeyen uygulama ve test dosyalarını ve önceki incelemenin blob kayıtlarını inceledim. Aşağıdaki tablo teslimin sekiz uygulama ve test dosyasını tam Git blob kimliğiyle kaydeder. Daha önce incelenen diğer on uygulama ve test dosyasının mevcut blob önekleri önceki incelemeyle eşleşti. [Plan](plan.md) · [İlk B4 incelemesi](b4-reviewer.md) · [Remediation 01 incelemesi](b4-remediation-01-reviewer.md) · [Remediation 02 teslimi](b4-remediation-02-developer.md)

| Dosya | Çalışma ağacı | Git blob |
|---|---|---|
| `src/BusTicket.Web/Auth/SessionManager.cs` | Değişmiş | `6f99cd17a97be068de08b464da58ea85e049e513` |
| `src/BusTicket.Web/Auth/SessionStorage.cs` | Değişmiş | `e7625e94747f4046353b0cdbe93a6193c9f122d3` |
| `src/BusTicket.Web/wwwroot/js/session.js` | Değişmiş | `b7f7d0f867f52c5027e2a572faef03c81bacb60d` |
| `src/BusTicket.Web/Pages/ConnectingCheckout.razor` | İzlenmiyor | `05e34e5e17cd263dbbe24cff3f9120f8f5b4279e` |
| `src/BusTicket.Web/Purchase/ConnectingCheckout.cs` | İzlenmiyor | `d57d87a8b6e26f19527883a8366db7b14c7bc2f6` |
| `tests/BusTicket.Web.Tests/TestDoubles.cs` | Değişmiş | `17d6100b36c8d8246f32e1d7e6c67ee7a2944be9` |
| `tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs` | İzlenmiyor | `08eae4ef5a068d0a79c205f2d8603c9b72468c7d` |
| `tests/BusTicket.Web.Tests/b4-logout-browser.cjs` | İzlenmiyor | `b59bf82b70e32fc1e97ede9786507f4efee56e9b` |

## Bağımsız testler ve ortam

Plan §6’daki zorunlu G kapısı .NET SDK 10.0.405 ve Microsoft.Testing.Platform ile bir kez çalıştırıldı. Chromium 156.0.8078.4, Node 24.21.0 ve Playwright Core 1.64.1 kullanıldı. İki tarayıcı koşusu için ayrı, yeni SQLite dosyaları kullanıldı. Her dosyada 3 firma, 140 sefer, 5 demo hesap ve 3 rezervasyon oluşturuldu. Her senaryo kendi tarayıcı bağlamında, hesap değişimi aynı sekme ve belge içinde yürütüldü.

| Komut | Çıkış | Bağımsız sonuç |
|---|---:|---|
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | 0 uyarı, 0 hata |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | 833 başarılı, 0 başarısız, 0 atlanan |
| `dotnet test --test-modules BusTicket.Web.Tests.dll --root-directory tests/BusTicket.Web.Tests/bin/Release/net10.0 -- --filter-class '*ConnectingCheckoutTests'` | 0 | 29 başarılı, 0 başarısız, 0 atlanan |
| `dotnet test --test-modules BusTicket.Web.Tests.dll --root-directory tests/BusTicket.Web.Tests/bin/Release/net10.0 -- --filter-class '*SessionManagerTests'` | 0 | 12 başarılı, 0 başarısız, 0 atlanan |
| `git diff --check HEAD` | 0 | Boşluk hatası yok. Git LF → CRLF uyarısı verdi. |
| `node tests/BusTicket.Web.Tests/b4-logout-browser.cjs` | 0 | Depodaki betik olduğu gibi çalıştı. A, B, C geçti. |
| `node "$reviewDir/supplement.cjs"` | 0 | Yeni SQLite verisinde A, B, C ve D geçti. E’de depo yalıtımı geçti, yönlendirme bulgusu görüldü. F beklenen hata davranışını yeniden üretti ve çıkış kriteri başarısız oldu. |
| `dotnet run --project "$reviewDir/gate-probe/GateProbe.csproj" -c Release` | 0 | Derlenmiş gerçek `SessionManager` üzerinde sahte API ve kontrollü depo ile G koşusundaki sahip ve token uyuşmazlığı yeniden üretildi. |

Geçici çalışma dizini `%LOCALAPPDATA%\Temp\busticket-b4r02-independent-3a3c8c56fdb5`. Buradaki `browser.log` ve `chromium.db` özgün koşuya, `supplement.log` ve `supplement.db` ek koşuya ait. Ek betik tam ham depo karşılaştırması, URL ve istek sayımı, biçim denetimleri ve depo hata denemelerini ekledi. Ek koşuda daha çok giriş denemesi için yalnız izole API sürecinde `RateLimiting__Auth__PermitLimit=40` kullanıldı. API ve Web kendi proje dizinlerinde `dotnet run --launch-profile http -c Release --no-build` ile sırasıyla 5080 ve 5090’da çalıştı. İlk doğrudan DLL başlatma denemesinde Web açılmadı. Proje profilleriyle iki koşu da tamamlandı. İnceleme için açılan süreçler durduruldu ve dinleyiciler kapandı. Depodaki tek yazım bu rapordur.

Geliştiricinin Windows yol hatası bağımsız olarak tekrarlandı. Varsayılan ortamda aynı betik satır 13’te çıkış 1 verdi ve Chromium açılmadı. `realpathSync` geçici kökü `WINDOW~1`, veritabanını `Windows11` ile döndürdü ve `path.relative` sonucu `..\` ile başladı. Yalnız inceleme sürecinde TMP ve TEMP aynı uzun yola ayarlandığında göreli yol denetimi ve değişmemiş betik geçti. Hata betiğin başlatma denetiminde oluştu. [Dizin kontrolü](../../../tests/BusTicket.Web.Tests/b4-logout-browser.cjs#L11)

## A · Aynı sekmede hesap değişimi ve gecikmiş yanıt

**PASS.** A’nın gerçek 201 satın alması SQLite’ta `Confirmed` ve tek tahsilat üretti. Checkout’a dönünce A’nın Bearer kimliğiyle gelen ve A’nın yolcu adını içeren gerçek `200 Confirmed` GET yanıtı tarayıcıdaki `fetch` dönüşünde tutuldu. Açık çıkıştan sonra A’nın kaydı yoktu. B aynı sekmede ve aynı sefer çiftinde boş yolcu alanı ve sıfır seçimle başladı. B’nin ayrı POST’u 202 döndü.

A’nın bekletilen yanıtı bırakıldı ve `fetch` devamı, çıkıştan kalan etkin iptal sinyaliyle gözlendi. Sonrasında ham depo ve checkout DOM’u yeniden okundu. B’nin yolcu adı, 15/16 seçimleri, bekleyen işlem bağlantısı, kart ve düğme durumları aynı kaldı. A’nın yolcu bilgisi ve satış onayı görünmedi. Bırakmadan sonra 0 depo mutasyonu, 0 ek satın alma isteği veya durum sorgusu ve 0 işlenmemiş hata kaydedildi. Toplam 2 satın alma POST’u hesap başına birer taneydi. A ve B için tahsilat sayıları sırasıyla 1 ve 0, B’nin yenileme satırı etkindi. [İstek ve depo korumaları](../../../src/BusTicket.Web/Purchase/ConnectingCheckout.cs#L164) · [Bileşen kapsamı](../../../src/BusTicket.Web/Pages/ConnectingCheckout.razor#L209)

Ek koşunun ham `Object.fromEntries(Object.entries(sessionStorage))` karşılaştırması aşağıdadır. Değerler izole demo verisinindir.

| An | Tam anahtar | Ham değer |
|---|---|---|
| A çıkış öncesi | `connection:01a26b36aac875818c427e5f8fc6ee36:01a26b36a5c276489631c05a678ef7b2:01a26b36a5c37df09101d26d75c4312c` | `2d7d8e15b316443d9627ed18dddc7d2b\|01a26b36bee870b88e2aa7649d39bdd2` |
| A çıkış sonrası | `{}` | |
| B girişi ve ödeme sonrası, A yanıtı bırakılmadan önce | `connection:01a26b36a97a7f0fa2d739a5d7598689:01a26b36a5c276489631c05a678ef7b2:01a26b36a5c37df09101d26d75c4312c` | `2cd5ada11ee64062804e84b100e7a5e2\|01a26b36ca7c72e08e73507128a8dbaa` |
| A yanıtı bırakıldıktan sonra | Önceki satırdaki tek anahtar | `2cd5ada11ee64062804e84b100e7a5e2\|01a26b36ca7c72e08e73507128a8dbaa` |

## B · Otomatik süre dolumu ve aynı kullanıcıyla kurtarma

**PASS.** Gerçek POST 202 ile oluşan `01A26B36-D54D-7A01-82CE-B30EEBD8AC6A` işlemi ilk sayfa yenilemesinde refresh 200 ve yetkili GET 200 ile geri açıldı. Yalnız o tarayıcının güncel `01A26B36-DCF5-7137-9821-B22F4D94E010` yenileme satırının SQLite `ExpiresAtUtc` alanı geçmişe alındı. Sonraki yenileme gerçek 401 döndürdü ve uygulama giriş formuna döndü. Aynı kullanıcı yeniden giriş yapınca Bearer kimliğiyle aynı satın alma kimliğine GET 200 geldi ve durum `Pending` kaldı.

401 öncesi, 401 sonrası ve yeniden girişle GET sonrası ham depo eşitti. Tek kayıt `connection:01a26b36aac875818c427e5f8fc6ee36:01a26b36a5c2794f83afd9195b3be0b5:01a26b36a5c374c5806af1f39a79cc53`, değeri `3e600181d3c643ada23d28f2cae58deb|01a26b36d54d7a0182ceb30eebd8ac6a` idi. Toplam satın alma POST’u 1, çıkış POST’u 0, tahsilat 0. Otomatik kayıp yolu yerel yenileme token’ını sildi ve satın alma kaydını korudu. [Otomatik yenileme yolu](../../../src/BusTicket.Web/Auth/SessionManager.cs#L204)

## C · İki sefer çifti, sayfadan ayrılma ve ödeme kurtarması

**PASS.** A, iki farklı sıralı sefer çiftinde iki gerçek satın alma oluşturdu. İlk çift `Pending` kaldı. İkinci çiftin gerçek 201 cevabı tarayıcı sınırında kesildi. Tarayıcı aynı idempotency anahtarıyla `GET /by-key` 200 üzerinden `Confirmed` satırı buldu. İki çift için toplam POST sayısı 2 ve SQLite’ta tek başarılı tahsilat 153.000 kuruştu.

Checkout DOM’dan kaldırıldıktan sonra Biletlerim üzerinden çıkıldı. Ek koşuda 12 ham kayıttan yalnız A’nın iki geçerli kaydı silindi. Aşağıdaki iki anahtarın değerleri çıkış öncesi görüldü, çıkış sonrası ve tekrar temizleme sonrası anahtarlar yoktu.

| Silinen anahtar | Çıkış öncesi ham değer |
|---|---|
| `connection:01a26b36aac875818c427e5f8fc6ee36:01a26b36a5c27522a96537314efc7766:01a26b36a5c378838435f95f7ecbd648` | `99ed449e0acd42348ee756c29320497a\|01a26b36edb77ba78e587a6c988e5933` |
| `connection:01a26b36aac875818c427e5f8fc6ee36:01a26b36a5c272689a4ddc1a927d93ba:01a26b36a5c3776db29a63bb35f5b229` | `c6b01da2d3804e8fb65e5d72e2cc652b\|01a26b36f1ee7f9f9525743134f348c2` |

Kalan 10 anahtar ve değer tam eşitlik denetiminden geçti. B’nin geçerli kaydı, ilgisiz kayıt, A’nın `preferences` kaydı ve yedi olumsuz biçim örneği korundu. Örnekler fazladan alan, son satır sonu, eksik veya onaltılık olmayan sefer kimliği, büyük harf ve A’ya çok benzeyen iki hesap kimliğini kapsadı. Kod kullanıcı adı yerine sonu iki noktayla sınırlanmış GUID önekini ve iki küçük harfli 32 haneli sefer kimliğini eşleştiriyor. Tekrar çağrı depo görüntüsünü değiştirmedi.

A yeniden giriş yaptığında Biletlerim her iki işlem bağlantısını ve onaylı yolcu bilgisini gösterdi. SQLite’ta ilk işlem `Pending`, ikinci işlem `Confirmed` kaldı ve 153.000 kuruşluk tahsilat değişmedi. Sayfa hatası veya kapatılmış bileşene erişim görülmedi. [Temizleme işlevi](../../../src/BusTicket.Web/wwwroot/js/session.js#L21)

## Açık çıkış ve SQLite

Aşağıdaki ek koşularda çıkış öncesi yerel token’ın SHA-256 özeti, gönderilen token’ın özeti ve `RefreshTokens.TokenHash` eşleşti. Satırın A’ya ait olduğu ve başlangıçta `RevokedAtUtc = NULL` olduğu doğrulandı. Her satırda tek POST 204 döndü ve yerel token silindi. Özgün betiğin A ve C koşularında da aynı denetimler geçti.

| Senaryo | POST / HTTP | `RefreshTokens.Id` | `RevokedAtUtc` (UTC) |
|---|---|---|---|
| A · Hesap değişimi | 1 / 204 | `01A26B36-BC70-7009-8617-E7F590BD7E80` | `2026-12-12 17:04:41.6775396` |
| C · Biletlerim’den çıkış | 1 / 204 | `01A26B36-EC02-7ACB-949B-674E80148BCA` | `2026-12-12 17:04:54.4241824` |
| D · Sekme deposu silme hatası | 1 / 204 | `01A26B37-013A-7364-AFF4-3622AF47B2EA` | `2026-12-12 17:04:58.392141` |

## Hata yolları ve bulgular

**D · PASS · Satın alma kaydı silme hatası.** Chromium’da yalnız geçerli satın alma anahtarının `sessionStorage` silme işlemi hata verdi. Uygulama konsola `Could not clear connecting attempts (JSException).` uyarısını yazdı. Tek 204 ile doğru satır iptal edildi. Ham kayıt yerinde kaldı ve uygulama bu kayıt için bir temizlik başarısı bildirmedi. Bu durumda aynı sekmedeki ham değer idempotency anahtarı ve satın alma kimliğini içerir. Yetkili API ve satın almanın sunucu durumu ayrı kalır. Bu sınır geliştirici tesliminde doğru belgelenmiş. Örnek yalnız bir kayıtla çalıştırıldı. Döngünün ortasında hata oluşursa daha önce silinenler silinmiş kalır ve sonraki anahtarlar o çağrıda denenmez. [Hata yakalama](../../../src/BusTicket.Web/Auth/SessionManager.cs#L104) · [Döngü](../../../src/BusTicket.Web/wwwroot/js/session.js#L22)

### B4-R06 · P2 · OPEN · Yenileme token’ı tarayıcıdan silinemediğinde çıkış kesiliyor

**Beklenen.** Okunabilen yenileme token’ı için yerel depo silme hatası sunucu iptalini atlamamalı. Erişilebilir sekme deposunda A’nın niyet temizliği de denenmeli.

**Gözlenen ve kanıt.** F koşusunda gerçek tarayıcıda token okunabiliyordu ve yalnız yenileme token’ının yerel silme adımına kontrollü JavaScript hatası verildi. Blazor işlenmemiş hata kaydetti. Çıkış POST’u **0**, SQLite satırı `01A26B37-2494-7D4B-9AB3-1AC33CB3F1F5` için `RevokedAtUtc` **NULL** kaldı. Yerel token ve sekme kaydı korundu. Ham değer `dd7b88f706e44674bf9cd1fa5fcab762|01a26b372657768581675770551f3f9c` idi. `RunExclusiveAsync` silme hatasını yeniden fırlattığından yöntem `SetCurrent(null)`, yeni sekme temizliği ve API çağrısından önce kesiliyor. Yenileme token’ını silme sırası HEAD’de de vardı. Yeni hata yakalama yalnız daha sonraki sekme temizliğini kapsıyor. [Çıkış sırası](../../../src/BusTicket.Web/Auth/SessionManager.cs#L87) · [Interop hatasının iletilmesi](../../../src/BusTicket.Web/Auth/SessionStorage.cs#L37)

**Etki ve hedefli tekrar.** Bu hata koşulunda kullanıcı çıkış eylemine rağmen etkin bir yenileme oturumu ve ham satın alma kaydı bırakıyor. Erişilebilir token ile sunucu iptalini yerel silme başarısından bağımsız doğrulayın. F’yi tekrarlayıp tek 204, doğru SQLite iptali, oturum değişikliği, sekme temizleme girişimi ve hatanın uygun biçimde bildirilmesini denetleyin. Ardından D’yi ve normal A/C akışlarını tekrar çalıştırın.

### B4-R08 · P2 · Bekleyen çıkış temizlik sahibini girişten önce, token’ı girişten sonra seçebiliyor

**Beklenen ve gözlenen.** Tek çıkışta sekme temizliğinin sahibi ile API’ye gönderilen yenileme token’ı aynı oturuma ait olmalı. `LogoutAsync` sahibi `_gate` öncesinde, yenileme token’ını `_gate` içinde okuyor. Ek G koşusunda derlenmiş `SessionManager` ve kontrollü depo kullanıldı. B’nin `LoginAsync` çağrısı kilidi alıp token yazımında beklerken etkin oturum A idi. Bu sırada A’nın çıkışı başlatıldı. B’nin yazımı serbest bırakılınca temizlik A için çağrıldı ve tek sahte API çıkışına B’nin token’ı gönderildi. A’nın token’ı gönderilmedi. Kanıt `gate-probe.log` içinde. Bu sıralama servis seviyesinde doğrulandı. Normal tarayıcı arayüzünde bu kilit sıralamasının oluşması veya yanlış SQLite ailesinin iptali ayrıca gözlenmedi. [Giriş ve çıkış sırası](../../../src/BusTicket.Web/Auth/SessionManager.cs#L67)

**Etki ve hedefli tekrar.** Aynı sıralama oluşursa yeni oturumun yenileme ailesi iptal edilebilir ve çıkış yapılan hesabın ailesi açık kalabilir. Aynı kontrollü sıralamayı tekrarlayıp çıkış kimliği, temizlik sahibi ve API token’ı arasındaki eşleşmeyi doğrulayın. Ardından aynı sekmedeki A/B Chromium senaryosunda iki SQLite ailesini karşılaştırın.

### B4-R07 · P3 · Gecikmiş çıkış yanıtı sonraki hesabın checkout sayfasından çıkarıyor

**Beklenen ve gözlenen.** A’nın çıkışı tamamlanırken aynı sekmede B giriş yaptıysa B’nin o sırada açtığı sayfa korunmalı. E koşusunda A’nın gerçek çıkış 204’ü tarayıcıya teslim edilmeden tutuldu. A’nın doğru SQLite satırı iptal edilmiş ve A’nın sekme kaydı silinmişti. B aynı sekmede giriş yaptı ve kendi bekleyen işlemini oluşturdu. Eski 204 teslim edilince B’nin token’ı ve ham satın alma kaydı korundu, ancak eski çıkış eyleminin yönlendirmesi B’yi checkout’tan `/` adresine taşıdı. A ve B’nin sunucu işlemleri `Pending` kaldı. Bu yönlendirme HEAD’deki değişmemiş `MainLayout` davranışından geliyor. [Çıkış sonrası yönlendirme](../../../src/BusTicket.Web/Layout/MainLayout.razor#L183)

**Etki ve hedefli tekrar.** Geç dönen çıkış, yeni hesabın görünümünü kesebilir. Testte yeni hesabın kalıcı verisi ve oturumu korundu. A’nın çıkış 204’ü beklerken B’nin girişini ve checkout’a ilerlemesini tekrarlayın. Yanıt tesliminden sonra B’nin rotasını, oturumunu ve ham niyetini birlikte denetleyin.

## Regresyon kapsamı ve kabul

B4-R01’in önceki bileşen yaşam döngüsü kusuru A ve C’de yeniden görülmedi. Yakalanmış dinleyici ve tekrar çıkış testleri geçti. Geç 200, 402 ve 409 ödeme yanıtı testleri etkin istek belirteciyle hesap değişiminden sonra eski kapsamın depoya yazamadığını veya depodan silemediğini doğruladı. Checkout, durum sorgusu ve yazma anında rota belirteciyle etkin hesabı birlikte denetliyor. A ve E’de yeni hesabın kaydı silinmedi, C’de kayıp cevap kurtarması tek anahtar ve tek tahsilatla tamamlandı. [Odaklı Web testleri](../../../tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs#L215)

B4-R02 için Biletlerim’in sahipli işlem bağlantıları Chromium’da ve doğrudan liste, PNR, PDF istekleri Web testinde doğrulandı. B4-R03 için ayak bazlı seçim ve harita modeli, B4-R04 için karma veya bozuk ödeme hatası ve aynı anahtarlı durum sorgusu testleri geçti. B4-R05 için iki haritada Space ve Enter gerçek Chromium’da çalıştı. Önceden kapatılan PNR/PDF kesintileri, tek harita ağ kesintisi, mobil düzen, yön tuşları ve doğrudan satışın geniş tarayıcı turu önceki bağımsız inceleme kanıtıyla değerlendirildi. B1–B3 yetkilendirme, finans ve ödeme testleri 833 testlik koşuya dahil edildi. Daha önceki B2-R03, B2-R04, B3-R01 ve B3-R02 ayrı takipte. [Önceki bağımsız regresyon sonuçları](b4-remediation-01-reviewer.md)

**B4-R06 OPEN.** Normal açık çıkış düzeltmesi doğrulandı. JavaScript kaynaklı yerel silme hatasında sunucu iptalinin sürmesi kriteri F’de, eşzamanlı girişte temizliğin doğru oturumla eşleşmesi ise G’de başarısız oldu. B4 ve Stage B kullanıcı kabulüne hazır değil.

CHANGES REQUIRED — NOT READY
