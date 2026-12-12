# BusTicket — B4 oturum yaşam döngüsü statik kod incelemesi

**Kapsam:** Kullanıcının yüklediği `busticket-review.zip` içindeki 11 dosya. Bu, yüklenen kaynakların bağımsız statik değerlendirmesidir; tam deponun derlenmesi, Chromium, API ya da gerçek SQLite senaryoları bu inceleme ortamında yeniden çalıştırılmadı. Geliştiricinin önceki 838/838 .NET ve 6/6 Chromium sonuçları **aktarılmış kanıttır**, burada yeniden ölçülmüş değildir.

**Sonuç: CHANGES REQUIRED — NOT READY (statik inceleme).** B4-R08 için açık ve kod/test tarafından teyit edilen bir kabul boşluğu mevcut. R06 ve R07 açısından kodun düzeltme yönü makul ve daha önce geliştirici tarayıcı kanıtı bildirdi, ancak bağımsız çalıştırma bu kaynak paketiyle mümkün değildir.

## F1 — P2, kabul engeli: Yeni giriş yarışı kazandığında eski açık çıkışın sunucu iptali atlanıyor

**Kaynak:** `src/BusTicket.Web/Auth/SessionManager.cs:97–110, 135–160`; `tests/BusTicket.Web.Tests/SessionManagerTests.cs:188–231` özellikle `loginFirst == true` için 221–225.

**Gözlenen kontrol akışı:** `LogoutAsync` `LoginGeneration` değerini `_gate` beklemesinden **önce** okuyor. B hesabının `AcceptAsync` işlemi kilidi ilk alıp durum yayımlarsa, çıkış kilidi aldığında `outgoing.Generation != generation` olur ve yöntem 109. satırda hemen `return` eder. Ne A hesabının satın alma niyetleri temizlenir ne A'nın token'ıyla `POST /api/auth/logout` gönderilir. Test, giriş önce tamamlandığında `Assert.Empty(cleared)` ve `Assert.Empty(_api.LogoutCalls)` diyerek bunu kabul edilen davranış olarak sabitliyor.

**Etkisi:** Kullanıcının A için başlattığı açık çıkış, A'nın sunucudaki yenileme ailesini iptal etmeden tamamlanabilir. Bu, yanlışlıkla B'nin token'ının gönderilmesini önlese de A için sunucu logout garantisini yerine getirmez. Bir sunucu token'ının hâlâ geçerli olduğuna ilişkin gerçek API/SQLite testi bu ZIP'te bulunmuyor; sunucu etkisi mevcut kod yolundan ve önceki geliştirici raporunun kendi açıklamasından çıkarımdır.

**Önerilen dar düzeltme:** Çıkış niyetini tek bir **sahip + token + nesil** görüntüsü olarak yakalayıp kullanıcı/nesil değişmişse yeni B oturumunun yerel durumuna ve token'ına dokunmadan, mümkünse A'nın yakalanan ailesini sunucuda iptal etmeyi ve A'nın sekme niyetlerini temizlemeyi sağlayan açık bir eşzamanlılık sözleşmesi kurun. Token rotasyonu ve başka sekmelerin davranışı nedeniyle gerçek sunucu logout sözleşmesini kontrol edin; hangi token'ın revokasyonu hangi aileyi geçersiz kılıyor varsaymayın.

**Zorunlu regresyon:** A açık oturumdayken B `LoginAsync` kilidi alır; B token yazımı bariyerde tutulur; A `LogoutAsync` çağrılır; bariyer açılır. A ve B token kimliklerinin/SQLite ailelerinin karışmadığını, B'nin etkin kaldığını ve A için açık çıkışın doğru sunucu etkisinin üretildiğini kontrol edin. Ters kilit sırasını da deneyin. Salt `LogoutCalls` listesinde B token'ı bulunmaması yeterli değildir; A'nın iptalinin de denetlenmesi gerekir.

## R06 — Statik olarak düzeltilmiş görünen yollar; bağımsız çalıştırma gerekir

**Kaynak:** `SessionManager.cs:97–160`; `SessionStorage.cs:25–44`; `wwwroot/js/session.js:9–28`.

Yerel refresh-token silme `JSException`/iptal hatası fırlatırsa kod 130–133'te bunu kaydediyor, 135'te yerel oturumu kapatıyor, 139'da satın alma temizliğini ayrıca deniyor ve 153–160'ta yakalanmış `refreshToken` ile sunucu çıkışını ayrıca çağırıyor. Bu, önceki hata yolunu doğru biçimde ayırıyor. Ancak tarayıcı depolaması ve sunucu erişimi birlikte başarısızsa kalan yerel token ve uzak oturumun güvenceli temizliği yapılamıyor. Bu sınırlama kullanıcıya yönelik garanti olarak sunulmamalı.

## R07 — Statik olarak düzeltilmiş görünen yönlendirme; bağımsız çalıştırma gerekir

**Kaynak:** `src/BusTicket.Web/Layout/MainLayout.razor:183–189`.

Layout, çıkış başındaki nesli kaydediyor; çağrı bittikten sonra nesil değişmiş veya yeni oturum mevcutsa yönlendirmiyor. Bu, A'nın gecikmiş logout tamamlanmasının B'nin checkout'unu değiştirmesini önlemeyi hedefliyor. Geliştirici raporunda gerçek yanıtın gecikmeli bırakıldığı ve B URL'sinin korunduğu bildirilmiş; ZIP'te browser test betiği veya tam test koşumu bulunmadığından yeniden çalıştırılmadı.

## Diğer sınırlar

- `SessionManager.cs:153–160` sunucu revokasyon çağrısı başarısız olursa uyarı yazıp döner; bu, yerel çıkış ile sunucu tarafındaki revokasyonun her zaman eşit olmadığı bir başarısızlık modudur. Daha önceki davranış ve kabul politikası bilinmeden bağımsız yeni kabul engeli olarak sınıflandırılmadı.
- Aynı kullanıcı için farklı sekmede token rotasyonu söz konusu olduğunda `SessionManager.cs:117–125` kayıtlı token artık snapshot ile eşleşmiyorsa yerel depoyu silmiyor; ardından 153'te eski snapshot token'ı sunucuya gönderiyor. Mevcut ZIP, API'nin bu durumda token ailesini hangi kuralla iptal ettiğini göstermiyor. Entegrasyon incelemesinde doğrulanmalı.
- `Checkout` bileşeninde kapsam iptal/temizleme `_scope` referansını önce ayırıyor (`ConnectingCheckout.razor:439–454`); geç yanıtlar yazmadan önce `EnsureCurrent` kontrolü kullanıyor (`ConnectingCheckout.cs:167–172,225–244`). Bu tasarım gecikmiş durumun yeni hesaba yazılmasını önlemeye yardımcı oluyor.

## İnceleme kararı

**B4-R06:** Düzeltme kodu statik olarak uygun; geliştiricinin 6/6 Chromium sonucunu yeniden üretmedim, dolayısıyla bağımsız CLOSED kararı yok.

**B4-R07:** Yönlendirme guard'ı statik olarak uygun; geliştirici tarayıcı sonucu mevcut, bağımsız CLOSED kararı yok.

**B4-R08:** **OPEN (P2).** Özgün yanlış-B-token hatası önlenmiş, ancak aynı yarışın `loginFirst` sırası A'nın açık çıkışını tamamen atlıyor; mevcut test bu davranışı bekliyor.

**Genel karar:** B4 ve Stage B için şu kaynaklarla **APPROVED** denilemez. Önce R08'in açık çıkış sözleşmesi düzeltilecek veya mevcut davranış yetkili ürün/güvenlik kararında açıkça kabul edilecek; ardından hedefli entegrasyon ve bağımsız kontrol gerekir.
