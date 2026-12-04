# Faz 8 — Cila

Bu fazda projenin teslime hazır hale getirilmesi hedeflendi: Development'ta kendiliğinden yüklenen demo verisi, son haliyle README ve demo senaryosu, bilinen eksikler listesi. Bunlara ek olarak önceki fazlarda not edilen iki küçük kusur düzeltildi.

## Faz başında alınan kararlar

PLAN.md Faz 8 bölümü demo seed'in yalnızca Development'ta çalışmasını istiyor ama nasıl çalışacağını söylemiyor. Faz başında üç karar soruldu:

1. **Seed nerede çalışır?** Seçilen: **sunucu tarafı seed.** API açılırken, yalnızca Development'ta, ayar açıkken ve veritabanında hiç firma yokken bir kez çalışır. Veri domain metotlarıyla üretilir. Faz 5'teki `scripts/demo-data.ps1` kaldırıldı.
   - Neden: Betik ayrı bir adımdı, API çalışırken üçüncü bir pencerede çalıştırılması ve iki parola sorması gerekiyordu. Seed ise `dotnet run` ile kendiliğinden gelir ve testle doğrulanabilir.
2. **Demo hesaplarının parolası?** Seçilen: **user-secrets'ta tek parola** (`Seed:Demo:Password`). Bütün demo hesapları bu parolayı kullanır. Ayar yoksa seed loga uyarı yazar ve atlanır. Parola repoda yok (CLAUDE.md güvenlik kuralı).
3. **Kapsam?** Seçilen: **plan + iki küçük düzeltme.** Plandaki maddelere ek olarak, Faz 7'de bilinen eksik olarak not edilen iki madde:
   - toplu seferde çakışan tarihlerin ekranda listelenmesi,
   - dar ekranlarda taşan tablolar (bilet ayrıntısı, sefer listesi, işlem kayıtları).

## Ne yapıldı

**Demo verisi** (`src/BusTicket.Infrastructure/Persistence/Seed/`)

- `DemoCatalog`: Demo veri setini domain fabrikalarıyla kurar. Tarihler "şimdi"ye göre hesaplanır: seferler yarından itibaren 14 gün, her gün çalışır.
  - **Anadolu Ekspres:** `docs/demo.md` senaryosunun firması. Betiğin ürettiği veri aynen korundu: 2+1 Suit (30 koltuk), 06 ABC 101 ve 102, Ankara ⇄ İstanbul seferleri, yarınki 08:30 seferinde 2 (kadın), 6 ve 7 (erkek) dolu.
  - **Ege Yıldızı Turizm:** 2+2 Standart (40 koltuk), iki otobüs, İzmir ⇄ İstanbul ve İzmir ⇄ Ankara.
  - **Karadeniz Hatları:** İki şablon, 2+1 Konfor (39 koltuk) ve 2+2 Ekonomi (44 koltuk). Üç otobüs. Ankara ⇄ Trabzon ve Ankara → İstanbul 12:00. Bu sonuncusu sayesinde arama iki firmanın seferini yan yana gösterir.
  - **Hesaplar:** Her firmaya bir firma yöneticisi. İki yolcu: `yolcu@example.com` iki onaylı rezervasyonla, `doluluk.yolcusu@example.com` dolu koltuklar için.
  - Toplam: 3 firma, 4 otobüs tipi, 7 otobüs, 140 sefer, 5 hesap, 3 rezervasyon (6 bilet).
- `DemoDataSeeder`: Kataloğu yükler.
  - Sırasıyla şunlara bakar: ortam Development değilse (`NotDevelopment`), `Seed:Demo:Enabled` kapalıysa (`Disabled`), parola yoksa (`PasswordMissing`), veritabanında firma ya da demo e-postalı bir hesap varsa (`DatabaseNotEmpty`). Bu durumlarda hiçbir şey yazmaz.
  - Her şey tek transaction'da yazılır: önce firma, filo ve seferler, sonra `UserManager` ile hesaplar, en son rezervasyonlar.
  - Rezervasyonlar `BookingService`'in satın alma adımlarıyla aynı domain çağrılarıyla kurulur. Ödeme ağ geçidi çağrılmaz.
  - Identity hatasında yalnızca hata kodları mesaja yazılır, parola asla yazılmaz.
- `DemoSeedOptions` (`Seed:Demo`): `Enabled` ve `Password`. `appsettings.Development.json` içinde `Enabled: true`.
- `DependencyInjection.InitializeDatabaseAsync`: `IdentitySeeder`'dan sonra `DemoDataSeeder`'ı çağırır.
- `scripts/demo-data.ps1` silindi, `scripts/` klasörü kalmadı.

**Toplu seferde çakışan tarihler** (`src/BusTicket.Web/Api/`)

- `ApiException.Dates`: cevaptaki `conflictingDates` ya da `pastDates` uzantısını okur. Geçersiz değerler atlanır, tarihler sıralanır.
- `ErrorMessages.For`: tarihleri `(Tarih: 23.12.2026, 25.12.2026)` olarak metnin sonuna ekler. En çok 10 gün yazar, fazlası için "ve N gün daha" der.
- Sunucu bu bilgiyi Faz 3'ten beri gönderiyordu. Değişiklik yalnızca istemcide. Tek sefer formu ve geçmiş tarih hatası (`departure_in_past`) da aynı yoldan tarihleri gösterir.

**Dar ekran** (`src/BusTicket.Web/wwwroot/css/app.css`)

- `stack-on-mobile`: 600 pikselin altında tablo satırları "başlık değer" satırlarından oluşan kartlara dönüşür. Başlıklar hücrelerin `data-label` özelliğinden gelir. İşlem düğmeleri kartın sağ altındadır. Tablo başlık satırı görsel olarak gizlenir, ekran okuyucular için kalır.
- Uygulamadaki bütün tablolara uygulandı. Planlanan üç tabloya (bilet ayrıntısı, firmanın sefer listesi, işlem kayıtları) ek olarak otobüsler, otobüs tipleri, tamamlanmayan işlemler, firmalar ve firma yöneticileri tabloları da aynı şekilde taşıyordu.
- Üst çubuk da telefonda taşıyordu: 375 piksellik ekranda sayfa 487 piksel genişliğe çıkıyor, kullanıcının adı kesiliyordu. `appbar-action` sınıfıyla dar ekranda düğmelerde yalnızca simge görünür. Metin `font-size: 0` ile gizlenir, böylece erişilebilir ad olarak kalır.

**Belgeler**

- `README.md`: demo verisi bölümü yeniden yazıldı (ne zaman yüklenir, firmalar ve hesaplar tablosu), `Seed:Demo:Password` sırrı ve komutu eklendi, betik ve `scripts/` kaldırıldı, dar ekran notu eklendi, bütün fazlar tamamlandı olarak işaretlendi.
- `docs/demo.md`:
  - Hazırlık bölümü seed'e göre yazıldı.
  - Arama artık üç sefer listeler, sefer iptalinden sonra iki sefer kalır.
  - Toplu sefer çakışmasında tarih listesi bekleniyor.
  - Yeni "Dar ekran" bölümü (17) eklendi.
- `docs/known-issues.md` (yeni): faz raporlarındaki eksiklerden hâlâ geçerli olanların listesi.
- `docs/architecture.md`: açılış sırası ve demo verisi, dar ekran ve hata metnindeki tarih listesi, testlerin ortamı.

## Uçtan uca iz 1: API açılırken demo verisinin yüklenmesi

1. **Açılış:** `src/BusTicket.Api/Program.cs` içinde `await app.Services.InitializeDatabaseAsync();` çağrılır. Bu, istekleri dinlemeye başlamadan önce olur.
2. **Sıra:** `DependencyInjection.InitializeDatabaseAsync` (Infrastructure) bir DI scope açar.
   - `DatabaseInitializer.InitializeAsync`: WAL modunu açar ve migration'ları uygular.
   - `IdentitySeeder.SeedAsync`: rolleri ve ilk PlatformAdmin'i oluşturur.
   - `DemoDataSeeder.SeedAsync`.
3. **Kapı:** `DemoDataSeeder` `IHostEnvironment.IsDevelopment()`, `DemoSeedOptions.Enabled` ve `Password` değerlerine bakar. Sonra `db.Companies.AnyAsync()` ve demo e-postalarıyla `db.Users` sorgulanır.
4. **Domain:** `DemoCatalog.Build(clock.UtcNow)` veriyi kurar:
   - `Company.Create`
   - `BusType.Create`: `SeatLayout.EnsureValid` ile doğrulanır.
   - `Bus.Create`: plaka `PlateNumbers.Normalize` ile doğrulanır.
   - `TripSchedule.Generate`: `RecurringSchedule` ile, geçmiş tarih reddedilir.
   - `Trip.Schedule`: otobüs tipinin koltukları `TripSeat` olarak kopyalanır.
5. **Yazma, 1. adım:** transaction açılır, `db.Companies/BusTypes/Buses/Trips.AddRange`, `SaveChangesAsync`.
   - `AuditSaveChangesInterceptor` aynı `SaveChanges` içinde firma, otobüs tipi, otobüs ve sefer kayıtlarını yazar.
   - `ICurrentUser` istek dışında boştur, bu yüzden kayıtların `UserId` ve `IpAddress` alanları `null` olur ve arayüzde "Sistem" görünür.
   - `AuditCompanyResolver` her kaydı verinin firmasına bağlar.
6. **Hesaplar:** `UserManager.CreateAsync(user, Seed:Demo:Password)` ve `AddToRoleAsync` çağrılır. Firma yöneticisinin `CompanyId` alanı doludur. Bunlar da aynı transaction içindedir.
7. **Rezervasyonlar:** `AddConfirmedBooking`:
   - `SeatSelectionPolicy.Evaluate`: yan koltuk kuralını denetler. Bozuk demo verisi exception fırlatır.
   - `BookingRequestHash.Compute` ve `Booking.Start`.
   - `SeatClaims.Claim`: koltuklar `Pending` olur, komşunun sürümü artar.
   - `Booking.Confirm`: PNR `IPnrGenerator` ile üretilir, bilet taslakları oluşur.
   - `TripSeat.MarkSold`.
   - `Payment.Succeeded`, ödemenin referansı `seed_ch_…` olur.
8. **Bitiş:** `SaveChangesAsync`, rezervasyon ve bilet kayıtları da audit'e düşer. Sonra `CommitAsync` ve tek satır log: `Demo data loaded: 3 companies, 140 trips, 5 accounts, 3 bookings`. Hata olursa transaction commit edilmeden kapanır ve hiçbir şey kalmaz.

## Uçtan uca iz 2: toplu seferde çakışan tarihler

1. **Arayüz:** `Pages/CompanyPanel/BulkTrips.razor` → `SaveAsync` → `BusTicketApi.CreateTripsBulkAsync` → `POST api/company/trips/bulk` (`AuthMessageHandler` Bearer token ekler).
2. **Controller:** `CompanyTripsController.CreateBulk` (`[Authorize(Policy = Policies.CompanyAdmin)]`) → `ITripService.CreateBulkAsync`.
3. **Servis:** `TripService.CreateBulkAsync`:
   - `TripSchedule.Generate` slotları üretir.
   - `EnsureNoConflictsAsync` aynı otobüsün planlı seferlerini sorgular ve `TripSchedule.FindConflicts` ile çakışan yerel günleri bulur.
   - Çakışma varsa `AppException.Conflict(bus_schedule_conflict, …, { conflictingDates: ["2026-12-05", …] })` fırlatır. Hiçbir şey yazılmaz.
4. **Cevap:** `GlobalExceptionHandler` bunu `409` ProblemDetails'e çevirir: `code` ve `conflictingDates` uzantıları.
5. **İstemci:**
   - `ApiException.FromResponseAsync`: `Code = bus_schedule_conflict`, `Dates = [05.12, 06.12, …]`.
   - `ErrorMessages.ForException` → `For`: "Otobüsün bu saatlerde başka bir seferi var. (Tarih: 05.12.2026, 06.12.2026, …)".
   - `BulkTrips.razor` metni kırmızı uyarıda gösterir.

## Kararlar ve nedenleri

- **Seed, domain fabrikalarını kullanır, SQL ya da API çağrısı değil.** Böylece demo verisi API'nin kurallarına uymak zorunda kalır. Örneğin bozuk bir koltuk düzeni ya da yan koltuk kuralını çiğneyen bir rezervasyon açılışta hata verir. API'yi HTTP ile çağırmak (betiğin yaptığı) açılışta mümkün değildi, çünkü sunucu henüz dinlemiyor.
- **Satın alma servisi çağrılmaz, adımları tekrarlanır.** `BookingService.PurchaseAsync` oturum açmış kullanıcı (`ICurrentUser`), idempotency anahtarı ve ödeme ağ geçidi bekler. Seed'de bunların hiçbiri yok. Adımlar aynı domain çağrılarıyla yapılır ve seed'in testi sonucun gerçek bir satın almayla aynı olduğunu doğrular: onaylı, ödenmiş, biletler geçerli, koltuklar satılmış.
- **Ortam kontrolü seeder'ın içinde.** `InitializeDatabaseAsync` seeder'ı her ortamda çağırır, karar seeder'dadır. Böylece kapı birim olarak test edilebilir. Ayrıca `Seed:Demo:Enabled` Development dışında açık bırakılmışsa uyarı loglanır.
- **"Boş veritabanı" = firma yok ve demo e-postası yok.** Sadece firmaya bakmak yetmezdi. Birisi `yolcu@example.com` ile üye olmuşsa hesap oluşturma Identity'de patlar ve API açılmazdı.
- **Dar ekranda CSS ile kart görünümü.** `MudTable`'ın kendi kırılma noktası vardır ama altı sayfanın tablolarını `MudSimpleTable`'dan `MudTable`'a taşımak gerekirdi. Aynı sonuç birkaç CSS kuralı ve `data-label` özellikleriyle alındı, bileşen mantığına dokunulmadı.
- **Tarih listesi en çok 10 gün.** 90 günlük bir toplu sefer onlarca gün çakışabilir. İlk on gün sorunu göstermeye yeter.

## Eklenen paketler

Yok.

## Testler

Toplam **689 test**: 222 birim, 262 entegrasyon, 205 Web. Faz 7'de 669 testti. 0 uyarı, hepsi yeşil.

| Proje | Test sınıfı | Kanıtladığı |
|---|---|---|
| IntegrationTests | `DemoSeedTests` (7) | `DemoSeedApiFactory` API'yi Development ortamında açar. Açılışta 3 firma yükleniyor. 4 otobüs tipi doğru koltuk sayılarıyla. 7 otobüs. 140 sefer, yarından başlayıp 14. günde bitiyor. **Hiçbir otobüsün iki seferi çakışmıyor.** Ankara → İstanbul araması iki firmanın üç seferini doğru saat, fiyat ve boş koltukla veriyor. Koltuk haritasında dolu koltuklar ve yan koltuk kısıtları doğru. Beş hesabın hepsi ayardaki parolayla giriş yapıyor, doğru rol ve firmayla. Firma yöneticisi kendi 42 seferini görüyor. Yolcunun iki rezervasyonu onaylı, PNR biçimi doğru, ödemeleri tutarla eşleşiyor. Seed kayıtları "Sistem" olarak, firmaya bağlı yazılıyor. **İkinci çalıştırma hiçbir şey değiştirmiyor** |
| IntegrationTests | `DemoSeedGateTests` (9) | Test ortamı demo verisi yüklemiyor. Testing ve Production'da ayar açık olsa bile çalışmıyor. Ayar kapalıysa çalışmıyor. Parola yoksa ya da boşsa çalışmıyor. Firması olan veritabanına dokunmuyor. Bir demo e-postası alınmışsa dokunmuyor. **Yarıda kalan seed hiçbir şey bırakmıyor** (firma, sefer ve audit kaydı yok) ve hata mesajı parolayı içermiyor |
| Web.Tests | `ApiExceptionTests` (+2) | `conflictingDates` ve `pastDates` okunuyor, sıralanıyor. Geçersiz değerler atlanıyor. JSON olmayan gövdede tarih yok |
| Web.Tests | `ErrorMessagesTests` (+2) | Çakışan günler Türkçe tarihle listeleniyor. 10 günden fazlası "ve N gün daha" ile kısaltılıyor |

**Testin gerçekten başarısız olabildiğinin kanıtı (§11 yöntemi):**

- **Ortam kapısı:** `DemoDataSeeder` içindeki `if (!environment.IsDevelopment())` geçici olarak devre dışı bırakıldı. `The_seed_runs_only_in_Development_…` testinin Testing ve Production satırları kırmızı oldu. Kod geri alınınca yeşile döndü.
- **Transaction:** `BeginTransactionAsync`/`CommitAsync` geçici olarak kaldırıldı. `A_failed_seed_leaves_nothing_behind_…` kırmızı oldu: hesap oluşturma parolayı reddettiğinde firmalar ve seferler veritabanında kalmıştı. Geri alınınca yeşile döndü.

**Tarayıcıda elle doğrulama.**

- API boş bir veritabanıyla, Development ortamında ve `Seed:Demo:Password` ortam değişkeniyle başlatıldı. Logda `Demo data loaded: 3 companies, 140 trips, 5 accounts, 3 bookings` göründü. Web 5091 portunda, Claude'un yerleşik tarayıcısında açıldı.
- **Yolcu (`yolcu@example.com`):** Biletlerim'de iki rezervasyon göründü: Ege Yıldızı Turizm İzmir → İstanbul ve Karadeniz Hatları Ankara → Trabzon.
- **Bilet ayrıntısı, 375 piksel:**
  - Önce: tablo 642 piksel genişliğindeydi ve kendi içinde yana kayıyordu, PDF ve İptal düğmeleri görünmüyordu. Sayfa üst çubuk yüzünden 487 piksele taşıyordu.
  - Sonra: sayfa 375 piksel. Her bilet bir kart oldu, düğmeler sağ altta. Üst çubukta yalnızca simgeler kaldı, hesap menüsü açılıyor.
- **Firma yöneticisi (`firma.yonetici@example.com`), 375 piksel:**
  - Seferler, otobüsler (önce 526 piksel), otobüs tipleri (önce 413 piksel), işlem kayıtları ve toplu sefer sayfalarında yana kayma yok.
  - İşlem kayıtlarında seed kayıtları "Sistem" olarak görünüyor.
- **Platform yöneticisi, 375 piksel:** Firmalar, firma ayrıntısındaki yöneticiler ve bütün kayıtlar sayfalarında yana kayma yok.
- **Masaüstü genişliği:** tablolar eskisi gibi sütunlu, üst çubukta metinler görünüyor.
- **Toplu sefer:** 06 ABC 101 ile Ankara → İzmir 09:00 seçildi. Günler Çarşamba ve Cuma dışında hepsi, tarih aralığı yarından 30 gün sonrasına kadar. Oluşturma şu metinle reddedildi: "Otobüsün bu saatlerde başka bir seferi var. (Tarih: 05.12.2026, 06.12.2026, 07.12.2026, 08.12.2026, 10.12.2026, 12.12.2026, 13.12.2026, 14.12.2026, 15.12.2026, 17.12.2026)". Bunlar demo seferleriyle çakışan seçili günlerin tamamı. Çarşamba ve Cuma (9, 11, 16 ve 18 Aralık) listede yok.

## Varsayımlar

1. **Demo firma ve kişi adları uydurmadır.** E-postalar örnekler için ayrılmış `example.com` alanındadır.
2. **Demo hesaplarının parolası en az 10 karakter olmalıdır** (Identity kuralı). Daha kısa bir parola açılışta Identity hata koduyla (`PasswordTooShort`) durdurur. Uyarıyla geçmek yerine durmayı seçtim, çünkü yanlış ayar sessizce yarım veri bırakmasın. Transaction sayesinde hiçbir şey yazılmaz.
3. **Demo verisi PlatformAdmin içermez.** PlatformAdmin, ayrı ayarlarla (`Seed:PlatformAdmin:*`) her ortamda oluşturulmaya devam eder.
4. **Ödeme referansı `seed_ch_<guid>`.** Sahte ağ geçidinin `fake_ch_` öneki yerine seed'den geldiği belli olsun diye. Sefer iptalinde iade, sahte ağ geçidiyle her referans için çalışır.
5. **Seed'in idempotency anahtarları `demo-seed-1..3`.** Kullanıcı başına tekil olduğu için çakışmaz.
6. **Demo senaryosunun verisi korunmuştur.** `docs/demo.md` adımlarındaki koltuk numaraları, fiyatlar ve sayılar (27/30, 6 bilet, ₺3.900) değişmedi. Yalnızca arama sonucu artık Karadeniz Hatları'nın 12:00 seferini de içerir.
7. **Dar ekran sınırı 600 piksel** (MudBlazor'ın "sm" kırılma noktası). Tablet ve üstü sütunlu görünümde kalır.
8. **Üst çubuk metni `font-size: 0` ile gizlenir,** `display: none` ile değil. Böylece ekran okuyucu düğmenin adını okumaya devam eder. Düğmelerde ayrıca `aria-label` gerekmedi.

## Bilinen eksikler ve notlar

- Projenin bütün bilinen eksikleri artık tek yerde: [`known-issues.md`](known-issues.md).
- **Demo verisinin tarihleri yükleme gününe göredir.** İki hafta sonra seferler biter. Yenilemek için veritabanı silinip API yeniden başlatılır.
- **Seed yalnızca boş veritabanında çalışır.** Var olan bir geliştirme veritabanına demo verisi eklenmez. Bu kasıtlıdır: kullanıcının verisiyle karışmasın.
- **Dar ekranda tablo semantiği.** Kart görünümünde tarayıcılar tablo yapısını erişilebilirlik ağacından çıkarır. Ekran okuyucu her değerin başlığını `data-label` metninden okur.
- **Tarayıcı aracındaki menü tıklaması.** Elle doğrulamada MudBlazor menüsünün öğeleri tarayıcı aracının referansıyla tıklanamadı (açılır pencere konumu araç tarafından ekran dışı ölçüldü). Menü ekranda doğru açılıyor ve çalışıyor. Bu bir uygulama hatası değil, doğrulama sırasında oturum yerel depolama temizlenerek kapatıldı.
