# BusTicket B4 Remediation 04 — Geliştirici teslimi

13 Aralık 2026 · feat/connecting-trips-purchase · Bağımsız inceleme bekliyor

## B4-R08 kök neden ve değişiklikler

Önceki çıkış yalnız nesli saklıyor, kilit alındığında B giriş yapmışsa A'nın temizliğini ve sunucu iptalini birlikte atlıyordu.

- `src/BusTicket.Web/Auth/SessionManager.cs` artık geri yüklemeden sonra, SemaphoreSlim beklemeden önce yayımlanmış SessionState üzerinden kullanıcıyı, nesli ve belirteci birlikte alıyor. Nesil başına LogoutStarted bayrağı yalnız kilit içinde okunup yazılıyor. Aynı nesilde kuyruktaki ikinci çıkış ikinci POST üretmiyor.
- Yerel oturum yalnız nesil aynıysa kapatılıyor. Sekme kilidi içinde Web Locks alınarak depodaki değer güncel oturum belirteciyle eşleşirse siliniyor. Böylece aynı nesildeki rotasyonun yeni değeri de temizleniyor. Niyet temizliği A kimliğini kullanıyor. Aynı hesap yeniden giriş yaptıysa kayıtlar kullanıcı bazında ortak olduğundan yeni neslin niyetlerine dokunulmuyor. B zaten yayımlandıktan sonra başlatılan çıkış B'ye aittir.
- Kilit bırakılınca ilk görüntüdeki belirteç gönderiliyor. AuthService.LogoutAsync özete göre eski satırı da buluyor. RevokeFamilyAsync aynı FamilyId altında RevokedAtUtc boş olan tüm satırları tek UPDATE ile iptal ediyor. Rotasyon önceki satırı iptal edip aynı ailede halef oluşturuyor. Eski belirteci refresh için tekrar kullanmak 401 ve aile iptali üretir. Logout ise eski satırı aile referansı olarak kabul eder. Satır yoksa işlem etkisizdir, tek başına 204 iptal kanıtı değildir.
- `tests/BusTicket.Web.Tests/SessionManagerTests.cs` iki sırada tek doğru çağrı ve temizlik, rotasyon sırasında çift çıkış ve çevrimdışı çağrı sayısını denetliyor.
- `tests/BusTicket.IntegrationTests/BusTicket.IntegrationTests.csproj` gerçek Web istemcisini web takma adıyla bağlıyor. Yeni `Auth/SessionOwnershipTests.cs` gerçek SessionManager ve AuthApi ile BusTicketApiFactory ve geçici SQLite kullanıyor. Üretim API, ödeme ve şema değişmedi.

## Tek geçişli doğrulama

| Komut | Çıkış | Sonuç |
|---|---:|---|
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | 0 uyarı, 0 hata, 15,09 sn |
| `node tests/BusTicket.Web.Tests/b4-logout-browser.cjs` | 0 | 6 geçti, 0 başarısız, 0 atlandı |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | 842 geçti, 0 başarısız, 0 atlandı, 37,365 sn. Uyarı veya hata bildirilmedi. |

Günlükler ve ayrı Development demo.db dosyası `%LOCALAPPDATA%\Temp\b4r04-feb20bfc` altında. API ve Web HTTP profilleri 5080/5090 üzerinde çalıştı ve durduruldu.

### Oturum ve SQLite kanıtı

- G1 geçti. B'nin yazımı bariyerdeyken A yayımlanmış durumda çıkış başlatıldı. B yazdıktan sonra A temizlendi ve yalnız A'nın ailesi iptal edildi.
- G2 geçti. A'nın silme işlemi bariyerdeyken B kuyruğa girdi. A yerel olarak kapandı, B giriş yaptı ve A iptal edildi.
- G3 geçti. Ayrı sekmeyi temsil eden gerçek refresh sonrasında G1 tekrarlandı. Tek logout gövdesinin özeti A'nın eski satırıyla eşleşti. Önceden etkin halef aynı ailedeydi ve işlem sonunda RevokedAtUtc doluydu. Web testi ayrıca sekme içi rotasyon sırasında iki çıkışın tek POST ürettiğini ve halefin depodan silindiğini doğruladı.
- Üç entegrasyon koşusunda A'nın etkin satırı iptal edildi. Saklanan belirtecin özeti B'nin ayrı ailedeki etkin satırıyla eşleşti. Current B idi, yalnız B niyeti kaldı. Satın alma POST'u, ConnectingPurchases ve Payments satır sayıları sıfırdı. Bariyer ve niyet deposu kontrollü bellek uygulamasıdır. Chromium'da kilit sırası zorlanmadı.
- G4 geçti. Çevrimdışı sahte API'ye tek doğru çağrı yapıldı, yerel oturum kapandı. Bu hata yolunda uzak iptal doğrulanamaz ve otomatik tekrar yoktur.

### Chromium A–F

Değişmemiş UTF-8 ön kontrolü ve Türkçe seçicilerle tüm hata listeleri boştu. A'da normal çıkış ve gecikmiş GET sonrası B yalıtımı, B'de 401 sonrası aynı kullanıcı ve işlem kurtarma, C'de çoklu temizlik ve tek tahsilat geçti. D'de niyet silme, F'de belirteç silme JSException verdi. Her ikisinde tek 204 ve SQLite iptali doğrulandı (R06). F satırı 01A26C20-100D-74A2-BCF8-4C5B630A0140 için RevokedAtUtc NULL değerinden 2026-12-12 21:19:32.0557565 UTC değerine geçti. E'de A'nın gecikmiş 204 yanıtı teslim edildiğinde B'nin checkout adresi, belirteci, niyeti ve 17/19 seçimi korundu (R07).

## Sınırlar ve bağımsız inceleme

Tarayıcının silemediği ham kayıt kalabilir. Sunucu erişilemezse aile etkin kalabilir. Farklı sekmenin yazdığı eşleşmeyen değer silinmez. Aynı kullanıcıya ait farklı aileler kullanıcı kimliğinden ayırt edilemez. İncelemede özellikle G1–G3 satır eşleşmelerini ve E/F tarayıcı kanıtını yeni izole veride doğrulayın. Önceki raporlar korundu. Kabul kararı verilmedi.
