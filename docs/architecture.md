# Mimari

BusTicket, Clean Architecture ile kurulmuş bir ASP.NET Core Web API ve ondan bağımsız bir Blazor WebAssembly istemcisinden oluşur. Bu belge katmanları, bağımlılık yönünü ve bu kararların nedenlerini anlatır. Ayrıntılı spesifikasyon `PLAN.md` içindedir.

## Katmanlar ve bağımlılık yönü

```mermaid
flowchart LR
    Web["BusTicket.Web<br/>(Blazor WASM)"] -- "yalnızca HTTP" --> Api
    Api["BusTicket.Api"] --> Application
    Api -. "yalnızca DI kaydı" .-> Infrastructure
    Infrastructure["BusTicket.Infrastructure"] --> Application
    Infrastructure --> Domain
    Application["BusTicket.Application"] --> Domain["BusTicket.Domain"]
```

Oklar "bağımlıdır" anlamına gelir ve hepsi içe, Domain'e doğru bakar.

| Proje | Sorumluluk | Bağımlılıkları |
|---|---|---|
| `BusTicket.Domain` | Entity'ler, enum'lar, saf iş kuralları (`SeatSelectionPolicy`, durum geçişleri), `DomainException` | Yok (hiçbir paket yok) |
| `BusTicket.Application` | Use-case servisleri, DTO'lar (`Contracts/`), dış dünyaya açılan arayüzler (`IApplicationDbContext`, `IClock`, ileride `IPaymentGateway`, `ICurrentUser` ...), hata modeli (`AppException`, `ErrorKind`, `ErrorCodes`) | Domain |
| `BusTicket.Infrastructure` | EF Core + SQLite (`AppDbContext`, migration'lar, convention'lar), ileride Identity, JWT, sahte ödeme, audit interceptor, arka plan işleri | Application, Domain |
| `BusTicket.Api` | Controller'lar, middleware, hata → HTTP eşlemesi, CORS, Swagger, health | Application, Infrastructure (yalnızca DI) |
| `BusTicket.Web` | Blazor WebAssembly arayüzü (MudBlazor) | Proje referansı yok, API'ye HTTP ile konuşur |
| `BusTicket.UnitTests` | Domain ve Application birim testleri | Domain, Application |
| `BusTicket.IntegrationTests` | Gerçek HTTP hattı ve gerçek SQLite dosyasıyla uçtan uca testler | Api, Infrastructure |

### Neden bu yapı?

- **İş kuralları test edilebilir kalır.** Domain ve Application HTTP'den ve veritabanından habersizdir. Yan koltuk cinsiyet kuralı ya da iade oranı gibi kurallar saf C# olarak, sunucu ayağa kaldırılmadan test edilir.
- **Altyapı değiştirilebilir.** Application yalnızca arayüz tanımlar (`IClock`, `IApplicationDbContext`, ileride `IPaymentGateway`). Testte sahte saat ya da sahte ödeme kullanılabilir. SQLite ileride başka bir veritabanıyla değiştirilse iş kuralları etkilenmez.
- **Controller ince kalır.** Controller'ın işi yetki kontrolü, DTO alma, servisi çağırma ve sonucu HTTP'ye eşlemekle sınırlıdır. Kural controller'da olursa hem test edilemez hem de Blazor ile API arasında kopyalanır.
- **Web, API'den bağımsızdır.** Blazor istemcisinin API projesine referansı yoktur. İki uygulama ayrı derlenir ve ayrı yayına alınır. İstemcideki yetki kontrolleri yalnızca kullanıcı deneyimi içindir, asıl kontrol her zaman sunucudadır.

## Bir isteğin yolu

```mermaid
sequenceDiagram
    participant C as İstemci (Blazor)
    participant M as Middleware hattı (Api)
    participant Ctl as Controller (Api)
    participant S as Servis (Application)
    participant D as Domain
    participant DB as AppDbContext → SQLite
    C->>M: HTTP isteği
    M->>Ctl: Exception handler, status code pages, HTTPS, CORS
    Ctl->>S: DTO ile servis çağrısı
    S->>D: Durum değişikliği (metotlarla)
    S->>DB: IApplicationDbContext.SaveChangesAsync
    DB-->>S: Sonuç / exception
    S-->>Ctl: Sonuç DTO'su
    Ctl-->>C: 2xx JSON
    Note over M,C: Herhangi bir adımda exception → GlobalExceptionHandler → ProblemDetails (4xx/5xx)
```

## Hata modeli

Bütün hata cevapları RFC 9457 `ProblemDetails` biçimindedir ve sabit, İngilizce bir `code` alanı taşır. Blazor bu kodu Türkçe mesaja çevirir (Faz 5).

| Kaynak | Örnek | HTTP | `code` |
|---|---|---|---|
| `AppException` (`ErrorKind.Validation`) | Hatalı girdi | 400 | `validation_failed` |
| `[ApiController]` model doğrulaması | DataAnnotations ihlali | 400 | `validation_failed` (+ `errors`) |
| `AppException` (`ErrorKind.Unauthorized` / `Forbidden`) | | 401 / 403 | `unauthorized` / `forbidden` |
| `AppException` (`ErrorKind.NotFound`), bilinmeyen rota | Başkasına ait kaynak | 404 | `not_found` |
| `AppException` (`ErrorKind.Conflict`) | Koltuk alınmış | 409 | Özel kod (ör. `seat_unavailable`) |
| `DbUpdateConcurrencyException`, `SQLITE_BUSY/LOCKED` | Servisin yakalamadığı yarış | 409 | `concurrency_conflict` (güvenlik ağı) |
| `AppException` (`ErrorKind.BusinessRule`), `DomainException` | Kural ihlali | 422 | Özel kod (ör. `gender_rule_violation`) |
| `AppException` (`ErrorKind.PaymentDeclined`) | Ödeme reddi | 402 | Özel kod |
| `AppException` (`ErrorKind.ExternalServiceFailure`) | Ödeme sağlayıcısı hatası | 502 | Özel kod |
| Diğer her şey | Hata (bug) | 500 | `internal_error` (iç ayrıntı sızdırılmaz) |

- `ErrorKind` HTTP'den bağımsızdır. HTTP koduna çeviri yalnızca Api'deki `GlobalExceptionHandler` içinde yapılır, Application HTTP bilmez.
- `AppException.Extensions` içindeki ek veriler (ör. çakışan tarihler) ProblemDetails'e alan olarak eklenir.
- Planlanan bir iş kuralı ihlali ya da yarış hiçbir zaman 500 dönmez. 500 yalnızca gerçek bir hata (bug) anlamına gelir.

## Veri erişimi

- **Generic repository yok.** Servisler `IApplicationDbContext` kullanır (arayüz Application'da, `AppDbContext` Infrastructure'da). `DbContext` zaten bir repository ve unit of work'tür, üstüne sarmalayıcı koymak katman ekler ama değer katmaz.
- **Bilinçli ödün:** entity setleri (`DbSet<T>`) arayüze eklendiğinde (Faz 1'den itibaren) Application projesi `Microsoft.EntityFrameworkCore` paketine bağımlı olur. Bu yalnızca soyutlama katmanıdır, SQLite sağlayıcısı değildir. Planın 2 numaralı kuralının doğal sonucudur. Domain ise hiçbir pakete bağımlı olmaz.
- **Fluent API:** entity konfigürasyonu `Infrastructure/Persistence/Configurations` altında `IEntityTypeConfiguration<T>` sınıflarıyla yapılır. Domain'de EF attribute'ü bulunmaz.
- **Model geneli convention'lar** (`PersistenceConventions`): bunlar tek yerde tanımlandığı için yeni bir entity bu kuralları unutamaz.
  - Her `DateTime` UTC olarak saklanır ve `Kind=Utc` olarak okunur (`UtcDateTimeConverter`). UTC olmayan bir değer kaydedilmeye çalışılırsa exception fırlatılır.
  - Her `decimal` para (TRY) kabul edilir ve DB'de kuruş (`INTEGER`) olarak saklanır (`KurusConverter`). SQLite, EF Core'un `decimal` için kullandığı TEXT gösterimi üzerinde ORDER BY ve SUM çeviremez. Kuruşun altında kesir içeren tutar reddedilir, çünkü yuvarlama domain'in kararıdır.
- **SQLite ayarları:**
  - WAL journal modu başlangıçta bir kez ayarlanır (`DatabaseInitializer`). Bu ayar dosyada kalıcıdır ve okuyucuların yazıcıyı engellemesini önler.
  - Her bağlantıda `busy_timeout = 5000 ms` uygulanır (`SqlitePragmaInterceptor`). SQLite aynı anda tek yazıcıya izin verir, bu ayar sayesinde yarışı kaybeden yazıcı hemen "database is locked" almak yerine kilidi bekler.
- **Migration'lar** `Infrastructure/Persistence/Migrations` altındadır ve API açılışında otomatik uygulanır.

## Zaman

Sistem saati `IClock` arayüzüyle alınır (`SystemClock`, her zaman UTC). İade eşikleri, süpürücünün yaş hesabı ve "kalkış geçti mi?" kontrolleri testte sahte saatle doğrulanabilir. Arayüzde gösterim Europe/Istanbul saatiyle yapılır.

## Web istemcisi

- Standalone Blazor WebAssembly ve MudBlazor kullanılır. API adresi `wwwroot/appsettings.json` içindeki `Api:BaseUrl` ayarından okunur.
- API, CORS ile yalnızca `Cors:AllowedOrigins` listesindeki origin'lere açıktır. Geliştirmede bu liste `https://localhost:7090` ve `http://localhost:5090` adreslerini içerir.

## Test stratejisi

- **Birim testleri** (`BusTicket.UnitTests`): Domain ve Application, sunucu ve veritabanı olmadan test edilir.
- **Entegrasyon testleri** (`BusTicket.IntegrationTests`):
  - `WebApplicationFactory<Program>` ile gerçek HTTP hattı kullanılır.
  - Her test sınıfı geçici klasörde kendi SQLite **dosyasını** kullanır (`TempSqliteDatabase`).
  - In-memory SQLite kullanılmaz: in-memory veritabanı tek bağlantı üzerinde yaşadığı için kilitlenme ve yarış durumlarını gizler.
- **Test çalıştırıcı:** xUnit v3 ve Microsoft.Testing.Platform (`global.json` içindeki `test.runner` ayarı).
