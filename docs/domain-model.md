# Domain modeli

`PLAN.md` §4'teki veri modelinin ER diyagramıdır. Entity'ler fazlar ilerledikçe koda eklenir.

| Faz | Koda eklenenler |
|---|---|
| Faz 0 | Boş ilk migration |
| Faz 1 | `ApplicationUser` (Identity tabloları), roller, `RefreshToken` |
| Faz 2 | `Company`, `BusType` + `BusTypeSeat`, `Bus`. `ApplicationUser.CompanyId` → `Company` yabancı anahtarı |
| Faz 3 | `City` (81 il, migration ile seed), `Trip`, `TripSeat` (snapshot) |
| Faz 4 | `Booking` (+ `FailureCode`), `Ticket`, `Payment`, `Refund` (tazminat). `TripSeat.BookingId` yabancı anahtarı. Koltuk durum geçişleri |
| Faz 11 | `Trip.ListPrice`: isteğe bağlı indirimsiz fiyat ve `CK_Trips_ListPriceAbovePrice` kontrol kısıtı |

## Genel kurallar

- **Zaman:** DB'de UTC `DateTime` (`Kind=Utc`), arayüzde Europe/Istanbul.
- **Para:** Domain'de `decimal` (TRY), DB'de kuruş (`INTEGER`). Dönüşümü `KurusConverter` yapar.
- **Eşzamanlılık:** `TripSeat.Version` ve `Booking.Version` concurrency token'dır. SQLite'ta rowversion olmadığından her durum geçişinde elle artırılır.
- **Kullanıcı referansı:** Domain Identity'ye bağımlı olmaz. Kullanıcıya `Guid UserId` ile referans verilir. `ApplicationUser` Infrastructure'dadır.
- **Aktif/pasif kullanıcı:** Planda olmayan `ApplicationUser.IsActive` alanı, kullanıcı kararıyla Faz 1'de eklendi. Pasif kullanıcı giriş yapamaz ve token yenileyemez.
- **Firma izolasyonu:** Firmaya ait entity'ler (`BusType`, `Bus`, `Trip`) `ICompanyOwned` arayüzünü uygular ve otomatik olarak `CompanyIsolation` query filter'ına girer.
- **Kimlik türleri:** Tüm entity'lerde `Guid` (`Guid.CreateVersion7`, zamana göre sıralı). Yalnızca `City` için `int` kullanılır ve değeri ilin plaka koduna eşittir (34 = İstanbul).
- **Enum'lar:** DB'de ad olarak saklanır (`"Scheduled"`, `"Sold"`). Enum sırası değişse bile kayıtların anlamı değişmez.

## ER diyagramı

```mermaid
erDiagram
    Company ||--o{ BusType : "sahip olur"
    Company ||--o{ Bus : "sahip olur"
    Company ||--o{ Trip : "düzenler"
    Company |o--o{ ApplicationUser : "CompanyAdmin"
    BusType ||--|{ BusTypeSeat : "şablon koltukları"
    BusType ||--o{ Bus : "tipindedir"
    Bus ||--o{ Trip : "yapar"
    City ||--o{ Trip : "kalkış"
    City ||--o{ Trip : "varış"
    Trip ||--|{ TripSeat : "koltuk envanteri (snapshot)"
    Trip ||--o{ Booking : "rezervasyon"
    ApplicationUser ||--o{ Booking : "yapar"
    Booking |o--o{ TripSeat : "Pending/Sold iken tutar"
    Booking ||--o{ Ticket : "içerir"
    TripSeat ||--o{ Ticket : "zaman içinde"
    Booking ||--o{ Payment : "ödenir"
    Payment ||--o{ Refund : "iade"
    Ticket |o--o| Refund : "bilet başına en fazla 1"
    ApplicationUser ||--o{ RefreshToken : "oturum"

    Company {
        guid Id PK
        string Name
        string NormalizedName UK "Türkçe büyük harf, tekillik anahtarı"
        bool IsActive "pasif = kapalı firma"
    }
    ApplicationUser {
        guid Id PK "IdentityUser"
        string Email UK
        string FullName
        guid CompanyId FK "yalnızca CompanyAdmin, null olabilir"
        bool IsActive "planda yok, Faz 1'de eklendi"
        datetime CreatedAtUtc
    }
    City {
        int Id PK
        string Name UK
        int PlateCode
    }
    BusType {
        guid Id PK
        guid CompanyId FK
        string Name
        string NormalizedName "(CompanyId, NormalizedName) unique"
    }
    BusTypeSeat {
        guid Id PK
        guid BusTypeId FK
        int SeatNumber "(BusTypeId, SeatNumber) unique"
        int Row "(BusTypeId, Row, Column) unique"
        int Column "koridor = boş sütun"
        int AdjacentSeatNumber "null olabilir, simetrik"
    }
    Bus {
        guid Id PK
        guid CompanyId FK
        string PlateNumber UK "normalize: 34ABC123"
        guid BusTypeId FK "Restrict: kullanılan tip silinemez"
        bool IsActive
    }
    Trip {
        guid Id PK
        guid CompanyId FK
        guid BusId FK
        int OriginCityId FK
        int DestinationCityId FK "origin'den farklı"
        datetime DepartureUtc
        datetime ArrivalUtc "kalkıştan sonra"
        decimal Price "kuruş olarak saklanır"
        decimal ListPrice "isteğe bağlı, Price'tan yüksek"
        TripStatus Status "Scheduled, Cancelled"
        datetime CreatedAtUtc
    }
    TripSeat {
        guid Id PK
        guid TripId FK "(TripId, SeatNumber) unique"
        int SeatNumber
        int Row
        int Column
        int AdjacentSeatNumber "null olabilir"
        TripSeatStatus Status "Available, Pending, Sold"
        Gender OccupantGender "Pending/Sold iken dolu"
        guid BookingId FK "Pending/Sold iken dolu"
        int Version "concurrency token"
    }
    Booking {
        guid Id PK
        string Pnr UK "onayda üretilir"
        guid UserId FK
        guid TripId FK
        BookingStatus Status "PendingPayment, Confirmed, Failed"
        decimal TotalAmount "kuruş"
        string IdempotencyKey "(UserId, IdempotencyKey) unique"
        string RequestHash "SHA-256"
        datetime CreatedAtUtc
        datetime ConfirmedAtUtc "null olabilir"
        string FailureCode "planda yok, Faz 4: tekrar isteğe aynı hata"
        int Version "concurrency token"
    }
    Ticket {
        guid Id PK
        guid BookingId FK
        guid TripSeatId FK "Status=Active iken unique (filtreli index)"
        int SeatNumber
        string PassengerName
        Gender PassengerGender
        decimal Price "satın alma anındaki fiyat"
        TicketStatus Status "Active, CancelledByPassenger, CancelledByCompany"
        datetime CancelledAtUtc "null olabilir"
    }
    Payment {
        guid Id PK
        guid BookingId FK
        decimal Amount
        PaymentStatus Status "Succeeded, Declined, Failed"
        string GatewayReference "null olabilir"
        string FailureCode "null olabilir"
        datetime CreatedAtUtc
    }
    Refund {
        guid Id PK
        guid PaymentId FK
        guid TicketId FK "Compensation'da boş; doluysa unique"
        decimal Amount
        int RatePercent
        RefundReason Reason "PassengerCancellation, TripCancellation, Compensation"
        RefundStatus Status "Pending, Succeeded, Failed"
        datetime CreatedAtUtc
    }
    RefreshToken {
        guid Id PK
        guid UserId FK
        string TokenHash UK "yalnızca SHA-256"
        guid FamilyId
        datetime CreatedAtUtc
        datetime ExpiresAtUtc
        datetime RevokedAtUtc "null olabilir, concurrency token"
        guid ReplacedByTokenId "null olabilir"
        string CreatedByIp "null olabilir"
    }
    AuditLog {
        guid Id PK
        datetime OccurredAtUtc
        guid UserId "null = system"
        guid CompanyId "null olabilir"
        string Action
        string EntityName
        string EntityId
        string ChangesJson "PasswordHash/token hash asla yazılmaz"
        string IpAddress "null olabilir"
    }
```

`AuditLog` başka tablolara yabancı anahtarla bağlanmaz. Kayıtlar değiştirilemez ve silinemez olduğu için, silinen ya da değişen bir varlığın izi de kalmalıdır.

## Enum'lar

| Enum | Değerler |
|---|---|
| `Gender` | `Male`, `Female` |
| `TripStatus` | `Scheduled`, `Cancelled` |
| `TripSeatStatus` | `Available`, `Pending`, `Sold` |
| `BookingStatus` | `PendingPayment`, `Confirmed`, `Failed` |
| `TicketStatus` | `Active`, `CancelledByPassenger`, `CancelledByCompany` |
| `PaymentStatus` | `Succeeded`, `Declined`, `Failed` |
| `RefundStatus` | `Pending`, `Succeeded`, `Failed` |
| `RefundReason` | `PassengerCancellation`, `TripCancellation`, `Compensation` |

## Önemli kısıtlar (özet)

- **BusType şablonu:**
  - En az 1, en fazla 80 koltuk. Koltuk no 1–99, satır 1–30, sütun 1–9. Koridor boş bir sütundur.
  - Koltuk numaraları ve (satır, sütun) konumları tekrar etmez.
  - Yan koltuk ilişkisi simetrik olmalı ve her koltuğun en fazla bir komşusu olur.
  - Komşu aynı satırda, bitişik sütunda ve koridorun aynı tarafında olmalı. Sütun farkı 1 olmalı, koridor boş sütun olduğu için karşı taraftaki koltuk komşu olamaz.
  - Bir Bus tarafından kullanılan BusType silinemez (`409 bus_type_in_use`).
- **Bus:** Plaka Türk plaka biçiminde olmalı: il kodu 01–81, 1–3 harf, 2–5 rakam. Tüm sistemde tekildir.
- **Trip:**
  - Aynı otobüste zaman aralığı çakışan iki `Scheduled` sefer olamaz. Kural serviste yazma kilidi altında kontrol edilir, eşzamanlı isteklerle test edilir.
  - Kalkış ve varış şehri farklı olmalı, varış kalkıştan sonra olmalı. Bu ikisi DB'de check constraint olarak da tanımlı.
  - Fiyat 0,01–100.000 TL arasında, en fazla iki ondalıklı olmalı.
  - İndirimsiz fiyat (`ListPrice`, Faz 11) isteğe bağlıdır. Varsa satış fiyatından yüksek, en çok 100.000 TL ve en fazla iki ondalıklı olmalı (`422 invalid_list_price`). Kural DB'de de check constraint'tir. Varsa sefer indirimlidir (`IsDiscounted`, eşlenmez). Bilet her zaman satış fiyatına satılır, iade de onun üzerinden hesaplanır.
  - Pasif otobüse yeni sefer atanamaz. Seferi olan otobüs silinemez (`409 bus_has_trips`).
  - Koltuğu alınmamış sefer düzenlenebilir ve silinebilir. İlk satıştan sonra tek yol iptaldir (Faz 6).
- **TripSeat:** Şablondan kopyalanır (snapshot). Şablon sonradan değişse de mevcut seferler etkilenmez.
- **Booking:** `(UserId, IdempotencyKey)` unique, `Pnr` unique (onaya kadar NULL). Durum: `PendingPayment → Confirmed | Failed`, her geçiş `Version++`.
- **TripSeat durum geçişleri:** `Available → Pending` (claim), `Pending → Sold` (onay) ya da `Pending → Available` (ödeme reddi, süre dolması). Yalnızca koltuğu alan booking satabilir ya da bırakabilir. `Touch()` yalnızca `Version++` yapar.
- **Ticket:** Aynı koltuğa en fazla bir aktif bilet. `Status = 'Active'` filtreli unique index ile DB'de de zorlanır (Faz 4 kararı).
- **Payment:** Her ödeme denemesi bir kayıt: `Succeeded` (sağlayıcı referansıyla), `Declined` ya da `Failed` (hata koduyla). Kart verisi hiçbir yerde yok.
- **Refund:** `TicketId` dolu olan kayıtlarda unique, yani bilet başına en fazla bir iade olur.
