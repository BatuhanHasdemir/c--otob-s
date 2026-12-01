# Faz 0 — İskelet

**Durum:** tamamlandı.

- `dotnet build`: 0 uyarı, 0 hata.
- `dotnet test`: 28/28 test yeşil.
- API ve Web ayağa kalkıyor ve birbirine bağlanıyor.

## Ne yapıldı

- **Ortam:**
  - .NET 10 SDK kuruldu (SDK 10.0.404, runtime 10.0.15). Makinede yalnızca .NET 7 ve 8 vardı, .NET 8'in desteği 10 Kasım 2026'da bitti.
  - `global.json` SDK'yı 10.0.x'e sabitler ve test çalıştırıcı olarak Microsoft.Testing.Platform'u seçer.
- **Solution:** `BusTicket.slnx` (.NET 10'un varsayılan solution biçimi). 5 kaynak projesi ve 2 test projesi var, proje referansları `PLAN.md` §2'deki gibi.
- **Ortak derleme ayarları:**
  - `Directory.Build.props`: net10.0, `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors`.
  - `Directory.Packages.props`: merkezi paket sürüm yönetimi.
  - `.editorconfig`, `.gitignore` (`*.db`, `*.db-wal`, `*.db-shm`, yerel ayar dosyaları dahil).
  - Yerel araç bildirimi `dotnet-tools.json` (`dotnet-ef` 10.0.15).
- **Domain:** `DomainException` (sabit hata kodu taşır).
- **Application:**
  - `IClock` ve `IApplicationDbContext` (henüz `DbSet` yok).
  - Hata modeli: `AppException` + `ErrorKind` (HTTP'den bağımsız kategori) + `ErrorCodes`.
- **Infrastructure:**
  - `AppDbContext` ve boş ilk migration (`InitialCreate`).
  - `PersistenceConventions`: UTC `DateTime`, kuruş olarak saklanan `decimal`.
  - `SqlitePragmaInterceptor` (`busy_timeout`).
  - `DatabaseInitializer`: veri klasörünü oluşturur, WAL'ı açar, migration'ları uygular.
  - `SqliteConnectionStrings` (göreli yolu content root'a göre çözer), `SystemClock`, `DependencyInjection.AddInfrastructure`.
- **Api:**
  - Controller altyapısı ve OpenAPI belgesi. Swagger UI yalnızca Development ortamında açılır.
  - Global hata yönetimi (`GlobalExceptionHandler` + `AddApiProblemDetails`).
  - `/health` ucu (EF Core DB kontrolü).
  - CORS iskeleti (`Cors:AllowedOrigins`), HTTPS yönlendirmesi, Development dışında HSTS.
  - `UserSecretsId` tanımlı.
- **Web:**
  - Standalone Blazor WebAssembly. Şablondaki örnek sayfalar ve Bootstrap kaldırıldı, MudBlazor eklendi.
  - Türkçe ana sayfa API'nin `/health` ucunu çağırıp durumu gösteriyor. Türkçe "Sayfa bulunamadı" sayfası eklendi.
  - API adresi `wwwroot/appsettings.json` içindeki `Api:BaseUrl` ayarından okunuyor.
- **Testler:** Birim testleri (hata modeli) ve entegrasyon testleri (health, hata eşlemesi, CORS, SQLite ayarları, convention'lar).
- **Dokümanlar:** `docs/architecture.md`, `docs/domain-model.md` (Mermaid ER), `README.md`, bu rapor.

## Uçtan uca iz: `GET /health`

Faz 0'da iş akışı henüz olmadığı için en uzun gerçek akış health kontrolüdür. Bu akış controller → servis → domain katmanlarına uğramaz, ama HTTP → middleware → DI → DbContext → SQLite → cevap yolunu baştan sona gösterir.

1. **Açılış** (`src/BusTicket.Api/Program.cs`):
   - `AddInfrastructure()` (`Infrastructure/DependencyInjection.cs`) `AppDbContext`'i kaydeder.
   - Bağlantı dizesi, DbContext ilk istendiğinde son konfigürasyondan okunur: `ConnectionStrings:Default = "Data Source=App_Data/busticket.db"`.
   - `SqliteConnectionStrings.Resolve` bu göreli yolu API'nin content root'una göre mutlak yola çevirir.
2. `app.Services.InitializeDatabaseAsync()` → `DatabaseInitializer.InitializeAsync` (`Infrastructure/Persistence/DatabaseInitializer.cs`):
   1. `App_Data` klasörünü oluşturur.
   2. `PRAGMA journal_mode = WAL;` çalıştırır.
   3. `MigrateAsync` ile `20261201161003_InitialCreate` migration'ını uygular.
3. **İstek:** `GET https://localhost:7080/health` gelir. Middleware sırası:
   1. `UseExceptionHandler` (hata olursa `GlobalExceptionHandler`)
   2. `UseStatusCodePages` (gövdesiz 4xx cevaplara ProblemDetails ekler)
   3. `UseHttpsRedirection`
   4. `UseCors("WebClient")`: istek `https://localhost:7090` origin'inden geliyorsa `Access-Control-Allow-Origin` başlığı eklenir.
4. `MapHealthChecks("/health")` → `AddDbContextCheck<AppDbContext>("database")`: DI'dan bir `AppDbContext` alınır ve `Database.CanConnectAsync()` çağrılır.
5. Bağlantı açılırken `SqlitePragmaInterceptor.ConnectionOpenedAsync` `PRAGMA busy_timeout = 5000;` uygular. SQLite dosyasına bağlanılır.
6. Sonuç `HealthReport.Status = Healthy` olur ve cevap `200 OK`, gövde `Healthy` döner.
7. **Blazor tarafı:**
   - `src/BusTicket.Web/Pages/Home.razor` → `OnInitializedAsync` → `HttpClient.GetAsync("health")`. HttpClient'ın `BaseAddress` değeri `Api:BaseUrl` ayarından gelir.
   - Tarayıcı CORS başlığını kontrol eder, cevap 200 ise ekranda "API durumu: Çalışıyor" görünür.

**Hata yolu da** aynı hattan geçer. Örnek olarak testteki `GET /test/errors/app-conflict` isteği:

1. `ErrorTestController` → `AppException.Conflict("bus_schedule_conflict", ..., extensions)` fırlatır.
2. `GlobalExceptionHandler.Classify` → `ErrorKind.Conflict` → 409 olarak sınıflandırır.
3. `IProblemDetailsService.TryWriteAsync` → `CustomizeProblemDetails` çalışır. Bu adım `code` alanı yoksa ekler, burada zaten var.
4. Cevap: `409 application/problem+json` ve gövde `{"status":409,"code":"bus_schedule_conflict","conflictingDates":[...],"traceId":...}`.

## Kararlar ve nedenleri

- **Hata kategorisi (`ErrorKind`) Application'da, HTTP eşlemesi Api'de.** Application HTTP bilmez. Aynı servis ileride başka bir arayüzden de çağrılabilir. 402/409/422 gibi kararlar tek yerde (`GlobalExceptionHandler.StatusFor`) toplanır.
- **Güvenlik ağı olarak genel 409.** Servisler yarışları kendi kodlarıyla yakalar (Faz 4'te `seat_unavailable`). Yakalanmamış bir `DbUpdateConcurrencyException` ya da `SQLITE_BUSY/LOCKED` yine de 500 değil `409 concurrency_conflict` döner. Bu, "iş kuralı ihlalleri ve çakışmalar asla 500 dönmez" kuralının teknik güvencesidir.
- **Convention'lar model genelinde.** UTC ve kuruş dönüşümü tek tek entity konfigürasyonlarına bırakılsaydı bir alanı unutmak mümkün olurdu. Convention olarak tanımlandıkları için her `DateTime` ve `decimal` alanına otomatik uygulanırlar.
  - Dönüştürücüler hatalı veriyi sessizce düzeltmez, exception fırlatır: UTC olmayan saat ya da kuruş altı kesir bir programlama hatasıdır ve erken görünmelidir.
  - Testler, SQLite'ta paranın gerçekten `INTEGER` olarak saklandığını ve ORDER BY / SUM'ın SQL'de doğru çalıştığını kanıtlıyor.
- **WAL ve busy_timeout şimdiden kuruldu.** Faz 4'teki eşzamanlılık testleri bu ayarlara dayanır. Ayarların gerçekten uygulandığı (`journal_mode = wal`, `busy_timeout = 5000`) testle doğrulandı (`PLAN.md` §6.1-c "doğrula").
- **Migration'lar açılışta uygulanıyor.** Ders projesi için kurulum adımını azaltır. Entegrasyon testleri de aynı yolu kullandığı için migration'lar her test çalıştırmasında doğrulanmış olur.
- **Test kütüphanesi.** xUnit v3 kullanılıyor, doğrulamalar xUnit'in kendi `Assert` sınıfıyla yazılıyor. FluentAssertions bilerek eklenmedi: 8. sürümden itibaren ticari lisanslı.
- **Test çalıştırıcı Microsoft.Testing.Platform.** xUnit v3 (4.x), .NET 10 SDK'da VSTest ile çalışmayı desteklemiyor. Bu yüzden `global.json` içinde `test.runner` ayarlandı. `Microsoft.NET.Test.Sdk` ve `xunit.runner.visualstudio` paketleri gerekmedi.

## Eklenen paketler ve lisansları

| Paket | Sürüm | Proje | Lisans | Neden |
|---|---|---|---|---|
| Microsoft.EntityFrameworkCore.Sqlite | 10.0.15 | Infrastructure | MIT | EF Core + SQLite sağlayıcısı (SQLitePCLRaw Apache-2.0, SQLite public domain) |
| Microsoft.EntityFrameworkCore.Design | 10.0.15 | Api (yalnızca tasarım zamanı) | MIT | `dotnet ef` migration araçları |
| Microsoft.AspNetCore.OpenApi | 10.0.15 | Api | MIT | OpenAPI belgesi üretimi (.NET'in yerleşik çözümü) |
| Swashbuckle.AspNetCore.SwaggerUI | 11.0.1 | Api | MIT | Yalnızca Swagger UI (belgeyi üretmez, gösterir) |
| Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore | 10.0.15 | Api | MIT | `/health` için DB kontrolü |
| Microsoft.AspNetCore.Components.WebAssembly (+ DevServer) | 10.0.15 | Web | MIT | Blazor WASM |
| MudBlazor | 9.14.0 | Web | MIT | UI bileşen kütüphanesi (planda kararlaştırılmış) |
| xunit.v3 | 4.0.3 | Test projeleri | Apache-2.0 | Test çerçevesi |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.15 | IntegrationTests | MIT | `WebApplicationFactory` |
| dotnet-ef (yerel araç) | 10.0.15 | — | MIT | Migration komutları |

## Testler

| Proje | Test sınıfı | Kanıtladığı |
|---|---|---|
| UnitTests | `AppExceptionTests` | Hata fabrikaları doğru tür ve kodu üretiyor, boş kod reddediliyor, `DomainException` kod taşıyor |
| IntegrationTests | `HealthEndpointTests` | `/health` 200 ve `Healthy` dönüyor. Veritabanı gerçek bir dosya olarak oluşuyor |
| IntegrationTests | `ErrorHandlingTests` | Her hata türü doğru HTTP kodu ve `code` ile ProblemDetails dönüyor. Ek alanlar (`conflictingDates`) taşınıyor. 500'de iç ayrıntı sızmıyor. Model doğrulaması `400 validation_failed` ve `errors` dönüyor. Bilinmeyen rota `404 not_found` dönüyor |
| IntegrationTests | `CorsTests` | İzinli origin'e CORS izni veriliyor, bilinmeyen origin'e verilmiyor |
| IntegrationTests | `SqliteSetupTests` | `journal_mode = wal`, `busy_timeout = 5000`, ilk migration uygulanmış |
| IntegrationTests | `PersistenceConventionsTests` | Para `INTEGER` kuruş olarak saklanıyor. ORDER BY / SUM doğru. `DateTime` ve `DateTime?` `Kind=Utc` okunuyor. UTC olmayan saat ve kuruş altı tutar reddediliyor |

Toplam 28 test, hepsi yeşil.

**Elle doğrulama:**

- API'nin `http` ve `https` profilleri ayağa kalktı. `/health`, `/openapi/v1.json` ve `/swagger` açıldı.
- HTTP isteği HTTPS'e yönlendirildi (307).
- Web arayüzü açıldı ve "API durumu: Çalışıyor" gösterdi. Tarayıcı konsolunda hata yoktu. Bilinmeyen adres Türkçe "Sayfa bulunamadı" sayfasını gösterdi.

## Varsayımlar

1. **Hedef çatı:** .NET 10 LTS. `global.json` `rollForward: latestFeature` ile 10.0.x içindeki en yeni SDK'yı kabul eder.
2. **Portlar:** API `https://localhost:7080` / `http://localhost:5080`, Web `https://localhost:7090` / `http://localhost:5090`.
3. **Health ucu:** `/api` altında değil `/health` adresinde. Düz metin `Healthy` / `Unhealthy` döner ve OpenAPI belgesinde görünmez.
4. **Swagger UI** yalnızca Development ortamında açılır. Üretimde API yüzeyi ilan edilmez.
5. **Planda olmayan genel hata kodları:**
   - `concurrency_conflict`: servisin yakalamadığı yarışlar için 409.
   - `internal_error`: 500.
   - `http_<durum>`: çerçevenin ürettiği diğer durumlar (ör. 405, 415).
   - Özellik kodları (ör. `seat_unavailable`) ilgili fazda `ErrorCodes`'a eklenir.
6. **`DomainException` varsayılan olarak 422'ye eşlenir.** Durum çakışmaları (409) servis katmanında `AppException.Conflict` ile açıkça bildirilir.
7. **Veritabanı yolu:** `App_Data/busticket.db`, API'nin content root'una göre çözülür. `busy_timeout` 5000 ms.
8. **Kimlik türleri:** Tüm entity'lerde `Guid`, `City` için `int` (`docs/domain-model.md`). Kesin hali ilgili fazda belirlenir.
9. **Web istemcisi:**
   - Dış font ya da CDN kullanılmıyor (ileride sıkı CSP için). MudBlazor'ın varsayılan teması kullanılıyor.
   - API adresi `wwwroot/appsettings.json` → `Api:BaseUrl` ayarından okunuyor.
10. **Dosya konumları ve yerel ayarlar:**
    - Yerel araç bildirimi `.config/` yerine kökte (`dotnet-tools.json`), .NET 10'un varsayılanı.
    - `.claude/` klasörü (Claude Code önizleme ayarları) git'e alınmıyor.

## Bilinen eksikler ve notlar

- **Açılışta EF Core uyarısı:** "No instantiatable types implementing IEntityTypeConfiguration" uyarısı loglanıyor, çünkü henüz entity yok. Faz 1'de ilk konfigürasyonla kaybolur.
- **HTTP profili:** API yalnızca `http` profiliyle çalıştırılırsa "Failed to determine the https port" uyarısı loglanır. Bu beklenen bir durumdur. Önerilen profil `https`.
- **HTTPS geliştirme sertifikası:** Bu makinedeki sertifika henüz güvenilir değil. Tarayıcıdan `https` ile çalışmak için `dotnet dev-certs https --trust` bir kez çalıştırılmalı (README'de anlatılıyor). Elle doğrulama bu yüzden tarayıcıda `http` profilleriyle, `https` tarafı `curl` ile yapıldı.
- **Güvenlik başlıkları ve CSP:** `X-Content-Type-Options`, `Referrer-Policy` ve CSP (`PLAN.md` §10) henüz eklenmedi. Plan bunlar için bir faz belirtmiyor. Faz 1'de kimlik doğrulamayla birlikte eklenmesini öneririm.
- **Blazor'da Türkçe kültür ve saat dilimi:** Türkçe kültür ve Europe/Istanbul gösterimi için ICU verisi ayarı Faz 5'e bırakıldı.

## Sonraki fazlarda sorulacak / not edilen konular

- **Audit (Faz 1 başında sorulacak):** Faz 1 (refresh token reuse, hesap kilitlenmesi) ve Faz 6 (sefer iptali, başarısız iade) audit kaydı istiyor, ama audit altyapısı Faz 7'de. Öneri: `AuditLog` entity'si ve elle yazan basit bir `IAuditLogger` Faz 1'de gelsin, interceptor ve uçlar Faz 7'de kalsın.
- **Faz 4 bilinen eksik:** Ödeme başarılı olduktan sonra, TX-2'den önce süreç çökerse `Payment` kaydı oluşmaz ve iade tetiklenmez. Simülatörde gerçek para olmadığı için kapsam dışı. Faz 4 raporunda belirtilecek.
- **Faz 4 isteğe bağlı:** `Ticket` üzerinde aktif biletler için `TripSeatId` filtreli unique index. Çift satışa karşı DB düzeyinde ikinci güvenlik ağı olur, onay gerekir.
- **Record DTO'larında doğrulama:** Positional record'larda DataAnnotations attribute'ları `property:` hedefiyle değil, doğrudan constructor parametresine yazılmalı. Aksi halde ASP.NET Core çalışma anında exception fırlatıyor (testte görüldü ve düzeltildi).
