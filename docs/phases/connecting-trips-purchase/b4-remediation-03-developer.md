# B4 Remediation 03 · Geliştirici teslimi

12 Aralık 2026 · feat/connecting-trips-purchase · Bağımsız kabul bekliyor. Chromium doğrulaması eksik.

## Değişiklikler

- src/BusTicket.Web/Auth/SessionManager.cs — R06. Silme hatası daha önce yerel oturum değişikliğini ve sunucu çağrısını kesiyordu. Artık oturum, yenileme belirteci ve giriş nesli birlikte yayımlanıyor. Web Locks altında okunan değer oturumdakiyle aynıysa siliniyor. Farklı bir sekmenin yazdığı değer korunuyor. Silme ve niyet temizliği ayrı JSException ve iptal uyarıları veriyor. Yerel oturum kapanıyor, checkout kapsamı sonlanıyor ve yalnız ilgili sahibin kayıtları temizlenmeye çalışılıyor. Kilit bırakıldıktan sonra oturumun kendi belirteciyle tek iptal isteği gönderiliyor. HTTP, API veya iptal hatası uyarı olarak kaydediliyor.
- Aynı dosya — R08. Önceden sahip kilitten önce, belirteç sonra seçiliyordu. Şimdi giriş nesli kilit alındığında yeniden denetleniyor. Yeni giriş kazandıysa eski çıkış etkisiz kalıyor. Bu durumda A adına iptal ve temizlik yapılmıyor, A ailesi ve niyetleri kalabilir. Çıkış kazandıysa B yazmadan önce A temizleniyor. Aynı hesabın normal yenilemesi nesli koruyor ve son belirteç kullanılıyor.
- src/BusTicket.Web/Layout/MainLayout.razor — R07. Koşulsuz ana sayfa yönlendirmesi yerine çıkışı başlatan giriş nesli hâlâ geçerliyse ve oturum kapalıysa yönlendirme yapılıyor.
- tests/BusTicket.Web.Tests/TestDoubles.cs ve SessionManagerTests.cs — Yazımı TaskCompletionSource ile durduran iki kilit sırası, temizlik sahibi, API belirteci, B oturumu ve sekmeler arası farklı belirteç kontrolü.
- tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs — Normal, tek tek ve birlikte iki silme hatasında tekrarlanan çıkış, kalan belirteç, tek doğru POST ve temizlik sahibi.
- tests/BusTicket.Web.Tests/b4-logout-browser.cjs — D, E ve F hata enjeksiyonları ve çıkış yönlendirme kontrolü. Önceki incelemenin geçici supplement.cjs senaryolarından uyarlandı. İki beklentide kodlama hatası kaldı.

SessionStorage, session.js, checkout kapsamı ve ödeme sahiplik kontrolleri değişmedi. Sunucu ve mali işlemler değişmedi.

## Tek geçişli doğrulama

| Komut | Çıkış | Sonuç |
| --- | --- | --- |
| dotnet build BusTicket.slnx -c Release -v:q | 0 | 0 uyarı, 0 hata |
| dotnet test --solution BusTicket.slnx -c Release --no-build | 0 | 838 toplam, 838 geçti, 0 başarısız, 0 atlandı. Unit, Web, Integration. Uyarı veya hata bildirilmedi. |
| node tests/BusTicket.Web.Tests/b4-logout-browser.cjs | 1 | 1 geçti, 5 başarısız, 0 atlandı |

Tam koşu kontrollü iki yarış sırasını, eski A ödeme yanıtlarını, sunucuya ulaşılamayan çıkışı ve aynı kullanıcı kurtarmasını içeriyor. R08 kilit sırası servis düzeyinde sınandı.

## Chromium ve SQLite

Chromium 156.0.8078.4, playwright-core 1.64.1, Development 5080/5090. İzole dosya ve günlükler %LOCALAPPDATA%\Temp\busticket-b4r03-932e altında supplement.db, supplement.log, build.log ve test.log. Sunucular durduruldu. Altı senaryoda da kaydedilen sayfa ve Blazor hatası sıfır.

- B PASS. Yenileme 200, durum GET 200, süresi dolan satırla 401 ve yeniden girişle aynı anahtar ve işlem için GET 200. Tek satın alma POST’u, sıfır tahsilat.
- A, C, D, F FAIL. Sırasıyla 162, 293, 333, 421 üzerinden ortak satır 83’te 20000 ms locator.waitFor zaman aşımı. Betiği yazarken Giriş yap metnindeki ş karakteri U+FFFD olmuş. Her birinde tek çıkış POST’u, doğru belirteç özeti, 204 ve / rotası görüldü. A’da eski GET sonrası yalıtım, C’de çoklu temizliğin sonucu, D’de niyet silme hatası sonrası kalan kayıt, F’de yalnız yerel belirteç silme hatası sonrası kalan belirteç ve boş niyet deposu ile uyarılar sonuna kadar doğrulanamadı.
- E FAIL. Gerçek 204 tutuldu. A iptal edildi ve deposu boşaldı. B kendi işlemini açtı. Gerçek metin “Ekin Yeni İşlem · Kadın · 1. ayak koltuk 17 · 2. ayak koltuk 19” iken düzenli ifadede İş yerine iki U+FFFD vardı. AssertionError yanıtı kontrollü salmadan önce oluştu. Sonraki rota, yolcu, koltuk ve anahtar karşılaştırması çalışmadı.

SQLite son okumasında senaryo sırasına göre RefreshTokens satırları aşağıda. A/C/D/F için betiğin son satır kimliği karşılaştırması zaman aşımı nedeniyle çalışmadı.

| Senaryo | Id | RevokedAtUtc |
| --- | --- | --- |
| A | 01A26B77-7363-72F0-AB79-B58B5525D989 | 18:15:22.6726314 |
| C | 01A26B77-EA47-79C2-8BF9-0600D831477A | 18:15:53.7357358 |
| D | 01A26B78-4A82-75D0-A2D7-2ED08C0ECC22 | 18:16:17.0107201 |
| E ilk hesap | 01A26B78-A551-7ED6-BB32-7DA6C9172F80 | 18:16:40.204849 |
| E ikinci hesap | 01A26B78-AD98-7AAD-8618-F29FB61C5245 | NULL |
| F | 01A26B78-B7F5-7369-8607-9B473607AEF4 | 18:16:45.0280039 |

## Kalan risk ve bağımsız inceleme

Tarayıcı silmeyi engellerse ham veri kalabilir. Sunucu iptali de başarısız olursa aile etkin kalabilir. İki bozuk test metni uygulama hatasını kanıtlamıyor. Tek geçiş talimatı nedeniyle başarısız betik değiştirilmedi ve yeniden koşulmadı. Sonraki görevde iki beklenti UTF-8 olarak düzeltilip yeni izole veride eksik Chromium kontrolleri tamamlanmalı. Önceki raporlar korundu. Kabul, commit, push, merge, dağıtım veya otomatik rol devri yapılmadı.
