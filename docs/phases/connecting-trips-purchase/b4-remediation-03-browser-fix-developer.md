# B4 Remediation 03 · Chromium betiği düzeltmesi

12 Aralık 2026 · `feat/connecting-trips-purchase` · Bağımsız inceleme bekliyor

## Kapsam ve UTF-8

Yalnız [tarayıcı betiği](../../../tests/BusTicket.Web.Tests/b4-logout-browser.cjs) değişti ve bu rapor eklendi. Üretim kodu ile önceki raporların başlangıç ve bitiş SHA-256 değerleri eşleşti. Mevcut çalışma ağacı korundu.

- Eski 83. satırdaki FE ve 378. satırdaki DD FE baytlarını Node UTF-8 okumasında üç U+FFFD olarak çözüyordu. A/C/D/F için görünür `.appbar-action` koşulu korundu. Bağlantı rolü ve tam erişilebilir ad `Giri\u015F yap` ile eşleştirildi.
- E için düzenli ifadede `Ekin Yeni \u0130\u015Flem` kullanıldı. 17 ve 19 koltuk koşulları dahil tüm mevcut doğrulamalar ve güvenlik kontrolleri korundu.
- Betik, veritabanını açmadan ve Chromium’u başlatmadan kendi UTF-8 metninde `\uFFFD` arıyor. Katı UTF-8 çözümleme ve `node --check` geçti. Geçici kopyaya gerçek U+FFFD eklenince ön kontrol çıkış 1 verdi.

## Tek geçişli sonuçlar

| Komut | Çıkış | Sonuç |
|---|---:|---|
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | PASS · 0 uyarı, 0 hata · 2,94 sn |
| `node tests/BusTicket.Web.Tests/b4-logout-browser.cjs` | 0 | PASS · 6 geçti, 0 başarısız, 0 atlandı |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | PASS · Unit, Web, Integration · 838 geçti, 0 başarısız, 0 atlandı · 37,033 sn |

Yeni Development SQLite dosyası ve günlükler `%LOCALAPPDATA%\Temp\busticket-b4r03-fix-9c71` altında (demo.db, browser.log, build.log, test.log). API 5080 ve Web 5090 HTTP profilleri Release --no-build ile çalıştı ve durduruldu. TMP ve TEMP uzun yola, izole API giriş sınırı 40’a ayarlandı. Chromium 156.0.8078.4 ve playwright-core 1.64.1 kullanıldı. Her senaryo ayrı bağlamda çalıştı. Sayfa ve Blazor hata listeleri boştu.

| Senaryo | Sonuç | HTTP ve gözlem |
|---|---|---|
| A | PASS | Satın alma 201 ve 202, tek logout 204. A’nın yetkili GET 200 yanıtı bırakıldığında B’nin 15/16 seçimi ve ekranı aynı kaldı. Depoda 0 değişiklik. |
| B | PASS | Tek satın alma POST 202. Refresh 200 ve GET 200 ardından süre dolumuyla refresh 401. Aynı kullanıcı tekrar giriş yapınca GET 200 ile aynı anahtar ve işlem kurtarıldı. Çıkış ve tahsilat yok. |
| C | PASS | İki satın alma POST’u. Kesilen 201 sonrası aynı anahtarla GET 200 ve tek 153.000 kuruş tahsilat. Tek logout 204 ile iki niyet silindi, üç kontrol kaydı tekrar temizlikte de korundu. |
| D | PASS | Satın alma 202. Niyet silme bir kez hata verdi, JSException uyarısı ve kalan kayıt doğrulandı. Tek logout 204 ile SQLite satırı iptal edildi. |
| E | PASS | İki login 200, iki satın alma 202. A’nın tek logout 204 yanıtı B’nin girişinden ve işleminden sonra teslim edildi. |
| F | PASS | Login 200, satın alma 202, tek logout 204. Yerel yenileme belirteci silinemedi, niyet temizlendi ve sunucu iptali tamamlandı. |

## E ve F kanıtı

Her iki senaryoda tarayıcıdaki belirtecin SHA-256 özeti, POST /api/auth/logout gövdesindeki belirteç özeti ve SQLite RefreshTokens.TokenHash eşleşti. Çıkış öncesi A satırları etkin ve RevokedAtUtc NULL idi. Koşu sonunda satırlar salt okunur sorguyla tekrar kontrol edildi.

| Hesap | RefreshTokens.Id | RevokedAtUtc (UTC) |
|---|---|---|
| E · A | `01A26B7E-ACC5-7854-BF03-7E31F3448489` | 2026-12-12 18:23:15.3783881 |
| E · B | `01A26B7E-B52F-7835-A925-9E00DE7C8454` | NULL |
| F · A | `01A26B7E-C1C5-70CA-8D5A-2385D182AB1B` | 2026-12-12 18:23:20.7416282 |

E’de route.fetch ile alınan gerçek 204 bekletildi. A’nın yerel belirteci ve niyeti temizlendi. B aynı belgede giriş yapıp kendi işlemini açınca unholdLogout çağrıldı ve route.fulfill özgün yanıtı teslim etti. Tarayıcı 204’ü aldıktan, ağ sakinleştikten ve iki animasyon karesinden sonra adres `http://localhost:5090/aktarmali-satin-al/01a26b7e-46f2-785b-be48-88c5d127515f/01a26b7e-46f3-76c8-b294-0b001d36ad9a` olarak kaldı. B’nin belirteç özeti, hesap sahipliği, ham niyeti ve Ekin Yeni İşlem 17/19 özeti korundu. İki satın alma da Pending kaldı.

F’de yalnız localStorage üzerindeki busticket.refreshToken silme çağrısı SecurityError verdi. JSException uyarısı görüldü. Yerel belirtecin özeti aynı kaldı. İptal edilen satırın kimliği çıkış öncesiyle aynıydı ve sahibi A idi (`01A26B7E-4BEA-75E1-8E1E-03564B336185`). Ana sayfada Giriş yap bağlantısı göründü, sessionStorage boşaldı. `01A26B7E-C387-7FE5-ACF1-D2905A209E4B` Pending kaldı, tahsilat yoktu.

## Kalan sınırlar ve bağımsız inceleme

İstenen altı senaryoda eksik kontrol veya uygulama kusuru gözlenmedi. Tarayıcı silmeyi engellediğinde D’de niyet, F’de iptal edilmiş belirteç fiziksel olarak kalıyor. R08 kilit sıralaması çözüm testleri kapsamında, ayrı bir Chromium senaryosu yok. Bağımsız Reviewer yeni izole veride özellikle E’nin teslim sonrası rotasını ve F’nin belirteç ile satır eşleşmesini yeniden doğrulayabilir. Kabul kararı verilmedi.
