# Mimari

BusTicket, Clean Architecture ile kurulmuş bir ASP.NET Core Web API ve ondan bağımsız bir Blazor WebAssembly istemcisinden oluşur. Bu belge katmanları, bağımlılık yönünü ve bu kararların nedenlerini anlatır. Ayrıntılı spesifikasyon `PLAN.md` içindedir.

## Katmanlar ve bağımlılık yönü

```mermaid
flowchart LR
    Web["BusTicket.Web<br/>(Blazor WASM)"] -. "HTTP" .-> Api
    Web --> Contracts["BusTicket.Contracts<br/>(HTTP sözleşmesi)"]
    Api["BusTicket.Api"] --> Application
    Api -. "yalnızca DI kaydı" .-> Infrastructure
    Infrastructure["BusTicket.Infrastructure"] --> Application
    Infrastructure --> Domain
    Application["BusTicket.Application"] --> Domain["BusTicket.Domain"]
    Application --> Contracts
```

Düz oklar "proje referansı" anlamına gelir ve hepsi içe, Domain'e ya da Contracts'a doğru bakar. Web ile Api arasında proje referansı yoktur, yalnızca HTTP vardır.

| Proje | Sorumluluk | Bağımlılıkları |
|---|---|---|
| `BusTicket.Domain` | Entity'ler, enum'lar, saf iş kuralları (`SeatSelectionPolicy`, durum geçişleri), `DomainException` | Yok (hiçbir paket yok) |
| `BusTicket.Contracts` | HTTP sözleşmesi: istek/cevap kayıtları (DataAnnotations ile), sözleşme enum'ları, `ErrorCodes`, `ContractLimits`, `PagedResult` | Yok (hiçbir paket yok) |
| `BusTicket.Application` | Use-case servisleri (`AuthService`, `BookingService` ...), dış dünyaya açılan arayüzler (`IApplicationDbContext`, `IClock`, `ICurrentUser`, `IIdentityService`, `IAccessTokenIssuer`, `IPaymentGateway` ...), hata modeli (`AppException`, `ErrorKind`), domain ↔ DTO eşlemesi | Domain, Contracts |
| `BusTicket.Infrastructure` | EF Core + SQLite (`AppDbContext`, migration'lar, convention'lar, firma izolasyonu filtresi), ASP.NET Core Identity adaptörü, JWT üretimi ve doğrulama ayarı, sahte ödeme, PDF bilet, audit interceptor, arka plan işleri | Application, Domain |
| `BusTicket.Api` | Controller'lar, middleware (güvenlik başlıkları, hata yönetimi, rate limit), yetki policy'leri, `ICurrentUser`'ın HTTP gerçeklemesi, CORS, Swagger, health | Application, Infrastructure (yalnızca DI) |
| `BusTicket.Web` | Blazor WebAssembly arayüzü (MudBlazor): oturum yönetimi, API istemcisi, yolcu sayfaları, firma ve platform panelleri | Contracts. API'ye yalnızca HTTP ile konuşur |
| `BusTicket.UnitTests` | Domain ve Application birim testleri | Domain, Application |
| `BusTicket.IntegrationTests` | Gerçek HTTP hattı ve gerçek SQLite dosyasıyla uçtan uca testler | Api, Infrastructure |
| `BusTicket.Web.Tests` | Web istemcisinin bileşen dışındaki mantığının birim testleri | Web, Domain (yalnızca koltuk düzeni editörünün çıktısını sunucunun `SeatLayout` kurallarıyla denetlemek için) |

### Neden bu yapı?

- **İş kuralları test edilebilir kalır.** Domain ve Application HTTP'den ve veritabanından habersizdir. Yan koltuk cinsiyet kuralı ya da iade oranı gibi kurallar saf C# olarak, sunucu ayağa kaldırılmadan test edilir.
- **Altyapı değiştirilebilir.** Application yalnızca arayüz tanımlar (`IClock`, `IApplicationDbContext`, ileride `IPaymentGateway`). Testte sahte saat ya da sahte ödeme kullanılabilir. SQLite ileride başka bir veritabanıyla değiştirilse iş kuralları etkilenmez.
- **Controller ince kalır.** Controller'ın işi yetki kontrolü, DTO alma, servisi çağırma ve sonucu HTTP'ye eşlemekle sınırlıdır. Kural controller'da olursa hem test edilemez hem de Blazor ile API arasında kopyalanır.
- **Web, API'den bağımsızdır.** Blazor istemcisinin API'ye, Application'a ya da Domain'e referansı yoktur. İki uygulama ayrı derlenir ve ayrı yayına alınır. İstemcideki yetki kontrolleri yalnızca kullanıcı deneyimi içindir, asıl kontrol her zaman sunucudadır.
- **Sözleşme tek yerde.** İstek/cevap tipleri, hata kodları ve girdi sınırları (`ContractLimits`) `BusTicket.Contracts` projesindedir. API bunları Application üzerinden, Web doğrudan kullanır. Böylece iki taraf aynı JSON'u ve aynı sınırları görür, bir alan değişirse iki taraf da derlenirken fark edilir. Contracts'ta iş kuralı ve paket bağımlılığı yoktur, istemciye sunucu kodu taşımaz.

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
    M->>Ctl: Güvenlik başlıkları, exception handler, status code pages, HTTPS, CORS, rate limit, JWT doğrulama, yetki
    Ctl->>S: DTO ile servis çağrısı
    S->>D: Durum değişikliği (metotlarla)
    S->>DB: IApplicationDbContext.SaveChangesAsync
    DB-->>S: Sonuç / exception
    S-->>Ctl: Sonuç DTO'su
    Ctl-->>C: 2xx JSON
    Note over M,C: Herhangi bir adımda exception → GlobalExceptionHandler → ProblemDetails (4xx/5xx)
```

## Hata modeli

Bütün hata cevapları RFC 9457 `ProblemDetails` biçimindedir ve sabit, İngilizce bir `code` alanı taşır. Kodlar `BusTicket.Contracts` içindeki `ErrorCodes` sınıfındadır. Blazor bu kodu `ErrorMessages` tablosuyla Türkçe mesaja çevirir. Bir test her kodun Türkçe karşılığı olduğunu denetler.

| Kaynak | Örnek | HTTP | `code` |
|---|---|---|---|
| `AppException` (`ErrorKind.Validation`) | Hatalı girdi | 400 | `validation_failed` |
| `[ApiController]` model doğrulaması | DataAnnotations ihlali | 400 | `validation_failed` (+ `errors`) |
| Token yok/geçersiz, rol uyuşmuyor | Kimlik doğrulama / yetki | 401 / 403 | `unauthorized` / `forbidden` |
| `AppException` (`ErrorKind.Unauthorized`) | Hatalı giriş, geçersiz refresh token | 401 | `invalid_credentials`, `invalid_refresh_token` |
| Rate limiter | Kimlik uçlarına çok sık istek | 429 | `rate_limited` (+ `Retry-After`) |
| `AppException` (`ErrorKind.NotFound`), bilinmeyen rota | Başkasına ait kaynak | 404 | `not_found` |
| `AppException` (`ErrorKind.Conflict`) | Koltuk alınmış | 409 | Özel kod (ör. `seat_unavailable`) |
| `DbUpdateConcurrencyException`, `SQLITE_BUSY/LOCKED`, unique index ihlali | Servisin yakalamadığı yarış | 409 | `concurrency_conflict` (güvenlik ağı) |
| `AppException` (`ErrorKind.BusinessRule`), `DomainException` | Kural ihlali | 422 | Özel kod (ör. `invalid_seat_layout`, `invalid_plate_number`). `DomainException.Details` içindeki ek veriler (ör. `errors` listesi) cevaba eklenir |
| `AppException` (`ErrorKind.PaymentDeclined`) | Ödeme reddi | 402 | Özel kod |
| `AppException` (`ErrorKind.ExternalServiceFailure`) | Ödeme sağlayıcısı hatası | 502 | Özel kod |
| Diğer her şey | Hata (bug) | 500 | `internal_error` (iç ayrıntı sızdırılmaz) |

- `ErrorKind` HTTP'den bağımsızdır. HTTP koduna çeviri yalnızca Api'deki `GlobalExceptionHandler` içinde yapılır, Application HTTP bilmez.
- `AppException.Extensions` içindeki ek veriler (ör. çakışan tarihler) ProblemDetails'e alan olarak eklenir.
- Planlanan bir iş kuralı ihlali ya da yarış hiçbir zaman 500 dönmez. 500 yalnızca gerçek bir hata (bug) anlamına gelir.

## Veri erişimi

- **Generic repository yok.** Servisler `IApplicationDbContext` kullanır (arayüz Application'da, `AppDbContext` Infrastructure'da). `DbContext` zaten bir repository ve unit of work'tür, üstüne sarmalayıcı koymak katman ekler ama değer katmaz.
- **Bilinçli ödün:** `IApplicationDbContext` entity setlerini (`DbSet<T>`) açtığı için Application projesi `Microsoft.EntityFrameworkCore` paketine bağımlıdır (Faz 1'den beri). Bu yalnızca soyutlama katmanıdır, SQLite sağlayıcısı değildir. Planın 2 numaralı kuralının doğal sonucudur. Application ayrıca DI, logging ve options soyutlama paketlerini kullanır. Domain ise hiçbir pakete bağımlı olmaz.
- **Fluent API:** entity konfigürasyonu `Infrastructure/Persistence/Configurations` altında `IEntityTypeConfiguration<T>` sınıflarıyla yapılır. Domain'de EF attribute'ü bulunmaz.
- **Model geneli convention'lar** (`PersistenceConventions`): bunlar tek yerde tanımlandığı için yeni bir entity bu kuralları unutamaz.
  - Her `DateTime` UTC olarak saklanır ve `Kind=Utc` olarak okunur (`UtcDateTimeConverter`). UTC olmayan bir değer kaydedilmeye çalışılırsa exception fırlatılır.
  - Her `decimal` para (TRY) kabul edilir ve DB'de kuruş (`INTEGER`) olarak saklanır (`KurusConverter`). SQLite, EF Core'un `decimal` için kullandığı TEXT gösterimi üzerinde ORDER BY ve SUM çeviremez. Kuruşun altında kesir içeren tutar reddedilir, çünkü yuvarlama domain'in kararıdır.
- **SQLite ayarları:**
  - WAL journal modu başlangıçta bir kez ayarlanır (`DatabaseInitializer`). Bu ayar dosyada kalıcıdır ve okuyucuların yazıcıyı engellemesini önler.
  - Her bağlantıda `busy_timeout = 5000 ms` uygulanır (`SqlitePragmaInterceptor`). SQLite aynı anda tek yazıcıya izin verir, bu ayar sayesinde yarışı kaybeden yazıcı hemen "database is locked" almak yerine kilidi bekler.
- **Migration'lar** `Infrastructure/Persistence/Migrations` altındadır ve API açılışında otomatik uygulanır.
- **Açılış sırası** (`InitializeDatabaseAsync`): `DatabaseInitializer` (WAL, migration'lar) → `IdentitySeeder` (roller, ilk PlatformAdmin) → `DemoDataSeeder`.
  - Demo verisi yalnızca Development ortamında, `Seed:Demo:Enabled` açıkken, `Seed:Demo:Password` tanımlıyken ve veritabanında firma ya da demo hesabı yokken yüklenir.
  - Veri `DemoCatalog` içinde domain fabrikalarıyla (`Company.Create`, `BusType.Create`, `Trip.Schedule`, `Booking.Start`/`Confirm` ...) üretilir. Böylece API'nin kurallarına uymayan demo verisi oluşamaz.
  - Hepsi tek transaction'da yazılır. HTTP isteği olmadığı için audit kayıtlarında yapan "Sistem" görünür.

## Kimlik doğrulama ve yetki

```mermaid
flowchart LR
    Ctl["AuthController (Api)"] --> Svc["AuthService (Application)"]
    Svc --> RT["RefreshToken (Domain)<br/>Issue / Rotate / Revoke"]
    Svc --> IIS["IIdentityService"]
    Svc --> IAT["IAccessTokenIssuer"]
    IIS -. gerçekleme .-> IS["IdentityService (Infrastructure)<br/>UserManager, SignInManager"]
    IAT -. gerçekleme .-> JWT["JwtAccessTokenIssuer (Infrastructure)<br/>HS256"]
    Svc --> DB["IApplicationDbContext.RefreshTokens"]
```

- **Identity Infrastructure'da kalır.** `ApplicationUser : IdentityUser<Guid>` aynı `AppDbContext` içindedir. Domain ve Application Identity tiplerini görmez, kullanıcıya `Guid` ile referans verir.
- **Kurallar Domain'de ve Application'da.**
  - Refresh token'ın durum geçişleri `RefreshToken` entity'sindedir.
  - Akışlar `AuthService`'tedir: kayıt, giriş, döndürme, tekrar kullanım tespiti, çıkış ve parola değişimi.
  - Infrastructure yalnızca adaptör sağlar.
- **Access token:** 15 dakikalık HS256 JWT. Claim'leri `sub`, `email`, `name`, `role`, `jti`, CompanyAdmin için ayrıca `company_id`. Issuer, audience, imza ve süre doğrulanır, saat kayması toleransı 30 sn. İmza anahtarı user-secrets ya da ortam değişkeninden gelir. Anahtar yoksa veya 32 bayttan kısaysa API açılmaz.
- **Refresh token:**
  - 32 rastgele bayttan üretilir. DB'de yalnızca SHA-256 hash'i saklanır. Ömrü 14 gün.
  - Her refresh'te döndürülür: eski token iptal edilir, yenisi aynı ailede (`FamilyId`) oluşturulur.
  - İptal edilmiş bir token tekrar gelirse ailenin tamamı tek bir `UPDATE` ile iptal edilir. Bu, token'ın çalındığı ya da tekrar oynatıldığı anlamına gelir.
  - `RevokedAtUtc` concurrency token'dır: aynı token'la eşzamanlı iki refresh'ten yalnızca biri kazanır.
- **Yetki:**
  - Rol bazlı policy'ler: `Passenger`, `CompanyAdmin` ve `PlatformAdmin`.
  - `CompanyAdmin` policy'si rol ve `company_id` claim'ine ek olarak her istekte DB'den kullanıcının ve firmasının aktif olduğunu kontrol eder (`ActiveCompanyAdminHandler`, tek bir `EXISTS` sorgusu). Böylece pasifleştirilen bir admin ya da kapatılan bir firma, elindeki access token'ın 15 dakikası dolmadan erişimini kaybeder.
  - Tüm controller'lar varsayılan olarak giriş ister (`MapControllers().RequireAuthorization()`). Anonim uçlar `[AllowAnonymous]` ile açıkça işaretlenir.
  - Rol uyuşmazlığı 403, token yokluğu 401 döner.
- **`ICurrentUser`:** Kullanıcı bilgisi (kimlik, rol, firma) yalnızca doğrulanmış token'dan okunur, firma kimliği asla istek gövdesinden alınmaz. Arka plan işlerinde tüm değerler boştur, bu "system" anlamına gelir.
- **Firma izolasyonu (güvenlik ağı):**
  - `ICompanyOwned` uygulayan her entity'ye `CompanyIsolation` adlı global query filter eklenir.
  - Filtre kapalı başlar: firması olmayan çağıran (yolcu, anonim, PlatformAdmin, arka plan işi) firma verisini boş görür.
  - Bu verilere erişmesi gereken sorgular filtreyi bilinçli olarak `IgnoreQueryFilters([CompanyIsolation.FilterName])` ile kapatır.
  - Asıl sahiplik kontrolü yine serviste yapılır.
- **Kötüye kullanıma karşı:**
  - 5 hatalı denemede hesap 10 dakika kilitlenir.
  - Kimlik uçlarında IP başına sabit pencereli rate limit vardır (varsayılan 60 sn'de 10 istek).
  - Giriş hatası her durumda aynıdır: e-posta bulunamasa, parola yanlış olsa, hesap kilitli ya da pasif olsa da `invalid_credentials` döner.
- **Güvenlik başlıkları:** Her API cevabında `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` ve `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` bulunur. Swagger UI CSP'den hariçtir. Token içeren cevaplar `Cache-Control: no-store` taşır.

## Firma ve filo

- **Sahiplik:**
  - Firma uçları (`/api/company/*`) firma kimliğini yalnızca token'dan alır (`ICurrentUser.RequireCompanyId()`).
  - Servis her sorguda `CompanyId` koşulunu açıkça yazar. Global `CompanyIsolation` filtresi de aynı koşulu ekler (çift kontrol).
  - Başka firmanın kaydı 403 değil 404 döner, kaydın varlığı sızdırılmaz.
- **Koltuk şablonu:**
  - Bir satır/sütun ızgarasıdır, koridor boş bir sütundur.
  - Kurallar saf bir fonksiyonda (`SeatLayout.Validate`) toplanır: tekrar eden numara ya da konum yok, komşuluk simetrik, komşular aynı satırda bitişik sütunda.
  - Fonksiyon bütün hataları tek seferde listeler (`422 invalid_seat_layout` + `errors`).
  - Şablon güncellemesi bütün koltuk listesini değiştirir. Seferler (Faz 3) koltukları kopyaladığı için eski seferler etkilenmez.
- **Benzersizlik:**
  - Firma adı ve firma içinde otobüs tipi adı, Türkçe büyük harfe çevrilmiş `NormalizedName` sütunu üzerinden büyük/küçük harf duyarsız tekildir ("kamil koç" = "KAMİL KOÇ").
  - Plaka normalize edilir (`34ABC123`) ve tüm sistemde tekildir. Bu kontrol firma filtresini bilinçli olarak kapatır.
  - Servis önce sorguyla kontrol edip özel bir kod döner (`company_name_taken`, `plate_number_taken` ...). Eşzamanlı bir yarışta DB'nin unique index'i patlarsa `409 concurrency_conflict` döner, 500 değil.
- **Pasif firma:** Firma kapanır.
  - Admin'leri giriş ve refresh yapamaz, firma pasifleştirildiği anda oturumları iptal edilir ve firma uçları 403 döner.
  - Faz 3-4'te seferleri aramada görünmeyecek ve satılmayacak. Satılmış biletler geçerli kalır.
  - Firmalar silinmez.

## Seferler, arama ve koltuk haritası

```mermaid
flowchart LR
    Req["POST /api/company/trips/bulk"] --> Gen["TripSchedule.Generate<br/>(saf: günler, 90 gün, geçmiş, İstanbul→UTC)"]
    Gen --> Sch["Trip.Schedule ×N<br/>(otobüs aktif mi, şehir, fiyat, koltuk kopyası)"]
    Sch --> Tx["BEGIN IMMEDIATE"]
    Tx --> Conf["TripSchedule.FindConflicts<br/>(DB'deki + istekteki seferler)"]
    Conf -->|çakışma yok| Ins["INSERT Trips + TripSeats<br/>COMMIT → 201"]
    Conf -->|çakışma var| Rb["ROLLBACK → 409 + tarihler"]
```

- **Snapshot:** Sefer oluşturulurken otobüs tipinin şablonu seferin kendi koltuk envanterine (`TripSeat`) kopyalanır. Şablon sonradan değişse eski seferler etkilenmez. Faz 4'teki satın almada "koltuk boş mu?" sorusu tek bir satırın güncellenmesine iner.
- **Zaman:** CompanyAdmin kalkışı İstanbul tarihi ve saatiyle girer, DB'ye UTC yazılır, API UTC döner, arayüz İstanbul saatine çevirir.
  - Dönüşüm `TurkeyTime` ile yapılır. Takvim kuralları saat dilimini parametre olarak alır, bu sayede yaz saati olan bir bölgeyle de (Europe/Berlin) test edilir.
  - Aramadaki `date` bir İstanbul günüdür ve UTC'de `[gün 00:00 − 3 sa, ertesi gün 00:00 − 3 sa)` aralığına karşılık gelir.
- **Çakışma ve atomiklik:**
  - Aynı otobüsün `Scheduled` seferleri yarı açık aralıklarla `[kalkış, varış)` karşılaştırılır. Arka arkaya seferler (biri varınca diğeri kalkar) serbesttir.
  - Kontrol ve ekleme tek bir `BEGIN IMMEDIATE` transaction'ında yapılır. Yazma kilidi baştan alındığı için aynı otobüse eşzamanlı istekler sırayla çalışır, çakışan sefer yazılamaz.
  - Çakışma varsa hiçbir sefer oluşmaz.
- **Düzenleme ve silme:** Hiç koltuğu alınmamış (Pending/Sold olmayan) bir sefer düzenlenebilir ve silinebilir, düzenlemede koltuklar yeniden kopyalanır. İlk satıştan sonra tek yol iptaldir (Faz 6). Bu kontrol de yazma kilidi altında yapılır.
- **Anonim arama ve koltuk haritası:**
  - Firma izolasyon filtresini bilinçli olarak kapatırlar (anonim çağıranın firması yoktur).
  - Koltuk haritası boş her koltuk için `restrictedToGender` döner: yan koltuk doluysa bu koltuğa oturabilecek tek cinsiyet. Değeri satın almadaki kuralla aynı domain politikası (`SeatSelectionPolicy.RequiredGender`) hesaplar. İstemci kuralı yeniden yazmaz, yalnızca çizer.
  - Yalnızca aktif firmaların, kalkışı gelecekte olan `Scheduled` seferlerini gösterirler. Diğer seferlerin koltuk haritası 404 döner.
  - Koltuk haritasında kişisel veri yoktur. Pending ve Sold koltuklar dışarıya aynı göründüğü için (`Unavailable`), ödeme süreci de dışarı sızmaz. Dolu koltukta yalnızca cinsiyet görünür, çünkü yan koltuk kuralı için gereklidir.
- **İndirim (Faz 11):** Seferin isteğe bağlı indirimsiz fiyatı (`ListPrice`) yalnızca gösterim içindir. Satış fiyatından yüksek olmalıdır: DTO doğrulaması `400`, domain `422 invalid_list_price`, DB'de kontrol kısıtı. Bilet, iade ve audit tutarı her zaman `Price`'tır, satın alma ve iade kodu indirimi bilmez.
- **Haftalık rotalar ve fiyat listesi (Faz 11):** `GET /api/trips/routes` bir kalkışın, `GET /api/trips/offers` bir rotanın bu haftaki (bugün ve sonraki altı İstanbul günü) seferlerini özetler. İkisi de aramanın `BookableTrips` kuralını kullanır, üstüne en az bir boş koltuk şartı koyar ve gün şeridi gibi bellekte gruplar: varışa göre ya da firmaya göre. Her grubun fiyatı, indirimsiz fiyatı ve günü en ucuz seferinkidir.
- **Satıştaki rotalar (Faz 12):** `GET /api/trips/connections` aramanın `BookableTrips` kuralına uyan bütün seferlerin farklı kalkış–varış çiftlerini SQL'de `DISTINCT` ile alır ve kalkışa göre gruplar. Gün sınırı ve boş koltuk şartı yoktur, çünkü arama da dolu seferleri gösterir. Listedeki her rota en az bir günde aramada sefer verir.
- **JSON:** Enum'lar ad olarak yazılır ve okunur (`"Scheduled"`, `"Female"`, `"Monday"`). DB'de de ad olarak saklanırlar.

## Satın alma (§6)

```mermaid
sequenceDiagram
    participant C as Yolcu
    participant S as BookingService
    participant D as Domain (saf)
    participant DB as SQLite
    participant G as Ödeme (sahte)
    C->>S: POST /api/bookings (Idempotency-Key)
    S->>DB: aynı anahtarla booking var mı? (varsa ilk sonuç)
    S->>D: SeatSelectionPolicy (boş mu, yan koltuk cinsiyeti)
    S->>D: SeatClaims.Claim (Pending + komşuya Touch)
    S->>DB: TX-1: Booking(PendingPayment) + koltuklar, WHERE Version = eski
    S->>G: ChargeAsync (transaction dışında, 30 sn zaman aşımı)
    alt ödeme başarılı
        S->>DB: TX-2 (BEGIN IMMEDIATE): booking hâlâ Pending, sefer satışta mı?
        S->>DB: evet → biletler, PNR, Sold, Payment(Succeeded) → 201
        S->>G: hayır → Payment(Succeeded) + Refund(Compensation %100) → 409
    else red / hata
        S->>DB: Payment(Declined|Failed), Booking Failed, koltuklar Available → 402 / 502
    end
```

- **Neden claim → öde → onayla:**
  - Ödemeyi DB transaction'ı içinde yapmak SQLite'ın tek yazıcısını saniyelerce kilitler.
  - Önce ödeyip sonra koltuk almak, çakışmada parayı çekilmiş bırakır.
  - `Pending` kullanıcıya görünen bir "tutma" değildir. Yalnızca ödeme çağrısı süresince vardır ve dışarıya `Unavailable` görünür.
- **Çift satış:** `TripSeat.Version` concurrency token'dır, her durum geçişi `Version++` yapar. Aynı koltuğu iki istek okursa ikinci kayıt `WHERE Version = eski` koşulunu tutturamaz ve `409 seat_unavailable` döner. Çok koltuklu istek tek `SaveChanges` olduğu için ya hepsi alınır ya hiçbiri.
- **Write skew:**
  - Sorun: farklı cinsiyetten iki yolcu yan yana koltukları aynı anda alırsa ikisi de "komşu boş" görür. İki ayrı satır güncellendiği için Version tek başına bunu yakalamaz.
  - Çözüm: claim, istekte olmayan komşu koltuğa `Touch()` uygular (yalnızca `Version++`). Komşudaki eşzamanlı değişiklik böylece çakışma üretir.
- **TX-2 koruması:**
  - Onay adımı yazma kilidi altında booking'i ve seferi yeniden okur.
  - Süpürücü booking'i süresi dolmuş sayıp kapatmışsa, sefer satıştan çıkmışsa (kalkmış, iptal edilmiş, firma kapanmış) ya da booking'in koltukları kaybolmuşsa: başarılı ödeme kaydedilir, tamamı tazminat olarak iade edilir ve `409 booking_expired` ya da `409 trip_unavailable` döner.
- **Süpürücü:** `BookingSweeperService` (`BackgroundService`) 30 sn'de bir, 2 dakikadan eski `PendingPayment` booking'leri `Failed` yapar ve koltuklarını serbest bırakır. Her booking ayrı transaction'da işlenir. Ödeme zaman aşımı (30 sn) bu eşikten kısa olmak zorundadır, açılışta doğrulanır.
- **Idempotency:**
  - `(UserId, Idempotency-Key)` unique. İstek özeti: sefer + yolcular (koltuk, cinsiyet, ad), SHA-256. Ödeme token'ı özete girmez.
  - Aynı anahtar + aynı istek: ilk sonuç aynen döner (`Idempotent-Replayed: true`).
  - Aynı anahtar + farklı istek: `422 idempotency_key_reuse`. İlk istek sürüyorsa: `409 request_in_progress`.
  - Başarısız booking aynı hatayı tekrar döndürür. Yeniden denemek için yeni anahtar gerekir.
- **İstemci bağlantıyı koparırsa:** TX-1'den sonra isteğin iptali dikkate alınmaz. Ödeme ve onay tamamlanır, koltuk `Pending`'de asılı kalmaz.
- **DB düzeyinde ikinci güvenlik ağı:** `Tickets` tablosunda `Status = 'Active'` filtreli unique index var, aynı koltuğa ikinci aktif bilet yazılamaz.

## İptal ve iade (§5.3, §5.4)

```mermaid
sequenceDiagram
    participant C as Yolcu
    participant S as TicketService
    participant D as Domain (saf)
    participant DB as SQLite
    participant G as Ödeme (sahte)
    C->>S: GET /api/tickets/{id}/refund-quote
    S->>D: RefundPolicy.RateFor + Amount (hiçbir şey yazılmaz)
    C->>S: POST /api/tickets/{id}/cancel
    S->>DB: BEGIN IMMEDIATE: bileti yeniden oku, kuralları yeniden denetle
    S->>D: Ticket.CancelByPassenger, TripSeat.Vacate, Refund.ForTicket
    S->>DB: bilet iptal + koltuk Available + Refund(Pending), tek commit
    S->>G: RefundAsync (transaction dışında)
    S->>DB: Refund Succeeded | Failed → 200
```

- **Oran sunucuda:** İade tablosu `RefundPolicy:Tiers` ayarından gelir ve domain'deki `RefundPolicy` ile hesaplanır. İstemci eşikleri bilmez. Onay penceresi `refund-quote` ucunun cevabını gösterir, böylece kural tek yerdedir.
- **İki aşamalı iade:** Satın almadaki gibi ödeme sağlayıcısı transaction içinde beklenmez. İptal, koltuğun boşalması ve "iade borcu" (`Refund(Pending)`) tek commit'te yazılır. Sağlayıcı çağrısı ve sonucun yazılması `RefundExecutor` ile sonra yapılır. Satın almadaki tazminat iadesi de aynı sınıfı kullanır.
- **Eşzamanlılık:**
  - Bilet iptali ve sefer iptali `BEGIN IMMEDIATE` ile başlar. Aynı biletin iki iptali ya da yolcu iptaliyle sefer iptalinin çakışması sıraya girer. İkinci işlem kilidi bekler, bileti iptal edilmiş görür ve `409 ticket_not_active` alır.
  - Kilit olmasa bile koltuğun `Version` belirteci ikinci boşaltmayı reddeder. `Refunds.TicketId` üzerindeki unique index de bir bilete ikinci iadenin yazılmasını engeller.
- **Sefer iptali:** `TripCancellationService` sefer ve seferin bütün geçerli biletlerini tek transaction'da iptal eder ve her bilet için %100 `Refund(TripCancellation)` yazar. Sefer `Cancelled` olduğu için aramadan ve satıştan çıkar. Ödemesi o sırada süren bir satın alma TX-2'de seferi satışta bulamaz ve ödemesi tazminatla iade edilir (yukarıdaki satın alma akışı).
- **PDF ve QR:** `ITicketPdfGenerator` Application'da, QuestPDF uygulaması (`QuestPdfTicketGenerator`) Infrastructure'dadır. QR içeriği `BUSTICKET;PNR=…;TICKET=…;SEAT=…` biçimindedir, kişisel veri taşımaz. PDF yalnızca geçerli bilet için üretilir ve önbelleğe alınmaz (`Cache-Control: no-store`).

## Audit log (§9)

```mermaid
sequenceDiagram
    participant S as Servis (Application)
    participant I as AuditSaveChangesInterceptor
    participant P as AuditPolicy
    participant R as AuditCompanyResolver
    participant DB as SQLite
    S->>I: SaveChangesAsync
    I->>I: DetectChanges, AuditLog değişiyor/siliniyor mu? → istisna
    I->>P: Collect(entries): izin listesindeki özellikler, koltuk düzeni ve rol tek kayda katlanır
    I->>R: ResolveAsync: kaydın firması (sefer → rezervasyon → ödeme zinciri dahil)
    I->>DB: AuditLog satırları, değişiklikle aynı SaveChanges ve transaction
```

- **Yazma:** Servisler audit çağırmaz. `AuditSaveChangesInterceptor` her `SaveChanges`'te değişen entity'lere bakar, `AuditPolicy` neyin yazılacağını, `AuditCompanyResolver` kaydın hangi firmaya ait olduğunu belirler. Kayıt değişiklikle aynı transaction'dadır: biri geri alınırsa ikisi de alınır.
- **Kapsam ve gizlilik:**
  - Company, BusType, Bus, Trip, Booking, Ticket, Refund ve kullanıcı (rol, firma, aktiflik) yazılır.
  - Her entity için yazılacak özellikler bir izin listesidir. Listede olmayan alan, örneğin ileride eklenen bir alan, kayda girmez.
  - Kişisel veri (yolcu adı, e-posta, ad soyad) ve gizli bilgi (parola hash'i, security stamp, token hash'leri) listede yoktur.
- **Firma:** Kayıt, verinin ait olduğu firmaya yazılır. Yolcunun satın alması, iptali ve iadesi seferin firmasında görünür. Yolcu hesabının kayıtları hiçbir firmaya ait değildir.
- **İşlemi yapan:** `ICurrentUser.UserId` ve IP adresi. İstek dışında (arka plan işi, açılış) `UserId` ve IP boştur, kayıt "sistem" olarak görünür.
- **Güvenlik olayları:** Hesap kilitlenmesi (`IdentityService`) ve refresh token'ın yeniden kullanılması (`AuthService`) entity değişikliği değildir. Bunları `ISecurityAuditLog` ile, olayı tespit eden servis yazar.
- **Ekleme-only:** Güncelleme ya da silme ucu yok. Interceptor bir `AuditLog`'un değiştirilmesini reddeder. SQLite tetikleyicileri (`TR_AuditLogs_NoUpdate`, `TR_AuditLogs_NoDelete`) ham SQL'i de durdurur.
- **Okuma:** `AuditLogService`.
  - Firma yöneticisi yalnızca token'daki firmanın kayıtlarını görür. Platform yöneticisi hepsini görür.
  - Okunur adlar (firma/tip adı, plaka, güzergâh, PNR, yönetici e-postası) kayıtta değil, okurken o anki veriden bulunur.
  - Kimin adının ve kimliğinin gösterileceğine `AuditViewer` karar verir. IP yalnızca platform yöneticisine gider.
  - Türkçe metin istemcide üretilir (`Management/AuditText`).

## Zaman

Sistem saati `IClock` arayüzüyle alınır (`SystemClock`, her zaman UTC). İade eşikleri, süpürücünün yaş hesabı ve "kalkış geçti mi?" kontrolleri testte sahte saatle doğrulanabilir. Arayüzde gösterim Europe/Istanbul saatiyle yapılır.

## Web istemcisi

```mermaid
flowchart LR
    Page["Sayfa (Trip.razor ...)"] --> Api["BusTicketApi"]
    Api --> H["AuthMessageHandler<br/>Bearer, 401 → yenile → bir kez tekrar"]
    H --> SM["SessionManager<br/>access token bellekte"]
    SM --> L["SemaphoreSlim (sekme içi)<br/>Web Locks (sekmeler arası)"]
    L --> LS["localStorage<br/>busticket.refreshToken"]
    SM --> AA["AuthApi → /api/auth/*"]
    SM -- "Changed" --> SP["JwtAuthenticationStateProvider<br/>AuthorizeView, [Authorize]"]
```

- **Yapı:** Standalone Blazor WebAssembly ve MudBlazor. Bileşenler ince tutulur, test edilecek mantık düz sınıflardadır: `Auth/` (oturum), `Api/` (HTTP istemcisi, hata eşleme), `Purchase/` (koltuk seçimi, idempotency anahtarı), `Tickets/` (iptal ve PDF düğmelerinin kuralları, iptal metinleri), `Management/` (koltuk düzeni editörü, sefer ve yönetim formları, işlem kayıtlarının Türkçe metni), `Ui/` (biçimlendirme, şehir arama, dosya kaydetme).
- **Paneller:** Firma paneli (`Pages/CompanyPanel`, `/firma/...`) ve platform paneli (`Pages/PlatformPanel`, `/yonetim/...`) `[Authorize(Roles = …)]` ile korunur, menü `AuthorizeView` ile rolüne göre görünür. Bunlar yalnızca arayüz içindir: firmayı token'dan sunucu alır, başka firmanın kaydı `404`, yanlış rol `403` döner.
  - Koltuk düzeni editörü (`SeatLayoutEditor`) ızgaranın durumunu tutar. Yan koltuk kuralı, 80 koltuk sınırı gibi kurallar sunucuyla aynıdır. Kaydedilen düzeni sunucu yine de `SeatLayout` ile yeniden doğrular.
  - Düğmelerin görünürlüğü sunucu kurallarını izler: satılmamış sefer düzenlenir ya da silinir, satılmış sefer yalnızca iptal edilir. Sunucunun kararı yine de esastır, reddedilirse Türkçe hata gösterilir ve liste tazelenir.
- **Oturum (§7):**
  - Access token yalnızca bellekte tutulur. Refresh token, sayfa yenilendiğinde oturum sürsün diye localStorage'da (`busticket.refreshToken`) saklanır.
  - Uygulama açılınca kayıtlı refresh token'la sessizce oturum açılır. Access token'ın bitmesine 30 sn kala, istek gönderilmeden önce yenilenir.
  - Refresh token tek kullanımlıktır ve yeniden kullanımı bütün aileyi iptal eder. Bu yüzden yenileme tek uçuştur: sekme içinde `SemaphoreSlim`, sekmeler arasında Web Locks (`navigator.locks`). Refresh token kilidin içinde okunur ve yazılır, böylece başka sekmenin az önce döndürdüğü token kullanılır.
  - `401` alan istek için token bir kez yenilenir ve istek aynı gövde ve başlıklarla (`Idempotency-Key` dahil) bir kez tekrar gönderilir.
- **Yetki:** `JwtAuthenticationStateProvider` JWT yükünü imza doğrulamadan okur (rol, ad, firma). Bu yalnızca menüyü ve yönlendirmeyi belirler, asıl kontrol sunucudadır.
- **Satın alma:** `PurchaseAttempt` Idempotency-Key'i yönetir. Sonuç belirsizse (ağ hatası, zaman aşımı, `5xx`, `409 request_in_progress`) tekrar deneme aynı anahtarla gider ve sunucu ilk sonucu döner. Kesin cevaptan sonra ya da istek değişince yeni anahtar üretilir.
- **Dar ekran:** 600 pikselin altında `stack-on-mobile` sınıflı tablolar her satırı bir kart olarak gösterir. Başlıklar hücrelerin `data-label` özelliğinden CSS ile yazılır. Üst çubuk düğmelerinde yalnızca simge görünür, metin erişilebilir ad olarak kalır. Bu yalnızca CSS'tir (`wwwroot/css/app.css`), bileşen mantığı değişmez.
- **Görünüm ve hareket (Faz 9):**
  - **Tema:** Varsayılan aydınlık (sabah: lagün mavisi, beyaz, pembe), isteğe bağlı karanlık (gece: siyah, koyu mor, altın).
    - Renkler `wwwroot/css/app.css` içindeki değişkenlerdir. Karanlık tema yalnızca bu değişkenleri `html[data-theme="dark"]` altında yeniden tanımlar.
    - `MainLayout`'taki iki MudBlazor paleti (`PaletteLight`, `PaletteDark`) aynı değerleri kullanır.
  - **Tema seçimi:**
    - `wwwroot/js/theme.js` `<head>` içinde, Blazor'dan önce çalışır. Kayıtlı temayı (`localStorage` `busticket.theme`) ilk boyamadan önce uygular. Böylece karanlık temada bir an beyaz ekran görünmez.
    - `Ui/ThemePreference.cs` içindeki `BrowserThemeStore` aynı betiği `IJSInProcessRuntime` ile eşzamanlı çağırır. `MainLayout`'un ilk çizimi doğru temayla yapılır.
    - Betik yüklenemezse uygulama aydınlık temada çalışmaya devam eder.
  - **Renkler:** Marka rengi kontrollerin rengidir: sabahta lagün mavisi, gecede lila. Vurgu rengi yalnızca yolcunun ana eylemlerinde (Sefer ara, Koltuk seç, Satın al) ve gün şeridindeki en düşük fiyatlardadır: sabahta pembe (koyu yazıyla), gecede altın.
  - **Hareket az ve işlevseldir:**
    - Basılan düğme küçülür. Menü ve pencere 150–200 ms'de açılır. Yolcu sayfaları bir kez solarak gelir. Seçilen koltuk yerine oturur. Ödeme sonrası başarı şeridi belirir.
    - Panellerde (`/firma`, `/yonetim`) hareket daha kısa ve sadedir (Faz 16). `PanelNav`'ın vurgusu, sekmelerin aktif renkli bir kopyasının `clip-path` ile kırpılmasıdır ve önceki sayfanın sekmesinden kayar. Faz 17'den beri vurgu, sekme çubuğunun alt çizgisine oturan bir alt çizgidir. Bunun için `Layout/PanelTabMemory` önceki sekmeyi hatırlar, `wwwroot/js/panel.js` ölçer ve taşır. İçerik 260 ms'de, tablo satırları 25 ms arayla gelir.
    - Yalnızca `transform` ve `opacity` (panel vurgusunda ve doluluk çubuğunda `clip-path`) canlandırılır. `prefers-reduced-motion: reduce` açıkken yalnızca solma kalır.
  - **Çizgili düzen (Faz 17):** İçerik kartlara değil doğrudan sayfaya oturur. Bölümleri birbirine değen çizgiler kurar, yalnızca CSS ile (`wwwroot/css/app.css`) ve birkaç sınıf adıyla:
    - Bir blok kalın bir çizgiyle (`--line-strong`) başlar, satırlar ince çizgiyle (`--line`) ayrılır. Tablolar (`.mud-simple-table`) çerçevesiz, üstte ve altta kalın çizgilidir.
    - Yan yana sütunlar `MudGrid Spacing="0" Class="split"` ile kurulur. Aralarındaki dikey çizgi üstteki çizgiye değer. `split--ruled` sütunların üstüne tek bir kalın çizgi çeker; sütunun kendi ilk çizgisi (formun, tablonun) ona yol verir. `split--stacked` sütunları geniş ekranda da alt alta tutar (yatay dönen otobüsün koltuk haritası).
    - Panellerde `MudPaper` kutu değildir, üst çizgili bir bölümdür. Düzenlenen formun üstündeki çizgi parçası marka rengine döner.
    - Sırayla olan şeyler bir hatta dizilir: firma özetinde kalkışlar (gün başına halka, sefer başına nokta) ve son işlemler, ana sayfada adımlar ve rotalar, gün şeridinde günler. Çizgi parça parça (her başlık, her satır) çizilir; parçalar uç uca gelir.
    - Kart olarak gerçek nesneler kalır: e-bilet, bilet listesi, fırsat kuponları, rota önerileri, arama kutusu, harita, `AuthShell`'in film çerçevesi, menüler ve pencereler.
  - **Görsel bileşenler:** `RouteLine` (kalkış ve varış saatleri, süre), `CompanyTag` (firma rozeti), `BusFront` (koltuk planının üstünde direksiyon ve yön), `AuthShell` (giriş, kayıt ve parola sayfalarının ortak çerçevesi).
  - **Firma rozeti:** Harfleri ve rengi firma adından türetilir (`Ui/CompanyMark`, FNV-1a). Hiçbir şey saklanmadan her sayfada aynı görünür.
  - **Hero (3. tur):** `Pages/Home.razor` bütün pencereyi kaplayan bir `section.intro`'dur, sayfa kabından taşarak kenardan kenara uzanır. Arkasında `Components/HeroScene.razor` içinde iki sessiz, döngüdeki video vardır (`wwwroot/media/hero-day.mp4` ve `hero-night.mp4`, 1280×720, Pexels). `wwwroot/js/intro.js` yalnızca açık temanın videosunu indirip oynatır, `html[data-theme]` değişince ötekine geçer (CSS 900 ms'de birbirine soldurur), hero ekran dışındayken durdurur. "Hareketi azalt" ya da veri tasarrufu açıksa video yüklenmez, `.scene`'in CSS arka planındaki durağan kare kalır. Renk katmanları (`.scene__grade--day`/`--night`) videoyu temaya boyar ve yazıyı okunur tutar. Yazılar `--i` sırasıyla 110 ms arayla gelir. **Sefer ara** bağlantısı `#sefer-ara` bölümüne kaydırır.
  - **Üst çubuk (4. tur):** Her sayfada yarı saydam, bulanık bir camdır (`backdrop-filter`). Ana sayfada sayfa en üstteyken şeffaftır ve hero pencerenin en üstünden başlar, çubuğun arkasında devam eder. `wwwroot/js/appbar.js` (`<head>`'de sıradan bir betik) sayfa en üstteyken `html[data-at-top]` yazar. Betik yoksa çubuk camda kalır.
  - **Fontlar:** CSP `font-src` web fontuna izin vermediği için sistem fontları (Segoe UI Variable) kullanılır.
- **Sefer tarihleri (Faz 10):**
  - Faz 10'da `SearchForm`'da tarih alanı yoktu. Faz 12'de tarih alanı, Bugün/Yarın ve **Sefer ara** geri geldi, şerit kaldı (aşağıda). İki şehir seçilince `TripDateStrip`, `GET /api/trips/dates` ile önümüzdeki 30 günün seferi olan günlerini yükler. Her gün bir bağlantıdır (`seferler?kalkis=…&varis=…&tarih=…`).
  - Kartın metni (gün adı, "Bugün"/"Yarın", sefer sayısı, en düşük fiyat, ekran okuyucu adı) `Ui/TripDateCard` içinde, test edilebilir düz bir sınıftadır.
  - Şeridin sonundaki **Sonraki 30 gün** kartı aralığı 30 gün uzatır, en çok 360 güne kadar. Aralık hesabı ve isteklerin API'nin kabul ettiği 60 günlük parçalara bölünmesi `Ui/TripDateWindow` içindedir. Adres elle daha ileri bir güne açılırsa şerit o günü kapsayacak kadar uzar.
  - Şerit tek satırdır ve yana kayar. `wwwroot/js/dates.js` (ilk kullanımda modül olarak yüklenir) seçili günü ortalar, yeni eklenen ilk günü gösterip odağı ona verir, ok düğmelerini kaydırma konumuna göre gizler ve ok tuşlarıyla kartlar arasında gezdirir. Ok düğmeleri her cihazda görünür. Betik yüklenemezse şerit yine kaydırılır.
  - Rota hızla değişirse yalnızca son isteğin cevabı gösterilir.
  - Sunucu günleri İstanbul takvimine göre bellekte gruplar, çünkü UTC zamanın Türkiye günü saat dilimi kurallarına bağlıdır ve SQLite bunları bilmez. Aramayla aynı "satışta" kuralı (`BookableTrips`) kullanılır, böylece şeritteki her gün aramada aynı sayıda sefer verir.
- **Türkiye haritası (Faz 11):**
  - `Pages/Home.razor` kalkış ve varışı (`Ui/RoutePick`) tutar ve hem `SearchForm`'a hem `RouteExplorer`'a verir. İkisi de değişikliği `RouteChanged` ile bildirir. Haritada ile tıklamak alanları, alanları değiştirmek haritayı değiştirir. Bir tıklamanın seçime etkisini `Ui/MapClick` belirler: ilk il kalkış, sonraki varış olur; seçili varışa yeniden tıklamak bütün rotalara döner, kalkışa (ilin ya da etiketin) yeniden tıklamak seçimi tamamen kaldırır.
  - Harita verisi `wwwroot/data/turkey.json`'dır: Natural Earth'ten `tools/TurkeyMap/build-turkey-map.cs` ile üretilmiş, 81 ilin sadeleştirilmiş, düz haritaya izdüşürülmüş sınırları (67 KiB, il kimliği plaka kodu). `Map/TurkeyMapSource` onu bir kez indirir.
  - 3B görünüm C#'ta hesaplanır: `Map/TiltedProjection` düz haritayı 50° eğik bir kameradan görülmüş gibi çevirir, `Map/MapScene` illerin SVG yollarını ve yayların 3B parabollerini bir kez üretir. CSS dönüşümü kullanılmaz, böylece yazılar keskin kalır ve tıklamalar kaymaz. Levhanın kalınlığı ülke dış hattının aşağı kaydırılmış kopyalarıdır.
  - `Map/RouteMapView` seçime göre illerin durumunu, yayları ve etiketleri belirler. `Map/PinLayout` etiketleri öncelik sırasıyla, ortada, sağda ya da solda bayrak olarak ve gerekirse daha uzun sapla, çakışmadan yerleştirir. Etiketler SVG'nin üstüne yerleştirilmiş HTML'dir, her genişlikte aynı boyda okunur.
  - `Components/TurkeyMap.razor` yalnızca çizer. `Components/RouteExplorer.razor` haftalık rotaları ve fiyat listesini yükler, eski cevapları yok sayar ve haritanın altındaki listeyi çizer. Harita ekran okuyucudan gizlidir, liste onun erişilebilir karşılığıdır.
- **Arama kutusu (Faz 12):**
  - `Components/SearchForm.razor`: Nereden, ⇄, Nereye, `TripDayPicker` ve **Sefer ara**. Geniş ekranda tek satır, 1200 pikselin altında tarih ve düğme ikinci satıra iner, telefonda tarih tam satır, altında Bugün/Yarın ile Sefer ara yan yana durur.
  - İl listeleri: `Api/RouteNetworkCache` `GET /api/trips/connections` cevabını 5 dakika tutar (firma bu arada sefer ekleyip iptal edebilir), hata cevabını tutmaz. `Ui/RouteNetwork` hangi illerin listelenebileceğini söyler: diğer alan boşken seferi olan kalkış ya da varış illeri, doluyken yalnızca ona bağlı iller. Liste boşsa nedenini yazar ("Van'a satışta sefer yok."). Rotalar yüklenemezse listeler boş kalır ve "Seferi olan iller yüklenemedi…" yazar, seferi olmayan bir il hiçbir durumda listelenmez. Liste her açılışta illeri yeniden sorar; açık kalan bir liste, öbür alanın ili değişince (harita, ⇄ ya da öbür liste) `OnAfterRenderAsync`'de `OpenMenuAsync` ile yenilenir. Bu yalnızca arayüz kolaylığıdır, sunucu her aramayı yine kendi kuralıyla yapar.
  - `Components/TripDayPicker.razor`: MudBlazor tarih seçicisi (takvim açılır kutuda) ile Bugün/Yarın düğmeleri (`aria-pressed`). İki şehir seçiliyse takvim gösterdiği ayın günlerini `GET /api/trips/dates` ile ister (ay başına bir istek, en çok 31 gün) ve seferi olan günlere nokta koyar (`AdditionalDateClassesFunc`). Ay aralığı, varsayılan gün ve işaret sınıfı `Ui/SearchDate` içindedir. Takvim bugünden gün şeridinin ulaştığı 360. güne kadardır.
  - Seçili gün gün şeridinde de işaretlenir. **Sefer ara** `seferler?kalkis=…&varis=…&tarih=…` adresine gider. Şehir eksikse alan kırmızı olur ve bir uyarı çıkar.
  - `Ui/TurkishMudLocalizer` MudBlazor'ın kendi düğmelerinin ekran okuyucu adlarını Türkçeleştirir: alanın × düğmesi "Temizle", takvimin okları "Önceki ay"/"Sonraki ay", tarih alanının simgesi "Takvimi aç".
- **Hata metni:** `ErrorMessages` sabit hata kodunu Türkçe metne çevirir. Cevaptaki `seatNumbers` ("Koltuk: 3, 5") ve `conflictingDates`/`pastDates` ("Tarih: …", en çok 10 gün) metnin sonuna eklenir.
- **Kültür ve zaman:** Varsayılan kültür `tr-TR`. API'den gelen UTC zamanlar Europe/Istanbul saatine çevrilerek gösterilir, para ₺ ile biçimlenir.
- **Bilet indirme:** PDF, token gerektirdiği için doğrudan bağlantıyla açılamaz. `BusTicketApi` dosyayı `fetch` ile alır, `wwwroot/js/download.js` onu blob adresine koyup geçici bir `<a download>` ile kaydettirir. Bağlantıya tıklamak `connect-src` kuralına tabi olmadığı için CSP gevşetilmedi.
- **CSP:** `index.html` içinde `script-src 'self' 'wasm-unsafe-eval'`, `connect-src` yalnızca API adresleri, `object-src 'none'`, `frame-src 'none'`. CSP satır içi betiği engellediği için şablondaki import map kaldırıldı ve framework dosyaları parmak izsiz yayınlanır (`WasmFingerprintAssets=false`).
- **API adresi:** `wwwroot/appsettings.json` içindeki `Api:BaseUrl`. Sayfa düz http ile açılmışsa ve `Api:HttpBaseUrl` tanımlıysa o kullanılır (geliştirmede sertifikasız deneme için).
- **CORS:** API yalnızca `Cors:AllowedOrigins` listesindeki origin'lere açıktır. Geliştirmede bu liste `https://localhost:7090` ve `http://localhost:5090` adreslerini içerir. Web'in PDF dosya adını okuyabilmesi için `Content-Disposition` başlığı açılır (`Access-Control-Expose-Headers`).

## Test stratejisi

- **Birim testleri** (`BusTicket.UnitTests`): Domain ve Application, sunucu ve veritabanı olmadan test edilir.
- **Entegrasyon testleri** (`BusTicket.IntegrationTests`):
  - `WebApplicationFactory<Program>` ile gerçek HTTP hattı kullanılır.
  - Her test sınıfı geçici klasörde kendi SQLite **dosyasını** kullanır (`TempSqliteDatabase`).
  - In-memory SQLite kullanılmaz: in-memory veritabanı tek bağlantı üzerinde yaşadığı için kilitlenme ve yarış durumlarını gizler.
  - Testler `Testing` ortamında çalışır, demo verisi yüklenmez. Demo verisinin testi (`DemoSeedApiFactory`) API'yi bilerek `Development` ortamında açar.
- **Web testleri** (`BusTicket.Web.Tests`): Oturum yenileme, 401 sonrası tekrar, idempotency anahtarı, koltuk seçimi, bilet iptali ve PDF kuralları, koltuk düzeni editörü, sefer formları, işlem kayıtlarının metni, hata eşleme, biçimlendirme ve haritanın izdüşümü, yayları ve etiket yerleşimi (gerçek harita verisiyle de) tarayıcı olmadan test edilir. Editörün ürettiği düzenler, sunucunun kullandığı `SeatLayout` doğrulamasından geçirilir. Tarayıcıya ve sunucuya bağlı parçalar (`ISessionStorage`, `IAuthApi`, `TimeProvider`) test sahteleriyle değiştirilir. Blazor bileşenleri için otomatik test yoktur, arayüz `docs/demo.md` senaryosuyla elle denenir.
- **Test çalıştırıcı:** xUnit v3 ve Microsoft.Testing.Platform (`global.json` içindeki `test.runner` ayarı).
