# Faz 2 — Firma ve filo

**Durum:** tamamlandı.

- `dotnet build`: 0 uyarı, 0 hata.
- `dotnet test`: 205/205 yeşil (73 birim, 132 entegrasyon).

## Faz başında alınan kararlar (kullanıcıya soruldu)

| Konu | Karar |
|---|---|
| Pasif firmanın anlamı (plan alanı tanımlıyor, sonucunu belirtmiyor) | **Firma kapanır.** Admin'leri giriş ve refresh yapamaz, açık oturumları iptal edilir, firma uçları reddedilir. Faz 3-4'te seferleri aramada görünmeyecek ve satılmayacak. Satılmış biletler geçerli kalır. |
| CompanyAdmin'in ilk parolası (e-posta gönderimi kapsam dışı) | PlatformAdmin istekte belirler (en az 10 karakter). Admin sonra `change-password` ile değiştirir. |

## Ne yapıldı

- **Domain:**
  - `Company`: oluştur, yeniden adlandır, aktifleştir/pasifleştir.
  - `BusType` ve `BusTypeSeat`: şablon bütün olarak değiştirilir.
  - `Bus`: plaka normalize edilir, yalnızca kendi firmasının tipi kullanılabilir.
  - `SeatLayout.Validate`: şablon kurallarını saf fonksiyon olarak uygular, bütün hataları tek seferde listeler.
  - `PlateNumbers`: Türk plakası doğrulama, normalize etme ve gösterim biçimi.
  - `TextNormalizer`: Türkçe büyük harf kuralına göre ad anahtarı.
  - `DomainException` artık ek veri (`Details`) taşıyabiliyor.
- **Application:**
  - `CompanyService` (PlatformAdmin), `BusTypeService` ve `BusService` (CompanyAdmin).
  - `Contracts/Companies/*`, `Contracts/Fleet/*`.
  - `IIdentityService`'e admin işlemleri eklendi. `IAuthService.RevokeAllForUsersAsync`.
  - `QueryFilters.CompanyIsolation` sabiti, `ICurrentUser.RequireCompanyId()`.
  - Yeni hata kodları.
- **Infrastructure:**
  - Fluent konfigürasyonlar: unique index'ler, `Restrict` ve `Cascade` ilişkileri.
  - `ApplicationUser.CompanyId` → `Company` yabancı anahtarı.
  - Giriş ve refresh artık kullanıcının firmasının da aktif olmasını istiyor.
  - Migration: `AddCompaniesAndFleet`.
- **Api:**
  - `AdminCompaniesController` (7 uç), `CompanyBusTypesController` ve `CompanyBusesController` (5'er uç).
  - `ActiveCompanyAdminHandler`: CompanyAdmin policy'sinde DB kontrolü.
  - Swagger'da Bearer güvenlik şeması ("Authorize" düğmesi).
  - Unique index ihlali artık `409 concurrency_conflict`.
- **Dokümanlar:** `docs/architecture.md` (firma ve filo bölümü), `docs/domain-model.md` ve `README.md` (yeni uçlar, Swagger'da token kullanımı) güncellendi.

## Uçtan uca iz: `PUT /api/company/bus-types/{id}`

1. **Middleware:** Güvenlik başlıkları, exception handler, CORS ve rate limit'ten geçer (bu uç sınırlanmıyor). JwtBearer token'ı doğrular.
2. **Yetki:** `CompanyBusTypesController` üzerindeki `[Authorize(Policy = CompanyAdmin)]`:
   1. Rol `CompanyAdmin` olmalı ve `company_id` claim'i bulunmalı.
   2. `ActiveCompanyAdminHandler` (`src/BusTicket.Api/Auth/ActiveCompanyAdminHandler.cs`) → `IIdentityService.IsActiveCompanyAdminAsync`. Tek sorgu: `EXISTS(AspNetUsers WHERE Id=@u AND IsActive AND CompanyId=@c AND EXISTS(Companies WHERE Id=@c AND IsActive))`.
   3. Herhangi biri tutmazsa `403 forbidden`.
3. **Controller:** `CompanyBusTypesController.Update`. `[ApiController]` `SaveBusTypeRequest`'i doğrular: ad 2–50, 1–80 koltuk, her `SeatDto` için `[Range]`. Bozuksa `400 validation_failed`.
4. **Servis:** `BusTypeService.UpdateAsync` (`src/BusTicket.Application/Fleet/BusTypeService.cs`):
   1. `ICurrentUser.RequireCompanyId()`: firma token'dan gelir, gövdeden ya da URL'den asla alınmaz.
   2. `FindOwnedAsync`: `BusTypes.Include(Seats).SingleOrDefault(Id == id && CompanyId == companyId)`. EF ayrıca global `CompanyIsolation` filtresini ekler (`CompanyId = @CurrentCompanyId`). Bulunamazsa `404`, başka firmanın kaydı da aynı şekilde 404 döner.
5. **Domain:** `BusType.Update` (`src/BusTicket.Domain/Fleet/BusType.cs`):
   1. `TextNormalizer.RequireName`: ad temizlenir, uzunluğu kontrol edilir.
   2. `SeatLayout.EnsureValid`: geçersiz şablonda `DomainException("invalid_seat_layout", errors)`, global handler'da `422` + `errors` listesi.
   3. Kontroller geçerse ad ve `NormalizedName` güncellenir, koltuk listesi tamamen yenisiyle değişir.
6. **Servis (devam):** `EnsureNameAvailableAsync`: aynı firmada aynı `NormalizedName` varsa `409 bus_type_name_taken`.
7. **DB:** Tek `SaveChangesAsync` = tek transaction:
   - Eski `BusTypeSeats` satırları `DELETE`, yenileri `INSERT`, `BusTypes` satırı `UPDATE`.
   - EF, unique index'leri hesaba katarak silmeleri eklemelerden önce sıralar. Böylece iki koltuğun yer değiştirdiği bir güncelleme `(BusTypeId, Row, Column)` index'ine takılmaz (testle doğrulandı).
8. **Cevap:** `200 OK` + `BusTypeDto`. Koltuklar satır ve sütuna göre sıralı döner.

## Kararlar ve nedenleri

- **Şablon kuralları saf bir fonksiyonda.** `SeatLayout.Validate` HTTP ve DB'den bağımsızdır, 21 tablo testiyle kanıtlanır. İleride Blazor editörü (Faz 7) aynı kuralları istemci tarafında göstermek için bu kod tablosunu örnek alabilir.
- **Koridor boş bir sütun.** "Komşu koridorun aynı tarafında" kuralı ayrı bir koridor bilgisi istemeden "sütun farkı 1" olarak yazılabiliyor. Koridor sütununda koltuk olmadığı için karşı taraftaki koltuk komşu olamaz.
- **Şablon bütün olarak değiştirilir.** PUT, ad ve koltuk listesinin tamamını alır. Koltuklar seferlere kopyalandığı için (Faz 3) eski koltuk satırlarına başka bir şey bağlı değil. Bu yüzden sil-ekle güvenli ve basit.
- **Büyük/küçük harf duyarsız ad tekilliği `NormalizedName` sütunuyla.**
  - SQLite'ın `NOCASE` collation'ı yalnızca ASCII harfleri katlar ("Ç" ile "ç"yi farklı sayar).
  - Türkçe kültürle büyük harfe çevrilmiş ayrı bir sütun ve onun üzerindeki unique index hem doğru karşılaştırma yapar hem DB düzeyinde tekilliği garanti eder.
- **Plaka tüm sistemde tekil.** Plaka ulusal bir kimlik olduğu için firma bazında değil sistem genelinde tekil tutuldu. Kontrol sorgusu firma filtresini bilinçli olarak kapatıyor (`IgnoreQueryFilters([QueryFilters.CompanyIsolation])`) ve yanında nedeni yazıyor. Filtre adı artık Application'da bir sabit.
- **CompanyAdmin policy'sinde DB kontrolü.**
  - Access token 15 dakika yaşıyor ve iptal edilemiyor.
  - Firma ya da admin pasifleştirilince yalnızca refresh token'ları iptal etmek, bu süre boyunca firma uçlarını açık bırakırdı.
  - Her firma isteğinde tek bir `EXISTS` sorgusu bu açığı kapatıyor. Bedeli istek başına bir küçük sorgu.
- **Unique ihlali her zaman 409.** Servisler tekilliği önce sorguyla kontrol edip anlamlı bir kod döner. İki istek aynı anda gelirse ikisi de kontrolü geçebilir, bu durumda DB'nin unique index'i patlar. Global handler bunu `409 concurrency_conflict` olarak döner, kural "çakışma asla 500 değil".
  - Test: aynı adla 10 eşzamanlı firma oluşturma isteğinde tam 1 tanesi 201, kalanlar 409.
- **Eksik `IsActive` 400 döner.** `UpdateCompanyRequest.IsActive` ve `UpdateBusRequest.IsActive` `bool?` + `[Required]`. Böylece alanı unutan bir istemci firmayı ya da otobüsü kazara pasifleştiremez.

**Testlerin gerçekten başarısız olabildiği elle denendi:**

1. **Firma izolasyonu (çift kontrol):**
   - `BusTypeService.FindOwnedAsync` içindeki `CompanyId` koşulu geçici olarak kaldırıldı. Başka firmanın admin'i yine `404` aldı: global filtre tek başına korudu.
   - Ardından filtre de kapatıldı. Test kırmızıya döndü (`Expected: NotFound, Actual: OK`).
   - İki satır da geri alındı.
2. **Aktif admin kontrolü:** `ActiveCompanyAdminRequirement` policy'den geçici olarak çıkarıldı. Üç test kırmızıya döndü:
   - pasifleştirilen admin
   - kapatılan firma
   - başka firmanın `company_id`'siyle imzalanmış token

   Hepsinde `Expected: Forbidden, Actual: OK`. Satır geri alındı.

## Eklenen paketler

Yeni paket yok.

## Testler

| Proje | Test sınıfı | Kanıtladığı |
|---|---|---|
| UnitTests | `SeatLayoutTests` (21) | 2+1 ve 2+2 geçerli. Komşusuz koltuk geçerli. Boş ve çok büyük şablon. Sınır dışı değerler. Tekrar eden numara ve konum. Tek taraflı komşuluk. İki komşu iddiası. Olmayan komşu. Kendisi komşu. Farklı satır. Koridorun karşısı. Bütün hatalar birlikte. `DomainException` kodu ve listesi |
| UnitTests | `BusTypeTests`, `BusTests` | Şablon konuma göre sıralı kopyalanıyor. Güncelleme her şeyi değiştiriyor. Geçersiz şablon entity'yi değiştirmiyor. Ad kuralları. Türkçe karşılaştırma. Başka firmanın tipi reddediliyor |
| UnitTests | `PlateNumbersTests`, `CompanyTests` | Plaka normalize etme, reddetme ve biçimleme. Firma adı temizleme ve Türkçe anahtar (i/İ, ı/I ayrımı dahil). Pasifleştirme dönüş değeri |
| IntegrationTests | `AdminCompaniesTests` | Oluşturma (201 + `Location`), listeleme, getirme. Türkçe büyük/küçük harf duyarsız ad tekilliği. Güncelleme. Eksik `IsActive` → 400. Bilinmeyen firma → 404. Yalnızca PlatformAdmin (yolcu ve CompanyAdmin 403, anonim 401). 10 eşzamanlı aynı ad → 1 firma, 500 yok |
| IntegrationTests | `CompanyAdminAccountsTests` | Oluşturulan admin `company_id`'li token alıyor ve firma uçlarına girebiliyor. Liste yalnızca o firmanın admin'lerini içeriyor. Aynı e-posta → 409. Bilinmeyen firma → 404, pasif firma → 409. Zayıf parola → 400. Pasifleştirme anında etkili (403, refresh ve giriş 401, aktif token kalmıyor) ve geri alınabiliyor. Yanlış firma üzerinden pasifleştirme → 404 |
| IntegrationTests | `CompanyDeactivationTests` | Firma kapatılınca bütün admin'leri anında 403, refresh ve giriş 401, token'ları iptal. Yeniden açılınca giriş çalışıyor. Diğer firmalar etkilenmiyor |
| IntegrationTests | `BusTypeApiTests` | Şablon kaydediliyor ve aynen dönüyor. Geçersiz şablon → 422 + hata listesi. Bozuk istek → 400. Ad firma içinde tekil, başka firmada serbest. Koltukların yer değiştirdiği güncelleme. Koltuk ve otobüs sayıları. Kullanılmayan tip siliniyor, kullanılan → 409 |
| IntegrationTests | `BusApiTests` | Plaka normalize ediliyor ve biçimli dönüyor. Geçersiz plaka → 422. Plaka firmalar arası tekil. Güncelleme. Kendi plakasını koruyan güncelleme çakışma değil. Eksik `IsActive` → 400. Silme |
| IntegrationTests | `FleetIsolationTests` | Başka firmanın tipi ve otobüsü GET/PUT/DELETE'te 404 ve kayıt değişmiyor. Başka firmanın tipiyle otobüs açılamıyor. Listeler yalnızca kendi firmasını gösteriyor. Yolcu firma uçlarında 403. Başka firmanın `company_id`'siyle imzalanmış token 403 |
| IntegrationTests | `AppDbContextIsolationTests` | Gerçek modelde filtre: `Where` yazılmamış sorgu bile yalnızca kendi firmasını görüyor. Yolcu ve sistem hiçbir şey görmüyor. Filtre bilinçli kapatılınca hepsi görünüyor. Rolü CompanyAdmin olmayan birinin `company_id`'si işe yaramıyor |
| IntegrationTests | `MigrationUpgradeTests` | Faz 1 şemasındaki veritabanı, `AspNetUsers` tablosu yeniden kurulurken kullanıcısını ve refresh token'ını kaybetmiyor |
| IntegrationTests | `ErrorHandlingTests` (+1) | Unique index ihlali → `409 concurrency_conflict` |

**Faz 1 testlerinde yapılan değişiklik:** `ApplicationUser.CompanyId` artık gerçek bir firmaya bağlanmak zorunda. Bu yüzden testlerde rastgele `companyId` kullanmak yerine önce test firması oluşturuluyor (`AuthTestHelpers.CreateCompanyAsync`). Davranış testlerinin hiçbiri değişmedi.

**Elle doğrulama (smoke):** API geçici bir veritabanı, geçici bir imza anahtarı ve geçici bir seed parolasıyla çalıştırıldı:
- PlatformAdmin girişi, firma oluşturma ve admin oluşturma çalıştı. Admin girişinde `company_id` doğru geldi.
- 39 koltuklu 2+1 otobüs tipi oluştu. `34 smk 123` plakası `34 SMK 123` olarak kaydedildi.
- Bozuk şablon `422 invalid_seat_layout` ve hata listesi döndü.
- PlatformAdmin firma ucunda 403 aldı. Firma kapatılınca admin'in elindeki token anında 403 aldı.
- OpenAPI belgesinde Bearer şeması ve 14 uç görünüyor.

## Varsayımlar

1. **Admin uçları:** Plan §8'de yalnızca `POST .../admins` vardı. Listeleme (`GET .../admins`), pasifleştirme ve yeniden etkinleştirme (`POST .../admins/{userId}/deactivate|activate`) eklendi. §3 "pasifleştirir" diyor.
2. **Pasif firmaya admin eklenemez** (`409 company_inactive`). Firmalar silinmez, yalnızca pasifleştirilir. Plandaki API'de de silme ucu yok.
3. **`NormalizedName` sütunları** (`Company`, `BusType`). Planda yok. "Unique" kuralının büyük/küçük harf duyarsız uygulanması için teknik sütunlar. Türkçe kültürle (`tr-TR`) büyük harfe çevriliyor.
4. **Koltuk şablonu sınırları:** en fazla 80 koltuk, koltuk no 1–99, satır 1–30, sütun 1–9 (§10 girdi sınırları). Koridor boş sütun.
5. **`BusTypeSeat` için ayrı `Id` (Guid).** Planda alan listesi yoktu. Tekillik `(BusTypeId, SeatNumber)` ve `(BusTypeId, Row, Column)` unique index'leriyle sağlanıyor.
6. **Plaka biçimi:** il kodu 01–81, 1–3 Latin harf, 2–5 rakam. Boşluk ve tire yok sayılıyor. DB'de bitişik (`34ABC123`), cevaplarda boşluklu (`34 ABC 123`) tutuluyor.
7. **Başka firmanın otobüs tipine gövdeden referans** (otobüs oluştururken ya da güncellerken) `404` döner. Kaynak sızdırmama kuralıyla tutarlı.
8. **Listeler:** sayfalama yok (firma başına az kayıt). Ada ya da plakaya göre DB sırasıyla dönüyor. SQLite ikili sıralaması kullanıldığı için Ç, Ğ, İ, Ö, Ş, Ü harfleri Z'den sonra gelir.
9. **Eşzamanlı güncellemeler:** `Company`, `BusType` ve `Bus` güncellemelerinde iyimser eşzamanlılık kontrolü yok, son yazan kazanır. Plan `Version` alanını yalnızca `TripSeat` ve `Booking` için istiyor.
10. **Swagger "Authorize":** Belgede global bir Bearer güvenlik gereksinimi tanımlı. Swagger UI token'ı anonim uçlara da gönderir, bu zararsız.

## Bilinen eksikler ve notlar

- **Faz 3'e bırakılan kurallar:**
  - Seferi olan bir otobüs silinemeyecek. Şu an sefer olmadığı için silme koşulsuz.
  - Pasif otobüs yeni sefere atanamayacak.
  - Pasif firmanın seferleri aramada görünmeyecek.
- **Audit yok (Faz 7'de gelecek).** Firma, admin, otobüs tipi ve otobüs değişiklikleri audit'e yazılmıyor. Kullanıcı kararıyla Faz 7'de.
- **Migration uyarısı:** `AddCompaniesAndFleet` uygulanırken EF bir kez `PRAGMA foreign_keys = 0` uyarısı loglar. SQLite yabancı anahtar eklemek için `AspNetUsers` tablosunu yeniden kuruyor ve bu adım transaction dışında çalışıyor. Mevcut verinin korunduğu `MigrationUpgradeTests` ile doğrulandı. Süreç tam bu sırada çökerse migration elle düzeltilmelidir. Geliştirme veritabanı için en kolay yol `App_Data`'yı silip yeniden başlatmak.
- **Policy'nin bedeli:** CompanyAdmin uçları istek başına bir `EXISTS` sorgusu yapıyor. Ders projesi ölçeğinde önemsiz. Gerekirse kısa süreli bir önbellek eklenebilir.
