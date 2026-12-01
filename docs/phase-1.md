# Faz 1 — Kimlik

**Durum:** tamamlandı.

- `dotnet build`: 0 uyarı, 0 hata.
- `dotnet test`: 104/104 yeşil (18 birim, 86 entegrasyon).

## Faz başında alınan kararlar (kullanıcıya soruldu)

| Konu | Karar |
|---|---|
| Faz 1 ve 6'daki audit olayları (audit altyapısı Faz 7'de) | Hepsi Faz 7'ye ertelendi. Refresh token'ın tekrar kullanılması şimdilik yalnızca log'a uyarı olarak yazılıyor. |
| §4'te `ApplicationUser` için aktiflik alanı yok, §3/§7/§9 pasifleştirmeden söz ediyor | `IsActive` alanı eklendi. Pasifleştirme ucu Faz 2'de. |
| §7 parola değişimini anlatıyor, §8'de uç yok | `POST /api/auth/change-password` eklendi. |
| Güvenlik başlıkları ve CSP için faz belirtilmemiş | API'ninkiler bu fazda eklendi, Blazor CSP'si Faz 5'te. |

## Ne yapıldı

- **Domain:**
  - `RefreshToken` entity'si. Durum geçişleri metotlarla yapılır: `Issue`, `Rotate`, `Revoke`, `IsActive`. Geçersiz geçiş `DomainException` fırlatır.
  - `ICompanyOwned` arayüzü (firma izolasyonu için işaret).
- **Application:**
  - `AuthService`: kayıt, giriş, refresh (döndürme ve tekrar kullanım tespiti), çıkış, parola değişimi, kullanıcının tüm token'larını iptal etme.
  - Arayüzler: `ICurrentUser`, `IIdentityService`, `IAccessTokenIssuer`.
  - `RefreshTokenCrypto`: 32 rastgele bayt, base64url, SHA-256 hash.
  - Sabitler: `Roles`, `AuthClaims`.
  - DTO'lar: `Contracts/Auth/*`, framework bağımlılığı olmayan record'lar.
  - Yeni hata kodları.
- **Infrastructure:**
  - Identity: `ApplicationUser : IdentityUser<Guid>` (`FullName`, `CompanyId`, `IsActive`, `CreatedAtUtc`), `AppDbContext : IdentityDbContext`.
  - Parola politikası: en az 10 karakter. 5 hatalı denemede 10 dakika kilit.
  - `IdentityService` (Identity adaptörü), `JwtAccessTokenIssuer` (HS256).
  - JwtBearer doğrulama ayarı. `JwtOptions` açılışta doğrulanır, anahtar yoksa API açılmaz.
  - `IdentitySeeder`: rolleri ve ilk PlatformAdmin'i oluşturur.
  - `CompanyIsolation`: adlandırılmış global query filter.
  - Fluent konfigürasyonlar ve `AddIdentityAndRefreshTokens` migration'ı.
- **Api:**
  - `AuthController` (5 uç).
  - Policy'ler (`Passenger`, `CompanyAdmin`, `PlatformAdmin`) ve "varsayılan olarak giriş zorunlu" kuralı.
  - `HttpContextCurrentUser`, IP başına rate limit (429 + `Retry-After`), `SecurityHeadersMiddleware`, token cevaplarında `Cache-Control: no-store`.
- **Dokümanlar:** `docs/architecture.md` (kimlik ve yetki bölümü), `docs/domain-model.md` ve `README.md` (sırlar, API uçları) güncellendi.

## Uçtan uca iz: `POST /api/auth/refresh`

1. **İstek:** `{"refreshToken":"<43 karakter>"}` gelir. Middleware sırası (`Program.cs`):
   1. `SecurityHeadersMiddleware`: başlıkları `OnStarting` ile ekler.
   2. `UseExceptionHandler`, `UseStatusCodePages`, `UseHttpsRedirection`, `UseCors`.
   3. `UseRateLimiter`: `auth` policy'si, IP başına sabit pencere. Sınır aşılırsa 429.
   4. `UseAuthentication`: token yok, sorun değil. `UseAuthorization`: uç `[AllowAnonymous]`.
2. **Controller:** `AuthController.Refresh` (`src/BusTicket.Api/Controllers/AuthController.cs`). `[ApiController]` DTO'yu doğrular (`RefreshRequest`: `[Required, StringLength(128)]`), sonra `IAuthService.RefreshAsync` çağrılır.
3. **Servis:** `AuthService.RefreshAsync` (`src/BusTicket.Application/Auth/AuthService.cs`):
   1. `RefreshTokenCrypto.Hash(token)` ile SHA-256 hash hesaplanır. `IApplicationDbContext.RefreshTokens` içinde `TokenHash` ile aranır (unique index). Bulunamazsa `401 invalid_refresh_token`.
   2. **Domain:** `RefreshToken.IsRevoked` true ise tekrar kullanım var demektir. `RevokeFamilyAsync`, `UPDATE RefreshTokens SET RevokedAtUtc = @now WHERE FamilyId = @f AND RevokedAtUtc IS NULL` çalıştırır (`ExecuteUpdateAsync`). Bir uyarı loglanır (token yazılmaz) ve 401 döner.
   3. `RefreshToken.IsExpired(now)` ise 401. Saat `IClock`'tan alınır.
   4. `IIdentityService.FindActiveUserAsync` → `IdentityService` → `UserManager.FindByIdAsync` + `GetRolesAsync`. Kullanıcı yok ya da pasifse aile iptal edilir ve 401 döner.
   5. **Domain:** `RefreshToken.Rotate(newHash, now, 14 gün, ip)` aynı ailede yeni bir token üretir. Eski token'da `RevokedAtUtc` ve `ReplacedByTokenId` doldurulur.
4. **DB:** Tek `SaveChangesAsync` = tek transaction:
   - `UPDATE RefreshTokens SET RevokedAtUtc=@now, ReplacedByTokenId=@id WHERE Id=@old AND RevokedAtUtc IS NULL`
   - `INSERT` yeni token.
   - `RevokedAtUtc` concurrency token olduğu için aynı token'la eşzamanlı ikinci bir istek 0 satır günceller. `DbUpdateConcurrencyException` fırlar, serviste 401'e çevrilir, aile ikiye ayrılmaz.
5. **Token:** `IAccessTokenIssuer.Issue` → `JwtAccessTokenIssuer` (`src/BusTicket.Infrastructure/Identity/JwtAccessTokenIssuer.cs`). HS256, 15 dakikalık JWT: `sub`, `email`, `name`, `role`, `jti`, CompanyAdmin için `company_id`.
6. **Cevap:** `200 OK` + `AuthResponse` (yeni access token, yeni refresh token, bitiş zamanları, kullanıcı bilgisi). Başlıklarda `Cache-Control: no-store` ve güvenlik başlıkları var.

**Sonraki isteklerde yetki:**

1. `Authorization: Bearer <jwt>` başlığı JwtBearer tarafından doğrulanır: issuer, audience, imza, süre ve HS256.
2. `HttpContextCurrentUser` claim'lerden `UserId`, `Role` ve `CompanyId` değerlerini okur.
3. Policy kontrol edilir. Rol uyuşmazsa `403 forbidden`, token yoksa `401 unauthorized` döner (ProblemDetails + `WWW-Authenticate: Bearer`).
4. `AppDbContext.CurrentCompanyId` yalnızca CompanyAdmin için dolu olur. Firma izolasyonu filtresi bu değeri kullanır.

## Kararlar ve nedenleri

- **Kurallar Application/Domain'de, Identity Infrastructure'da.**
  - `AuthService` Identity tiplerini görmez. Kullanıcı işlemlerini `IIdentityService`, JWT üretimini `IAccessTokenIssuer` arayüzüyle yapar.
  - Refresh token'ın durum geçişleri `RefreshToken` entity'sinde metotlarla yapılır ve birim testle kanıtlanır.
- **Aile iptali tek bir `UPDATE` ile.** Token'ları yükleyip tek tek iptal etmek, aynı anda kaydedilen yeni bir token'ı kaçırabilirdi. SQLite yazmaları sıraya koyduğu için tek bir `UPDATE`, o ana kadar kaydedilmiş bütün token'ları yakalar.
- **`RevokedAtUtc` concurrency token.** Aynı token'la gelen eşzamanlı iki refresh'ten yalnızca biri kazanır.
  - Deterministik test: iki ayrı `DbContext` aynı token'ı döndürür, ikinci kayıt `DbUpdateConcurrencyException` fırlatmalıdır.
  - Ayrıca 10 paralel HTTP isteğiyle stres testi var: tam 1 tanesi 200 alıyor, 500 hiç yok.
  - **Testin gerçekten başarısız olabildiği elle denendi:** `IsConcurrencyToken()` satırı geçici olarak kaldırılınca deterministik test kırmızıya döndü ("No exception was thrown"). Satır geri alındı.
- **Varsayılan olarak giriş zorunlu.** `MapControllers().RequireAuthorization()` kullanılıyor. Yeni bir controller'da `[Authorize]` unutulursa uç açık kalmaz, anonim uçlar `[AllowAnonymous]` ile açıkça işaretlenir.
  - Global fallback policy bilerek kullanılmadı: bilinmeyen rotalar da 401 döner, 404 kaybolurdu.
- **Firma izolasyonu kapalı başlar.** Firması olmayan çağıran firma verisini boş görür. Filtreyi kapatmak bilinçli bir `IgnoreQueryFilters([CompanyIsolation.FilterName])` çağrısı gerektirir.
  - EF modeli önbelleğe alındığı halde filtrenin her `DbContext` için kendi çağıranını kullandığı testle doğrulandı.
  - Filtre adlandırılmış (EF Core 10) olduğu için ileride başka filtreler eklense de yalnızca bu filtre kapatılabilir.
- **Giriş hatası her zaman aynı (`invalid_credentials`).** E-posta yok, parola yanlış, hesap kilitli ve hesap pasif durumları dışarıdan ayırt edilemez (§7: genel hata mesajı, hesap varlığı sızdırılmaz).
- **Yanlış mevcut parola 401 değil `400 current_password_incorrect`.** Faz 5'teki istemci 401 alınca token yenilemeyi deneyip oturumu kapatacak. Yanlış parola yazmak oturumu sonlandırmamalı.
- **JWT ayarları açılışta doğrulanıyor.** İmza anahtarı yoksa ya da 32 bayttan kısaysa API açılmaz ve hata mesajı ne yapılacağını söyler. Anahtarsız ya da zayıf anahtarla çalışan bir API kalmaz.
- **Güvenlik başlıkları `OnStarting` ile ekleniyor.** Smoke test sırasında görüldü: exception handler hata cevabını üretirken tüm başlıkları temizliyor, bu yüzden 401/409/500 cevaplarında başlıklar kayboluyordu. Başlıklar artık cevap gönderilmeden hemen önce ekleniyor. Hata cevapları için test durumları eklendi.

## Eklenen paketler ve lisansları

| Paket | Sürüm | Proje | Lisans | Neden |
|---|---|---|---|---|
| Microsoft.EntityFrameworkCore | 10.0.15 | Application | MIT | `IApplicationDbContext` içindeki `DbSet<T>`, async LINQ, `ExecuteUpdateAsync` |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.15 | Application | MIT | `AddApplication()` |
| Microsoft.Extensions.Logging.Abstractions | 10.0.15 | Application | MIT | `AuthService` güvenlik uyarısı |
| Microsoft.Extensions.Options | 10.0.15 | Application | MIT | `IOptions<RefreshTokenOptions>` |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 10.0.15 | Infrastructure | MIT | Identity'nin EF Core store'u |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.15 | Infrastructure | MIT | JWT doğrulama. JWT üretimi için gereken `Microsoft.IdentityModel.*` 8.x paketlerini (MIT) de aynı sürümle getirir |

## Testler

| Proje | Test sınıfı | Kanıtladığı |
|---|---|---|
| UnitTests | `RefreshTokenTests` | Verme, süre sınırı, aynı ailede döndürme, iptal edilmiş/süresi dolmuş token'ın döndürülememesi, iptalin idempotent olması, UTC zorunluluğu |
| UnitTests | `RefreshTokenCryptoTests` | 43 karakter base64url, benzersizlik, SHA-256 (bilinen değer), hash ≠ token |
| IntegrationTests | `RegistrationTests` | 201 + token'lar. JWT claim'leri, issuer, audience, 15 dk ömür. İstekte gönderilen rol yok sayılıyor. Aynı e-posta → 409. Geçersiz girdi → 400. 10 eşzamanlı aynı e-posta kaydı → tam 1 hesap, 9 × 409, 500 yok. `no-store` başlığı |
| IntegrationTests | `LoginTests` | Başarılı giriş. Yanlış parola ve bilinmeyen e-posta için aynı 401. 5 hata → kilit (doğru parola da reddediliyor, kilit yaklaşık 10 dk). Başarılı giriş sayacı sıfırlıyor. Pasif kullanıcı → 401. Seed edilen PlatformAdmin giriş yapabiliyor |
| IntegrationTests | `RefreshTokenTests` | Döndürme ve DB'deki iz. Yalnızca hash saklanıyor. Tekrar kullanım ailenin tamamını iptal ediyor, başka bir oturuma dokunmuyor. Logout. Bilinmeyen ve süresi dolmuş token (sahte saatle 14 gün ileri). Pasif kullanıcı. Deterministik eşzamanlılık kanıtı. 10 paralel refresh |
| IntegrationTests | `ChangePasswordTests` | Tüm oturumlar kapanıyor, yeni oturum çalışıyor, yalnızca yeni parola geçerli. Yanlış mevcut parola → 400. Kısa parola → 400. Anonim → 401 |
| IntegrationTests | `AuthorizationTests` | 3 rol × 3 policy matrisi (403 `forbidden`). Anonim → 401 + `WWW-Authenticate`. Attribute'suz uç da giriş istiyor. `ICurrentUser` token'dan okunuyor. `company_id` claim'i olmayan CompanyAdmin token'ı → 403. Başka anahtarla imzalı, süresi dolmuş, başka issuer'dan ve bozuk token → 401 |
| IntegrationTests | `RateLimitTests` | Sınır aşılınca 429 `rate_limited` + `Retry-After`. Diğer uçlar sınırlanmıyor |
| IntegrationTests | `SecurityHeadersTests` | Başarılı, 404, 401, 409 ve 500 cevaplarının hepsinde güvenlik başlıkları var |
| IntegrationTests | `CompanyIsolationTests` | CompanyAdmin yalnızca kendi firmasını görüyor (id ile aramada bile). Firmasız çağıran hiçbir şey görmüyor. Filtre bilinçli kapatılınca hepsi görünüyor. Filtre her `DbContext` için ayrı değerlendiriliyor |
| IntegrationTests | `IdentitySeedTests` | 3 rol ve tek PlatformAdmin oluşuyor. Seeder tekrar çalışınca kopya oluşmuyor |

Faz 0 testlerinin hepsi geçmeye devam ediyor. Test controller'larına `[AllowAnonymous]` eklendi, çünkü artık tüm controller'lar varsayılan olarak giriş istiyor.

Entegrasyon testlerinde kullanılan imza anahtarı ve PlatformAdmin parolası yalnızca testlere ait sabit değerlerdir. Gerçek sırlar repoda yok.

**Elle doğrulama (smoke):**

- İmza anahtarı olmadan API açılmayı reddetti (`OptionsValidationException`, mesajda user-secrets komutu yazıyor).
- Her açılışta yeni üretilen geçici bir anahtarla çalıştırıldı:
  - register → 201
  - refresh → 200
  - eski token'ı tekrar kullanma → 401 `invalid_refresh_token`
  - anonim change-password → 401
  - OpenAPI belgesinde 5 auth ucu görünüyor
- Hata cevaplarında güvenlik başlıklarının eksik olduğu bu sırada görüldü ve düzeltildi.

## Varsayımlar

1. **Kimlikler:** Identity anahtar türü `Guid`. Yeni kimlikler `Guid.CreateVersion7()` ile üretiliyor (zamana göre sıralı, index dostu).
2. **Kullanıcı adı = e-posta.** Identity'nin kullanıcı adı karakter kısıtı kapalı, e-posta biçimi DTO'da doğrulanıyor. `NormalizedEmail` için unique index eklendi, çünkü Identity'nin varsayılan index'i unique değil.
3. **Kayıt:** Kayıt sonrası kullanıcı otomatik giriş yapmış olur (`201` + `AuthResponse`).
4. **Logout:** Anonim çağrılabilir, refresh token yeterlidir. Böylece access token'ın süresi dolmuşsa da çıkış yapılabilir. Bilinmeyen token sessizce `204` döner.
5. **Tekrar kullanım tespiti:** İptal edilmiş bir token'ın (döndürülmüş ya da logout edilmiş) her gelişi tekrar kullanım sayılır ve aile iptal edilir. Süresi dolmuş token yalnızca reddedilir, aile iptal edilmez.
6. **Refresh hataları:** Hepsi tek kod döner (`invalid_refresh_token`). İstemci her durumda oturumu kapatır.
7. **Parola değişimi:** Başarılı değişim kullanıcının bütün refresh token'larını iptal eder ve o oturum için yeni bir token çifti döner (`200`).
8. **JWT:**
   - Claim listesine `name` (FullName) eklendi, arayüzde kullanıcı adını göstermek için.
   - Saat kayması toleransı 30 sn. Gelen claim'lerin isim eşlemesi (`MapInboundClaims`) kapalı, `sub`/`role` olduğu gibi kalıyor.
9. **Rate limit:**
   - Sabit pencere, IP başına 60 sn'de 10 istek.
   - Kimlik uçlarının hepsi tek bir sayacı paylaşıyor (register, login, refresh, logout, change-password).
   - Değerler `RateLimiting:Auth` ayarından değiştirilebilir.
10. **Yeni hata kodları:** `invalid_credentials`, `invalid_refresh_token` (401), `email_already_registered` (409), `current_password_incorrect` (400), `rate_limited` (429). Domain'in iç koruması için `refresh_token_inactive`, normalde dışarı çıkmaz.
11. **PlatformAdmin seed:**
    - Roller her açılışta garanti edilir.
    - Admin yalnızca e-posta ve parolanın ikisi de ayarlıysa oluşturulur. Yalnızca biri ayarlıysa açılış hata verir.
    - Mevcut hesap asla değiştirilmez. Varsayılan ad "Platform Yöneticisi".
12. **Güvenlik başlıkları:** Plandakilere ek olarak `X-Frame-Options: DENY` eklendi. API'nin CSP'si `default-src 'none'; frame-ancestors 'none'`, Swagger UI hariç.
13. **`CreatedByIp`:** En fazla 45 karakter (IPv6). Kişisel veri olarak yalnızca güvenlik incelemesi için tutuluyor.
14. **Firma yabancı anahtarı:** `ApplicationUser.CompanyId` için FK yok. `Company` entity'si Faz 2'de geldiğinde eklenecek.

## Bilinen eksikler ve notlar

- **Access token iptal edilemez.** Parola değişimi ya da pasifleştirmeden sonra mevcut access token en fazla 15 dakika daha geçerlidir. JWT durumsuz olduğu için bu bilinçli bir ödün. Refresh token'lar anında iptal ediliyor.
- **Audit yok (Faz 7'de gelecek).** Refresh token'ın tekrar kullanılması şimdilik log'a uyarı olarak yazılıyor, hesap kilitlenmesini Identity kendisi logluyor. Audit kaydı Faz 7'de, kullanıcı kararıyla.
- **Eski refresh token'lar silinmiyor.** Süresi dolmuş ve iptal edilmiş kayıtlar tabloda birikir. Temizlik işi planda yok, gerekirse Faz 8'de eklenebilir.
- **Proxy arkasında rate limit.** Rate limit `RemoteIpAddress`'e göre. Reverse proxy arkasında çalışılacaksa `ForwardedHeaders` ayarı gerekir. Dağıtım kapsam dışı.
- **Birden çok sekme (Faz 5).** Aynı refresh token'ı iki sekme peş peşe kullanırsa ikincisi tekrar kullanım sayılır ve tüm oturum kapanır. Bu, sıkı döndürmenin bilinen sonucu. Faz 5'te istemcinin sekmeler arası tek refresh yapması düşünülmeli.
- **Swagger'da "Authorize" düğmesi yok.** OpenAPI belgesinde Bearer güvenlik şeması tanımlı değil, korumalı uçlar Swagger'dan token girilerek denenemiyor. Faz 2'de ilk korumalı uçlarla birlikte eklenebilir.
- **Gerçek yetki senaryoları sonraki fazlarda.** §11'deki "A firmasının admini B firmasının sefer/otobüsüne 404" ve "başkasının booking'ine 404" testleri, ilgili uçlar geldiğinde (Faz 2–4) yazılacak. Bu fazda policy'ler ve izolasyon filtresi test controller'ı ve test entity'siyle kanıtlandı.
