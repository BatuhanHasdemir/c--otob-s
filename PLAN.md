# BusTicket — Proje Planı

> Bu belge projenin **sözleşmesidir**: onaylanmış kararları içerir. Claude Code bu dosyayı kullanıcı onayı olmadan değiştirmez; değişiklik gerekiyorsa gerekçesiyle önerir.
> Dil: belgeler Türkçe; kod, yorum ve commit mesajları İngilizce.

## 1. Kararlar

| Konu | Karar |
|---|---|
| Uygulama | ASP.NET Core Web API + Blazor WebAssembly (standalone, ayrı frontend) |
| Mimari | Clean Architecture |
| Veri | EF Core + SQLite |
| Kimlik | ASP.NET Core Identity + JWT + refresh token (istemcide localStorage). Roller: `Passenger`, `CompanyAdmin`, `PlatformAdmin`. Satın almak için giriş şart; sefer arama ve koltuk haritası anonim |
| Alan | Çok firma; otobüs tipine göre değişken koltuk yerleşimi; doğrudan A→B sefer; "seç → öde" tek adım (kullanıcıya görünen koltuk tutma/hold yok) |
| Yolcu tarafı | Yan koltuk cinsiyet kuralı, çoklu koltuk (en fazla 5), bilet iptali/iade, PNR + QR'lı PDF bilet |
| Firma tarafı | Toplu sefer oluşturma, sefer iptali, audit log |
| Ödeme | Simülasyon, hata senaryolu |
| Test | xUnit birim + entegrasyon testi |
| Dil | İngilizce kod, Türkçe arayüz ve doküman |
| Süreç | Faz faz; her faz sonunda durulur (bkz. `CLAUDE.md`) |

## 2. Mimari

```
src/
  BusTicket.Domain          entity'ler, enum'lar, saf iş kuralları (paket bağımlılığı yok)
  BusTicket.Application     use-case servisleri, DTO'lar, arayüzler (IPaymentGateway, IApplicationDbContext, ...)
  BusTicket.Infrastructure  EF Core + SQLite, Identity, JWT/refresh, sahte ödeme, audit interceptor, arka plan işi
  BusTicket.Api             controller'lar, auth/CORS/rate limit ayarları, Swagger
  BusTicket.Web             Blazor WebAssembly (standalone)
tests/
  BusTicket.UnitTests
  BusTicket.IntegrationTests
docs/                       Claude Code'un ürettiği dokümanlar (architecture, domain-model, phase-N, demo)
```

Proje referansları (bağımlılık okları içe bakar):

- Domain → (yok)
- Application → Domain
- Infrastructure → Application, Domain
- Api → Application, Infrastructure (yalnızca DI kaydı için; controller'lar Infrastructure tiplerini kullanmaz)
- Web → (yok; API ile yalnızca HTTP üzerinden konuşur. DTO paylaşımı için bkz. §13)
- UnitTests → Domain, Application
- IntegrationTests → Api (`WebApplicationFactory`), Infrastructure

Klasör düzeni (yön gösterir, birebir zorunlu değil): Domain aggregate klasörleri; Application feature klasörleri (`Auth`, `Companies`, `Fleet`, `Trips`, `Bookings`, `Tickets`, `Audit` + `Contracts/`); Infrastructure `Persistence/Configurations`, `Identity`, `Payments`, `BackgroundJobs`, `Audit`; Api `Controllers`, `Middleware`, `Extensions`.

Kurallar ve nedenleri:

1. **İş kuralı Domain/Application'dadır.** Controller ince kalır: yetki + DTO → servis çağrısı → sonuç eşleme. *Neden:* kurallar HTTP ve DB'den habersiz, saf C# olarak test edilir.
2. **Generic Repository yok.** Servisler `IApplicationDbContext` kullanır (arayüz Application'da, `AppDbContext` Infrastructure'da). *Neden:* `DbContext` zaten repository + unit of work'tür; üstüne sarmalayıcı koymak katman ekler, değer katmaz.
3. **MediatR/AutoMapper yok.** Düz servis sınıfları ve elle mapping. *Neden:* akışı baştan sona izlemek kolay kalır.
4. **Domain zengin olur:** durum değişiklikleri metotlarla yapılır (`TripSeat.Claim`, `Booking.MarkConfirmed`, ...), setter'lar private, geçersiz geçiş exception fırlatır.
5. **Entity konfigürasyonu Fluent API** ile (`IEntityTypeConfiguration<T>`, Infrastructure'da). Domain'de EF attribute'ü yok.
6. **Dış bağımlılıklar arayüzle soyutlanır:** `IPaymentGateway`, `IClock`, `ICurrentUser`, `IPnrGenerator`, `ITicketPdfGenerator`. *Neden:* sahte ödeme gerçeğiyle, sistem saati testteki sahte saatle değiştirilebilir.

## 3. Roller ve yetki

| Rol | Yapabilecekleri |
|---|---|
| `Passenger` | Kayıt olur; sefer arar, koltuk haritasını görür; satın alır; **yalnızca kendi** rezervasyon/biletlerini görür, iptal eder, PDF indirir |
| `CompanyAdmin` | **Yalnızca kendi firmasının** otobüs tiplerini, otobüslerini ve seferlerini yönetir; toplu sefer oluşturur; sefer iptal eder; kendi firmasının audit log'unu görür |
| `PlatformAdmin` | Firma ve CompanyAdmin hesabı oluşturur/pasifleştirir; tüm audit log'u görür |

- `register` yalnızca `Passenger` oluşturur. `CompanyAdmin` hesabını `PlatformAdmin` oluşturur. İlk `PlatformAdmin` açılışta seed edilir (e-posta/parola user-secrets ya da ortam değişkeninden gelir; repoda parola olmaz).
- JWT'de `role` ve (CompanyAdmin için) `company_id` claim'i bulunur. Firma kimliği **asla** istek gövdesinden/URL'den alınmaz; token'dan gelir.
- Başkasına ait kaynak (başka yolcunun bileti, başka firmanın seferi) **404** döner (varlık sızdırmamak için); rol uyumsuzluğu (ör. Passenger'ın firma ucuna gitmesi) **403**.
- EF global query filter bir **güvenlik ağıdır**: CompanyAdmin bağlamında firma-bazlı varlıkları `CompanyId` ile filtreler. PlatformAdmin sorguları ve public sorgular filtreyi bilinçli olarak `IgnoreQueryFilters()` ile devre dışı bırakır. Asıl kontrol servislerde açıkça yapılır.

## 4. Veri modeli

Zaman: DB'de UTC `DateTime` (`Kind=Utc`), arayüzde `Europe/Istanbul`. Para: domain'de `decimal` (TRY), DB'de **kuruş (`long`)** — EF value converter ile (SQLite `decimal` ve `DateTimeOffset` üzerinde ORDER BY/SUM çeviremez; gerekirse doğrula).

Enum'lar: `Gender {Male, Female}`, `TripStatus {Scheduled, Cancelled}`, `TripSeatStatus {Available, Pending, Sold}`, `BookingStatus {PendingPayment, Confirmed, Failed}`, `TicketStatus {Active, CancelledByPassenger, CancelledByCompany}`, `PaymentStatus {Succeeded, Declined, Failed}`, `RefundStatus {Pending, Succeeded, Failed}`, `RefundReason {PassengerCancellation, TripCancellation, Compensation}`.

- **Company**: Id, Name (unique), IsActive.
- **ApplicationUser** (Infrastructure, `IdentityUser`): FullName, CompanyId? (yalnızca CompanyAdmin), CreatedAtUtc. Domain Identity'ye bağımlı olmaz; kullanıcı referansı `Guid UserId`'dir.
- **City**: Id, Name (unique), PlateCode.
- **BusType**: Id, CompanyId, Name (firma içinde unique). **BusTypeSeat**: SeatNumber, Row, Column, AdjacentSeatNumber?.
  - Kısıtlar: (BusTypeId, SeatNumber) unique; (BusTypeId, Row, Column) unique; en az 1 koltuk; yan koltuk ilişkisi **simetrik**, her koltuğun en fazla bir komşusu, komşu aynı satırda bitişik sütunda (koridorun aynı tarafında).
  - Şablon düzenlenebilir; etkisi yalnızca bundan sonra oluşturulan seferlere yansır (snapshot). Bir Bus tarafından kullanılan BusType silinemez.
- **Bus**: Id, CompanyId, PlateNumber (normalize, unique), BusTypeId, IsActive.
- **Trip**: Id, CompanyId, BusId, OriginCityId, DestinationCityId (≠ origin), DepartureUtc, ArrivalUtc (> departure), Price, Status, CreatedAtUtc. Kısıt: aynı otobüste zaman aralığı çakışan iki `Scheduled` sefer olamaz (servis kontrolü + test).
- **TripSeat** (seferin koltuk envanteri): Id, TripId, SeatNumber, Row, Column, AdjacentSeatNumber? (şablondan kopya), Status, OccupantGender? (Pending/Sold iken dolu), BookingId? (Pending/Sold iken), **Version** (int, concurrency token). Kısıt: (TripId, SeatNumber) unique. Tüm durum geçişleri domain metoduyla yapılır ve `Version++` yapar. *Neden snapshot:* şablon sonradan değişse eski seferler bozulmaz; "koltuk müsait mi?" sorusu tek satırlık atomik güncellemeye iner.
- **Booking**: Id, Pnr? (onayda üretilir; unique), UserId, TripId, Status, TotalAmount, IdempotencyKey, RequestHash, CreatedAtUtc, ConfirmedAtUtc?, **Version** (concurrency token). Kısıt: (UserId, IdempotencyKey) unique.
- **Ticket**: Id, BookingId, TripSeatId, SeatNumber, PassengerName, PassengerGender, Price (satın alma anındaki fiyat), Status, CancelledAtUtc?.
- **Payment**: Id, BookingId, Amount, Status, GatewayReference?, FailureCode?, CreatedAtUtc.
- **Refund**: Id, PaymentId, TicketId? (compensation'da boş), Amount, RatePercent, Reason, Status, CreatedAtUtc. Kısıt: TicketId dolu olanlarda unique (bilet başına en fazla bir iade).
- **RefreshToken**: Id, UserId, TokenHash (unique), FamilyId, CreatedAtUtc, ExpiresAtUtc, RevokedAtUtc?, ReplacedByTokenId?, CreatedByIp?.
- **AuditLog**: Id, OccurredAtUtc, UserId?, CompanyId?, Action, EntityName, EntityId, ChangesJson, IpAddress?.

## 5. İş kuralları

### 5.1 Yan koltuk cinsiyet kuralı (Domain, saf fonksiyon: `SeatSelectionPolicy`)
"Dolu" = `Pending` veya `Sold`. İstenen her koltuk S (yolcu cinsiyeti g) ve komşusu N için:
- N aynı rezervasyonda (aynı istekte) isteniyorsa → serbest (aile/arkadaş).
- N dolu ve `N.OccupantGender ≠ g` → ihlal (`gender_rule_violation`, ilgili koltuk numaraları).
- Diğer durumlarda serbest. Komşusu olmayan koltukta kural yok.
- Kural yalnızca satın alma anında uygulanır; iptal sonrası geriye dönük değerlendirme yok. Sunucu her zaman doğrular; istemci yalnızca "seçilemez" gösterir.

### 5.2 Çoklu koltuk
1–5 yolcu; her yolcu için ad (2–100 karakter) ve cinsiyet zorunlu; koltuk numaraları tekrar etmez; hepsi ya alınır ya hiçbiri. Toplam = Σ bilet fiyatı (her koltuk `Trip.Price`).

### 5.3 Bilet iptali (yolcu)
- Yalnızca `Active` bilet ve yalnızca sahibi; kalkıştan sonra iptal yok (`trip_departed`).
- İade oranı `RefundPolicy` ayarından gelir (kodda sabit değil): kalkışa kalan süre **≥ 12 saat → %90**, **2 saat ≤ süre < 12 saat → %50**, **< 2 saat → %0** (iptal edilir, iade yok). Tutar kuruşa `MidpointRounding.AwayFromZero` ile yuvarlanır.
- Sıra: tek transaction'da bilet `CancelledByPassenger`, koltuk `Available` (`Version++`), `Refund(Pending)`; sonra `IPaymentGateway.RefundAsync`; sonra `Refund(Succeeded|Failed)`. Simülatörde iade hep başarılıdır; `Failed` olursa audit'e düşer (manuel yeniden deneme kapsam dışı).
- İkinci iptal çağrısı `409 ticket_not_active`.

### 5.4 Sefer iptali (CompanyAdmin, yalnızca kendi firması)
- `Trip.Status = Cancelled`; tüm `Active` biletler `CancelledByCompany`, her biri için **%100** iade (`Refund`, Reason=TripCancellation). Kalkışı geçmiş sefer iptal edilemez; zaten iptal edilmişse `409`. Audit'e düşer.
- İptal edilmiş sefere satın alma reddedilir. Devam eden `PendingPayment` booking'ler için bkz. §6.1-f.

### 5.5 Toplu sefer oluşturma (CompanyAdmin)
- Girdi: `originCityId`, `destinationCityId`, `busId`, `localDepartureTime` (HH:mm, Europe/Istanbul), `durationMinutes`, `daysOfWeek[]`, `dateFrom`, `dateTo`, `price`.
- Üst sınırlar (yanlış girişe/kötüye kullanıma karşı): `dateTo − dateFrom ≤ 90 gün`, toplam sefer ≤ 500. Geçmişe sefer oluşturulamaz.
- **Hepsi ya da hiçbiri** (tek transaction). Otobüs çakışması varsa hiçbiri oluşmaz: `409 bus_schedule_conflict` + çakışan tarihlerin listesi.
- Her sefer için `TripSeat` satırları BusType şablonundan kopyalanır. Tek sefer oluşturma da aynı servisle (tek elemanlı toplu).

### 5.6 Arama ve koltuk haritası (anonim)
- `GET /api/trips?originCityId&destinationCityId&date&page&size`: `date` Europe/Istanbul günü; yalnızca `Scheduled` ve kalkışı gelecekte olanlar; kalkışa göre sıralı; boş koltuk sayısı, firma adı, fiyat; `size ≤ 50`.
- `GET /api/trips/{id}/seats`: koltuk no, satır, sütun, durum (`Available`/`Unavailable`), `Unavailable` ise `occupantGender`, `adjacentSeatNumber`. **Kişisel veri (ad vb.) yok.**

## 6. Satın alma akışı (en kritik bölüm)

`POST /api/bookings` — başlık `Idempotency-Key` (zorunlu). Gövde: `tripId`, `passengers[1..5]` (`seatNumber`, `fullName`, `gender`), `paymentToken`.

1. **Doğrulama.** Sefer `Scheduled` ve kalkış gelecekte; koltuklar sefere ait ve tekrar etmiyor; yolcu sayısı/ad/cinsiyet geçerli. Idempotency için bkz. §6.2.
2. **Kural kontrolü** (Domain, saf C#): yan koltuk cinsiyet kuralı (§5.1) ve koltukların `Available` olması.
3. **Claim — kısa transaction (TX-1).** İstenen koltuklar `Available → Pending` (`OccupantGender`, `BookingId`, `Version++`); komşulara `Touch()` (§6.1-b); `Booking(PendingPayment)` eklenir. Tek `SaveChanges`. Çakışma → `409 seat_unavailable`.
4. **Ödeme — transaction dışında.** `IPaymentGateway.ChargeAsync`; zaman aşımı 30 sn.
5. **Başarılıysa (TX-2):** `Ticket`'lar oluşur, koltuklar `Sold`, `Booking → Confirmed`, PNR üretilir, `Payment(Succeeded)` yazılır. Cevap `201 Created` (PNR + biletler).
6. **Reddedilirse ya da gateway hata verirse:** koltuklar `Available`'a döner (`Version++`), `Booking → Failed`, `Payment(Declined|Failed)` yazılır. Cevap: `402 payment_declined` / `402 payment_insufficient_funds` / `502 payment_gateway_error`.
7. **Güvenlik ağı — süpürücü.** Süreç 3–5 arasında çökerse koltuk `Pending`'de kalır; arka plan işi bunları serbest bırakır (§6.1-g).

**Neden bu sıra (claim → öde → onayla)?** Ödemeyi DB transaction'ı içinde yapmak SQLite'ta tüm yazmaları kilitler. Önce ödeyip sonra koltuk almak ise çakışmada parayı çekilmiş bırakır ve iade gerektirir. `Pending` kullanıcıya görünen bir "hold" değildir; yalnızca ödeme çağrısı süresince vardır.

### 6.1 Eşzamanlılık ve tutarlılık kuralları

- **a. Çift satış.** `TripSeat.Version` concurrency token'ıdır (`IsConcurrencyToken()`). SQLite'ta rowversion olmadığı için **elle** artırılır: her durum geçişi `Version++` yapar. Çakışma `DbUpdateConcurrencyException` → `409 seat_unavailable`.
- **b. Write skew koruması.** İki kişi komşu koltukları aynı anda farklı cinsiyetle alırsa ikisi de "komşu boş" görür; iki ayrı satır güncellendiği için (a) tek başına bunu yakalamaz. Çözüm: claim sırasında istenen koltukların komşuları da yüklenir; komşu istekte yoksa `Touch()` (yalnızca `Version++`) ile aynı `SaveChanges`'a dahil edilir. Komşunun eşzamanlı değişimi böylece çakışma üretir. (Komşu aynı istekteyse zaten güncelleniyordur.)
- **c. SQLite tek yazıcılıdır.** Yarışı kaybeden `SqliteException` (`SQLITE_BUSY` / "database is locked") alabilir; bu da `409`'a çevrilir (ya da sınırlı retry sonrası 409). Yarış testlerinde **500 asla dönmemeli**. WAL modu + busy timeout ayarlanır (doğrula).
- **d. Çoklu koltuk** tek `SaveChanges` = tek transaction: biri çakışırsa hiçbiri claim edilmez.
- **e. Ödeme çağrısı** transaction dışındadır ve zaman aşımı vardır; gateway hatası "ödeme başarısız" sayılır.
- **f. Confirm koruması (TX-2).** `Booking` hâlâ `PendingPayment` olmalı (Booking'de de `Version` token'ı), `Trip` hâlâ `Scheduled` ve kalkış gelecekte olmalı. Bozulmuşsa (süpürücü araya girdi ya da sefer iptal edildi): `Payment(Succeeded)` yazılır, `Refund(Compensation, %100)` ile ödeme **iade edilir**, `Booking → Failed`, cevap `409 booking_expired` / `409 trip_unavailable`.
- **g. Süpürücü.** `BackgroundService`, 30 sn'de bir; 2 dakikadan eski `PendingPayment` booking'leri `Failed` yapar ve koltukları `Available`'a döndürür (her booking ayrı transaction; çakışmada sonraki turda tekrar dener). Ödeme zaman aşımı (30 sn) süpürücü eşiğinden (2 dk) küçüktür.

### 6.2 Idempotency
- `(UserId, Idempotency-Key)` unique. Aynı key + aynı istek özeti (`RequestHash`, SHA-256) → ilk sonucu aynen döndür. Aynı key + farklı istek → `422 idempotency_key_reuse`. İlk istek hâlâ `PendingPayment` ise → `409 request_in_progress`.
- `Failed` booking aynı key ile tekrar denenemez (aynı hata döner); yeni deneme yeni key ister.

### 6.3 PNR ve ödeme simülatörü
- PNR: 6 karakter, `ABCDEFGHJKLMNPQRSTUVWXYZ23456789` alfabesi (karışan karakterler yok), `RandomNumberGenerator` ile; unique index, çakışmada yeniden dene.
- `FakePaymentGateway`: `paymentToken` değerleri `tok_success`, `tok_declined`, `tok_insufficient_funds`, `tok_gateway_error` (exception fırlatır). **Kart numarası yoktur**, hiçbir yerde alınmaz/saklanmaz/loglanmaz. Yapay gecikme ayarlanabilir (testlerde 0). İade her zaman başarılıdır.

## 7. Kimlik doğrulama

- **Identity** (EF Core store, aynı DbContext/SQLite). Parola: en az 10 karakter, karakter türü zorunluluğu yok; 5 hatalı denemede 10 dk kilit. Login hata mesajı genel ("e-posta veya parola hatalı").
- **Access token:** JWT, 15 dk; claim'ler `sub`, `email`, `role`, `company_id` (CompanyAdmin), `jti`; issuer/audience doğrulaması açık; küçük clock skew. İmza anahtarı user-secrets/ortam değişkeninden (en az 32 bayt).
- **Refresh token:** `RandomNumberGenerator` ile 32 bayt, base64url; DB'de yalnızca SHA-256 hash'i; 14 gün; her `/refresh`'te **rotasyon** (eski revoke, yenisi aynı `FamilyId`). Revoke edilmiş/kullanılmış token tekrar gelirse **tüm family revoke** + `401` + audit olayı (`refresh_token_reuse_detected`). Logout ilgili family'yi revoke eder; parola değişimi/kullanıcı pasifleştirme tüm token'ları revoke eder. *Neden:* DB sızsa bile token kullanılamaz; çalınan token tek kullanımla sınırlanır.
- **Blazor istemcisi:** access token yalnızca bellekte; refresh token localStorage'da (kullanıcı kararı). `AuthMessageHandler` (`DelegatingHandler`) Authorization ekler; 401'de tek-uçuş (`SemaphoreSlim`) refresh dener ve isteği bir kez tekrarlar, başarısızsa oturumu kapatır. Sayfa yenilenince refresh token ile sessiz giriş. Özel `AuthenticationStateProvider` JWT claim'lerini okur. `[Authorize]`/`AuthorizeView` yalnızca UX'tir; sunucu her zaman doğrular.
- `register`, `login`, `refresh` uçlarında yerleşik rate limiter (IP başına) + Identity lockout.

## 8. API yüzeyi (taslak; rotalar değişebilir)

```
Auth           POST /api/auth/register | login | refresh | logout
Public         GET  /api/cities
               GET  /api/trips?originCityId&destinationCityId&date&page&size
               GET  /api/trips/{id}/seats
Passenger      POST /api/bookings                         (Idempotency-Key zorunlu)
               GET  /api/bookings                         (benim rezervasyonlarım)
               GET  /api/bookings/{pnr}                   (yalnızca sahibi)
               POST /api/tickets/{id}/cancel
               GET  /api/tickets/{id}/pdf
CompanyAdmin   /api/company/bus-types  (GET/POST/PUT/DELETE)
               /api/company/buses      (GET/POST/PUT/DELETE)
               GET/POST /api/company/trips
               POST /api/company/trips/bulk
               POST /api/company/trips/{id}/cancel
               GET  /api/company/audit-logs
PlatformAdmin  /api/admin/companies    (GET/POST/PUT)
               POST /api/admin/companies/{id}/admins
               GET  /api/admin/audit-logs
```

Hata gövdesi `ProblemDetails`; `title`/`detail` İngilizce, `extensions.code` sabit hata kodu (Türkçe metin Blazor'da koddan eşlenir). Taslak kodlar:

| HTTP | Kodlar |
|---|---|
| 400 | `validation_failed` |
| 401 / 403 / 404 | `unauthorized` / `forbidden` / `not_found` |
| 402 | `payment_declined`, `payment_insufficient_funds` |
| 409 | `seat_unavailable`, `ticket_not_active`, `bus_schedule_conflict`, `request_in_progress`, `booking_expired`, `trip_unavailable` |
| 422 | `gender_rule_violation`, `trip_departed`, `idempotency_key_reuse` |
| 502 | `payment_gateway_error` |

## 9. Audit log

- EF Core `SaveChangesInterceptor`; kapsam: Company, BusType(+Seats), Bus, Trip, Booking, Ticket, Refund, ApplicationUser (rol/firma/aktiflik değişiklikleri). Kayıt: kim (UserId, CompanyId), ne zaman, hangi entity/id, eski/yeni değerler (JSON). Aynı `SaveChanges` içinde yazılır. Arka plan işleri `UserId = null` ile "system" olarak kaydedilir.
- `PasswordHash`, `SecurityStamp`, token hash'leri **asla** yazılmaz.
- Güvenlik olayları da düşer: refresh reuse tespiti, hesap kilitlenmesi.
- Audit kayıtları değiştirilemez/silinemez (güncelle/sil ucu yok). Sorgu: CompanyAdmin yalnızca kendi `CompanyId`'si; PlatformAdmin hepsi; sayfalama + filtre (tarih, entity).

## 10. Güvenlik gereksinimleri (özet)

- Sırlar (JWT anahtarı, seed parolası) repoda olmaz: user-secrets/ortam değişkeni. `.gitignore`: `*.db`, `*.db-shm`, `*.db-wal`, yerel ayar dosyaları.
- CORS yalnızca Blazor origin'ine açık (`Cors:AllowedOrigins`); HTTPS yönlendirme; üretimde HSTS; `X-Content-Type-Options`, `Referrer-Policy` gibi başlıklar.
- CSP: `script-src` sıkı (asıl XSS koruması); Blazor WASM'ın gerektirdiği direktifleri (ör. `wasm-unsafe-eval`) belgeden doğrulayarak tanımla. MudBlazor inline style kullandığı için `style-src`'ta gerekirse `'unsafe-inline'` kabul edilir. Kullanıcı girdisi `MarkupString` ile basılmaz.
- IDOR: Passenger yalnızca kendi booking/ticket'ına, CompanyAdmin yalnızca kendi firmasına erişir (başkasının kaynağı → 404).
- Girdi sınırları (uzunluk/aralık); toplu uçlarda üst sınırlar.
- Parola, token, `paymentToken` loglanmaz. TC kimlik no toplanmaz (KVKK/güvenlik; derse gereksiz).

## 11. Test stratejisi ve kabul kriterleri

**Birim (xUnit, Domain + Application):**
- `SeatSelectionPolicy` tablo testleri: boş komşu, aynı cinsiyetli dolu komşu, farklı cinsiyetli dolu komşu, komşu aynı istekte, `Pending` komşu, komşusuz koltuk.
- Refund hesabı: 12 sa ve 2 sa sınır değerleri dahil; kuruş yuvarlama.
- `TripSeat`/`Booking` durum geçişleri (geçersiz geçiş exception fırlatır).
- BusType şablon doğrulaması (komşu simetrisi, tekrarlayan koltuk/konum).
- Toplu sefer tarih üretimi (gün seçimi, 90 gün sınırı, saat dilimi dönüşümü). PNR üreticisi (alfabe, uzunluk).

**Entegrasyon (`WebApplicationFactory`, gerçek HTTP, in-memory değil geçici dosya SQLite):**
- Auth: kayıt/giriş; refresh rotasyonu; kullanılmış refresh token tekrarı → tüm family iptal; lockout; logout sonrası refresh reddi.
- Yetki: Passenger → firma uçları 403; A firmasının admini B firmasının sefer/otobüsüne 404; başkasının booking'ine 404.
- Satın alma: mutlu yol (201, PNR, biletler, koltuklar `Sold`); ödeme reddi/yetersiz bakiye/gateway hatası → koltuklar tekrar `Available`, booking `Failed`.
- **Paralel aynı koltuk** (≥ 20 eşzamanlı istek): tam 1 başarılı, diğerleri 409, **hiç 500 yok**, veride tek aktif bilet.
- **Çift satış — deterministik kanıt:** iki ayrı `DbContext` aynı koltuğu yükler; biri kaydeder; ikincisinin kaydı `DbUpdateConcurrencyException` fırlatmalı.
- **Write skew — deterministik kanıt:** iki ayrı `DbContext` komşu koltukları farklı cinsiyetle yükler, ikisi de kuralı geçer; biri kaydeder; ikincisinin kaydı `DbUpdateConcurrencyException` fırlatmalı. Komşu `Touch()` satırı kaldırılınca bu test **kırmızı** olmalı: bunu bir kez elle dene ve faz raporunda belirt. (Paralel stres testi ek olarak yazılır; ama SQLite kilitleme davranışı guard olmadan da tek kazananı garanti edebileceği için asıl kanıt deterministik testtir.)
- Çoklu koltuk atomikliği: 3 koltuktan biri alınmışsa hiçbiri claim edilmez.
- Idempotency: aynı key iki kez → tek booking, aynı cevap; aynı key + farklı gövde → 422.
- Süpürücü: eski `Pending` booking serbest bırakılır; confirm yarışı: süpürülmüş booking için gelen başarılı ödeme iade edilir (compensation).
- İptal/iade: eşik sınırları, çift iptal 409; sefer iptali → tüm biletler iade edilir, yeni satın alma reddedilir.
- Toplu sefer: çakışmada hiç sefer oluşmaz; `TripSeat` sayısı şablonla eşit.
- Audit: değişiklikler kaydedilir; `PasswordHash`/token hash'leri audit'te yok; CompanyAdmin başka firmanın log'unu göremez.
- Blazor için otomatik UI testi kapsam dışı; Faz 5'te manuel demo senaryosu `docs/demo.md`'de yazılır.

## 12. Fazlar

Her faz: kendi testleriyle biter → `docs/phase-N.md` → özet → **dur** (bkz. `CLAUDE.md`).

**Faz 0 — İskelet.** Kurulu SDK'yı kontrol et (`dotnet --list-sdks`; en güncel LTS hedeflenir, uygun SDK yoksa dur ve söyle). Solution + 5 src + 2 test projesi, proje referansları (§2); `Directory.Build.props` (Nullable, ImplicitUsings, uyarısız derleme), `Directory.Packages.props` (merkezi sürüm), `.editorconfig`, `.gitignore`. EF Core + SQLite (`AppDbContext`, boş ilk migration), `IApplicationDbContext`, `IClock`. Api: Swagger, global hata yönetimi (ProblemDetails + `extensions.code`), health ucu, CORS iskeleti. Blazor standalone şablonu çalışır durumda (MudBlazor eklenir). Test projelerinde bir örnek birim testi ve geçici dosya DB kullanan bir örnek entegrasyon testi (health). Dokümanlar: `docs/architecture.md` (katmanlar, bağımlılık yönü, neden), `docs/domain-model.md` (§4'ten Mermaid ER), `README.md` (Türkçe: çalıştırma, test, user-secrets; komutlar Windows PowerShell'de çalışmalı).
*Bitiş:* `dotnet build` uyarısız, `dotnet test` yeşil, API ve Web ayağa kalkıyor.

**Faz 1 — Kimlik.** Identity, roller ve PlatformAdmin seed, register/login/refresh/logout, JWT, refresh rotasyonu + reuse tespiti, lockout, rate limit, `ICurrentUser`, yetki politikaları, `company_id` claim'i, firma izolasyonu altyapısı (global query filter güvenlik ağı). Testler: §11 Auth + Yetki.

**Faz 2 — Firma ve filo.** Company CRUD ve CompanyAdmin oluşturma (PlatformAdmin); BusType + koltuk şablonu (§4 doğrulamaları); Bus CRUD; firma izolasyonu testleri.

**Faz 3 — Sefer.** City seed (81 il, plaka kodlu); Trip CRUD (CompanyAdmin); TripSeat üretimi (snapshot); otobüs çakışma kontrolü; toplu sefer oluşturma (§5.5); arama + koltuk haritası (§5.6).

**Faz 4 — Satın alma.** §6'nın tamamı: kurallar, claim/ödeme/confirm akışı, concurrency + write skew koruması, ödeme simülatörü, süpürücü, idempotency, PNR; §11'deki satın alma testlerinin hepsi (deterministik kanıtlar dahil).

**Faz 5 — Blazor yolcu akışı.** Kimlik (istemci akışı §7), sefer arama, koltuk haritası (komşu cinsiyet kuralına göre "seçilemez" gösterimi), yolcu formu, test kartı seçimi + satın alma, hata kodu → Türkçe mesaj eşlemesi, biletlerim. `docs/demo.md` manuel senaryosu. Faz başında §13'teki DTO paylaşım kararı alınır.
*Bu faz sonunda proje tek başına çalışan bir bütündür (kesme noktası).*

**Faz 6 — İptal/iade.** Bilet iptali, sefer iptali, `RefundPolicy` ayarı, PDF + QR bilet (kütüphane lisans kontrolüyle), ilgili Blazor ekranları (biletlerim'de iptal/PDF).

**Faz 7 — Yönetici arayüzü ve audit.** Audit interceptor + uçlar; Blazor firma paneli (BusType editörü, Bus, Trip, toplu sefer, sefer iptali) ve platform paneli (firmalar, adminler); audit log görüntüleme.

**Faz 8 — Cila.** Demo seed (yalnızca Development; 2–3 firma, 2+1 ve 2+2 şablonları, seferler, örnek kullanıcılar), Türkçe README son hali, `docs/demo.md` son hali, bilinen eksikler listesi.

Süre kısalırsa kesme sırası: Faz 8 → 7 → 6.

## 13. Açık kararlar (kullanıcıya sorulacak)

- **Faz 5 başında — Blazor ↔ API DTO paylaşımı:** (a) ortak `BusTicket.Contracts` projesi, (b) OpenAPI'dan NSwag ile istemci üretimi, (c) elle kopya. Seçenekleri artı/eksiyle sun, kullanıcıya sor. Faz 1–4'te DTO'lar `Application/Contracts/` altında, framework bağımlılığı olmayan `record`'lar olarak tutulur (sonradan taşınabilsin).
- **Faz 6 başında — PDF/QR kütüphanesi:** öneri QuestPDF + QRCoder; lisans koşullarını doğrulayıp raporla ve sor.

## 14. Kapsam dışı

Ara duraklı güzergah, koltuk geçici tutma (hold), doluluk/ciro raporları, gerçek ödeme, e-posta/SMS bildirimi, e-posta doğrulaması, bilet doğrulama/QR tarama ucu, TC kimlik no, çoklu dil (i18n), mobil istemci (Expo).
