# BusTicket — Aktarmalı Seferler geliştirme planı

**Tarih** 9 Aralık 2026 · **Baz** `ea5aba54bbbea315efc46b74045b41f1d8b5f644` · **Önerilen dal** `feat/connecting-trips`

## 1. Özet ve doğrulanan mimari

İlk teslim **Aşama A, tek aktarmalı sefer arama ve karşılaştırma**. Yolcu, kalkış ve varış illerini ve seyahatin başlangıç gününü girer. Ayrı arama sayfası, tarifesi ve boş koltuğu bulunan iki gerçek seferi, aktarma ilini ve yolculuk toplamlarını gösterir. Mevcut veriler bu okuma özelliği için yeterli. Satın alma fizibilitesi §7'de değerlendirilmiştir ve ilk teslim için ayrı tutulur.

| Kaynak | Bu plan için doğrulanan davranış |
| --- | --- |
| `BusTicket.slnx`, `src/BusTicket.Web/BusTicket.Web.csproj`, `src/BusTicket.Api/Program.cs:8` | Ayrı Blazor WebAssembly ve ASP.NET Core uygulamaları, ortak Contracts, Application ve Domain katmanları, EF Core/SQLite. API varsayılan olarak yetki ister, herkese açık controller'lar `AllowAnonymous` kullanır. |
| `src/BusTicket.Domain/Trips/Trip.cs:107`, `TripSchedule.cs:37`, `src/BusTicket.Domain/Locations/City.cs:18` | Sefer tek araç, tek firma ve iki ayrı il kimliği taşır. Kalkış ve varış UTC olarak saklanır, varış kalkıştan sonradır. Zamanlama varışı kalkış ve süreyle üretir. İl kimliği plaka kodudur. Terminal, ara durak, gerçekleşen varış veya aktarma garantisi verisi yoktur. |
| `src/BusTicket.Api/Controllers/TripControllers.cs:26`, `src/BusTicket.Application/Trips/TripSearchService.cs:24` | `GET /api/trips` tek güzergâh ve İstanbul takvim günü alır. Kalkış zamanı ve `TripId` ile sıralar, sunucuda `Skip/Take` uygular. Satılabilirlik koşulu planlı sefer, kalkışın gelecekte olması ve aktif firmadır. Liste dolu seferi de boş koltuk sayısı sıfır olarak döndürebilir. `GET /api/trips/{id}/seats` aynı sefer görünürlüğünü kullanır. |
| `src/BusTicket.Application/Trips/TripSearchService.cs:44`, `src/BusTicket.Domain/Trips/TripSeat.cs:54`, `src/BusTicket.Domain/Bookings/SeatSelectionPolicy.cs:34` | Boş sayısı `TripSeatStatus.Available` satırlarından gelir. `Pending` ve `Sold` doludur. Boş görünen koltuk için komşu koltuk kuralı, yolcu bilgileri ve eşzamanlı satış ayrıca belirleyicidir. |
| `src/BusTicket.Domain/Common/TurkeyTime.cs:29`, `src/BusTicket.Infrastructure/Persistence/Conventions/{UtcDateTimeConverter,KurusConverter}.cs`, `src/BusTicket.Web/Ui/Display.cs:13` | İstanbul günü UTC yarı açık aralığına çevrilir. SQLite UTC `DateTime` ve kuruş olarak saklanan para kullanır. Web tarih ve saatleri İstanbul'a, parayı Türkçe biçime çevirir. |
| `src/BusTicket.Web/Pages/Search.razor:95`, `src/BusTicket.Web/Components/SearchForm.razor:107`, `src/BusTicket.Web/Api/BusTicketApi.cs:21` | Mevcut form `/seferler?kalkis=…&varis=…&tarih=…` rotasına gider. Sonuç sayfası kendi sayfalanmış çağrısını yapar. `BusTicketApi` partial sınıfı, `QueryString`, `CityCache`, `RouteLine` ve `CompanyTag` bağımsız sayfada kullanılabilir. |
| `src/BusTicket.Contracts/Bookings/BookingContracts.cs:44`, `src/BusTicket.Application/Bookings/BookingService.cs:44`, `src/BusTicket.Application/Tickets/TicketService.cs:38` | Bir satın alma bir `TripId` ve bir rezervasyon/PNR üretir. Koltuk, ödeme, iptal/iade ve PDF akışları bu sefer ve biletlere bağlıdır. Ayrıntı §7'de. |

`README.md`'deki sefer araması ve kurulum, `PLAN.md` §5.6, §6, §11 ve §14, `docs/architecture.md` ile `docs/known-issues.md` güncel kaynakla karşılaştırıldı. PLAN §14'te kapsam dışı bırakılan **ara duraklı güzergâh**, tek bir seferin içine durak eklemektir. Aktarmalı arama iki bağımsız, mevcut sefer kaydını birleştirir. Tarife ve demo örnekleri kaynak koddan doğrulandı.

## 2. Git durumu ve yalıtım

- `git status --short --branch --untracked-files=all` yalnızca `## main...origin/main` döndürdü. Mevcut checkout temiz, tek worktree var.
- `HEAD`, yerel `origin/main` ve `codex/passenger-booking-pnr-search` aynı `ea5aba5` commit'ini gösterdi. `HEAD...origin/main` farkı `0 0`. Önceki PNR dosyaları güncel checkout'ta görünmüyor. Yerel dal referansı mevcut. Planın dayanağı bu oturumda incelenen temiz `main` checkout'udur.
- `origin` beklenen GitHub deposuna bağlı. Buradaki karşılaştırma yerel takip referansıyla yapıldı. Uzak sunucuda sonradan yayınlanmış commit olup olmadığı bu karşılaştırmanın kapsamı dışında.
- `feat/connecting-trips` yerelde boş ve geçerli bir ad. Bu taslak repo dışında teslim edilir. Kullanıcı onayından sonra hedef dal veya worktree içindeki konumu `docs/phases/connecting-trips/plan.md`.

### Developer için normal dal, önerilen yol

Depo kökünden, yalnız kullanıcı uygulama oturumunu elle başlattıktan sonra çalıştır. Kullanıcının onayladığı baz değiştiyse kaynak noktalarını tekrar doğrula. Durum kirliyse mevcut dosyaları koruyarak aşağıdaki worktree seçeneğini kullan.

```powershell
git status --short --branch --untracked-files=all
git worktree list
$base = git rev-parse --verify refs/remotes/origin/main
if ($LASTEXITCODE -ne 0) { throw 'Yerel origin/main bulunamadı.' }
if ((git branch --show-current) -ne 'main') { throw 'Önce çalışma dalını doğrulayın.' }
if ((git rev-parse HEAD) -ne $base) { throw 'main ve yerel origin/main farklı.' }
$changes = git status --porcelain=v1 --untracked-files=all
if ($LASTEXITCODE -ne 0 -or $changes) { throw 'Checkout temizliği doğrulanamadı.' }
if (git branch --list 'feat/connecting-trips') { throw 'Önerilen dal mevcut, durumunu inceleyin.' }
git switch --no-track -c feat/connecting-trips $base
if ($LASTEXITCODE -ne 0) { throw 'Dal oluşturulamadı.' }
git status --short --branch
```

### Developer için alternatif worktree

Mevcut checkout ayrı tutulacaksa veya üzerinde kullanıcıya ait değişiklikler varsa, depo kökünden aynı bazın ayrı bir worktree'si açılabilir. İki yöntemden yalnızca biri uygulanır.

```powershell
$base = git rev-parse --verify refs/remotes/origin/main
if ($LASTEXITCODE -ne 0) { throw 'Yerel origin/main bulunamadı.' }
$checkout = Join-Path $env:USERPROFILE '.codex\worktrees\connecting-trips\c--otob-s'
git worktree list
if (git branch --list 'feat/connecting-trips') { throw 'Önerilen dal mevcut, durumunu inceleyin.' }
if (Test-Path -LiteralPath $checkout) { throw 'Hedef worktree yolu kullanımda.' }
git worktree add -b feat/connecting-trips $checkout $base
if ($LASTEXITCODE -ne 0) { throw 'Worktree oluşturulamadı.' }
git -C $checkout status --short --branch
```

Worktree kullanılırsa Developer, checkout yolunu Codex chat'ine bağlar. Seçilen checkout kökünde ve dal doğrulandıktan sonra rapor şu şekilde aktarılabilir.

```powershell
$sourcePlan = Join-Path $env:USERPROFILE '.codex\artifacts\BusTicket-connecting-trips\docs\phases\connecting-trips\plan.md'
$targetPlan = 'docs\phases\connecting-trips\plan.md'
if ((git branch --show-current) -ne 'feat/connecting-trips') { throw 'Hedef dalı doğrulayın.' }
if (!(Test-Path -LiteralPath $sourcePlan -PathType Leaf)) { throw 'Dış plan dosyası bulunamadı.' }
if (Test-Path -LiteralPath $targetPlan) { throw 'Hedefte mevcut plan var, önce içeriği inceleyin.' }
[void][System.IO.Directory]::CreateDirectory((Join-Path (Get-Location).Path (Split-Path $targetPlan)))
[System.IO.File]::Copy($sourcePlan, (Join-Path (Get-Location).Path $targetPlan), $false)
```

## 3. Ekip sahipliği

| İzole çalışma alanı | Ekip koordinasyonu gereken yüzey |
| --- | --- |
| Yeni sözleşme, Application arama servisi ve eşleştirme, bağımsız public controller, Web API partial dosyası, bağımsız Razor sayfası ve yeni testler | `src/BusTicket.Api/Program.cs` içinde tek DI çağrısı eklenecek. Bu ortak başlangıç dosyasının aynı satırlarında paralel değişiklik varsa önceden koordinasyon yapılır. |
| Var olan `TurkeyTime`, `IClock`, `IApplicationDbContext`, `CityCache`, `CitySearch`, `QueryString`, `Display` ve şablon bileşenlerini çağırma | `TripSearchService.cs` içindeki özel ortak koşulları taşımak, `/seferler` veya giriş formunu düzenlemek, ana menüye link eklemek ve ortak CSS değişikliği ekip kararı gerektirir. |
| Testlere özel geçici SQLite ve yeni fixture | `MyBookings.razor`, yolcu ve sefer filtreleri, CompanyAdmin, PlatformAdmin, şirket/filo, `BookingService`, ödeme, iptal, DB modeli, migration'lar ve demo seeder ekip sahipliğindedir veya paylaşılandır. Aşama A değişiklik listesi bu dosyaları içermez. |

## 4. Aşama A gereksinimleri ve kabul edilen varsayımlar

- A, B, C farklı illerdir. `A→B` ve `B→C` farklı `TripId`'lere sahip mevcut iki seferdir. B, ilk varış ve ikinci kalkış il kimliklerinin eşitliğinden belirlenir. Aynı veya farklı şirketler kabul edilir.
- Seçilen gün **ilk kalkışın İstanbul günü**. Birinci kalkış gün başı dahil, ertesi gün başı hariç. İkinci kalkış ayrı gün veya gece yarısından sonra olabilir. İki ayak da sorgu anında henüz kalkmamış, `Scheduled`, aktif firmaya ait ve en az bir `Available` koltuklu olmalıdır. Tam kalkış anı geçmiş kabul edilir.
- Mevcut doğrudan satış tanımı, aktif firmayı denetler. Aracın sonradan pasife alınması yeni sefer atamasını engeller. Mevcut arama ve satın alma, planlanmış seferde `Bus.IsActive` denetimi yapmıyor. **Öneri**, Aşama A'da mevcut satış tanımını kullanmak. Kullanıcı “pasif araç”ı da kapsamda istiyorsa, Aşama A için ayrı koşul ve parity farkı ekipçe onaylanmalıdır. Kanıt `Trip.cs:114`, `BusService.cs:61`, `Pages/CompanyPanel/Buses.razor:50`, `TripSearchService.cs:79` ve `BookingService.cs:138`.
- `second.DepartureUtc - first.ArrivalUtc` önerilen **30–360 dakika**, iki sınır dahil. Bu değerler ürün varsayımıdır ve onay gerektirir. Tek sunucu ayar bölümü `ConnectingTrips`. Başlangıç doğrulaması `1 <= MinimumTransferMinutes <= MaximumTransferMinutes <= 1440`. Kullanıcı istekleri bu ayarları değiştiremez. Bir dakikadan kısa veya 24 saat üstü aktarmalar bu teklifin dışındadır.
- Kişi başı toplam fiyat iki `Trip.Price` değerinin `decimal` toplamı. Toplam yolculuk ikinci varış eksi ilk kalkış ve beklemeyi kapsar. İki firmanın fiyatları mevcut TRY fiyatlarıdır. Koltuk adedi iki ayak için ayrı gösterilir. Bu veri anonim arama anındaki envanterdir. Cinsiyet/yan koltuk kuralları ve aynı anda satın alma, kişiye özel uygunluğu belirlemeye devam eder.
- Kartlarda il düzeyinde bağlantı gösterilir, terminal ve gecikme verisi olmaması nedeniyle aktarma garantisi verilemez. Arama ve sonuç karşılaştırma giriş gerektirmez. Aşama A'nın tamamlanması için iki bilete birden satış akışı gerekmez.

## 5. Algoritma ve veri akışı

```mermaid
flowchart LR
    UI["/aktarmali-seferler · Blazor"] --> Client["BusTicketApi.ConnectingTrips"]
    Client -->|"Anonim GET · A, C, ilk tarih"| API["ConnectingTripsController"]
    API --> Service["ConnectingTripSearchService · IClock"]
    Service -->|"En fazla iki sınırlı aday projeksiyonu"| DB["EF Core · SQLite · Trips / Cities / Companies / TripSeats"]
    DB --> Service
    Service --> Match["ConnectingTripMatcher · UTC aralıkları ve şehir eşitliği"]
    Match --> Page["Sıralı ve sayfalanmış ConnectingJourneyDto"]
    Page --> UI
```

**Önerilen yöntem**, SQLite'ta iki sınırlı aday sorgusu ve C#'ta zaman aralığı eşleştirmesi. İlk sorgu A'dan çıkan, C dışında bir ile giden uygun seferleri gün aralığında getirir. İkinci sorgu B adaylarından C'ye giden uygun seferleri, birinci seferlerin gerçek varışlarına göre hesaplanan genel UTC penceresinde getirir. Özel `BookableTrips` metodunun üç koşulu yeni sorguya dar biçimde yansıtılır. Ortaklaştırma için mevcut servise müdahale gerekirse sonraki ekip kararıyla yapılır. Bu ayrışma, mevcut sefer görünürlüğüne karşı entegrasyon testini gerekli kılar.

```text
nowUtc = clock.UtcNow                     // istek başına tek saat örneği
dayStartUtc, dayEndUtc = TurkeyTime.DayRangeUtc(date)
eligible = Trips.AsNoTracking()
    .IgnoreQueryFilters([CompanyIsolation])
    .where(Scheduled && DepartureUtc > nowUtc && Company.IsActive)
    .where(has Available seat)

first = read(eligible where origin = A, destination != A and != C
            and dayStartUtc <= departure < dayEndUtc,
            limit = CandidateLimit + 1)
reject if first overflows
return empty if first is empty

hubs = distinct first.DestinationCityId
lo = minimum first.ArrivalUtc + minTransfer
hi = maximum first.ArrivalUtc + maxTransfer
second = read(eligible where origin in hubs, destination = C
             and lo <= departure <= hi,
             limit = CandidateLimit + 1)
reject if second overflows

deduplicate candidates by TripId
group second by OriginCityId, order each group by DepartureUtc
for each first leg:
    group = secondByOrigin[first.DestinationCityId]
    start = lower_bound(group, first.ArrivalUtc + minTransfer)
    stop  = upper_bound(group, first.ArrivalUtc + maxTransfer)
    for each second leg in [start, stop):
        check cancellation token and reject if result budget is exceeded
        add once per (first.Id, second.Id) with wait, duration and total price

sort results by (second.ArrivalUtc, first.DepartureUtc, first.Id, second.Id)
return exact total and requested Skip/Take page
```

Projeksiyon firma adı, şehir ad/kimlikleri, sefer kimliği, UTC saatler, fiyat ve kullanılabilir koltuk sayısını taşır. Birincil anahtar ve şehir/firma join'leri aday başına tek satır verir. Eşleştirici testlerde tekrarlanan aday kimliği geldiğinde aynı kombinasyonu yine bir kez üretir. Her SQL sorgusunda sonuca kadar envanter sayımı set bazlı yapılır. Sorgular aynı DbContext üzerinde sıralı beklenir. Erken `Take` yalnızca taşmayı algılamak için kullanılır. Bütçe aşılırsa eksik bir başarı sayfası döndürülmez.

### Alternatifler

| Yaklaşım | Sonuç |
| --- | --- |
| İki sınırlı DB sorgusu + C# eşleştirmesi | Tarih ve transfer hesabı açık, birim testi kolay, EF tarih aritmetiği çevirisine bağlılık az. Olağan isteklerde tüm adaylar değerlendirildikten sonra sayfalama. Bellek ve eşleşme bütçesi gerekir. |
| SQL self-join ve tam DB sayfalaması | Daha yoğun çizelgede daha az veri aktarabilir. Tam zaman aralığı, EF Core/SQLite SQL üretimi, tutarlı sıralama ve sorgu planını gerçek provider ile kanıtlamayı gerektirir. İlk yaklaşım yük incelemesini karşılamazsa alternatif. |
| Mevcut `/api/trips` üzerinden tarayıcıda birleştirme | İki şehir şartı ve mevcut sayfalama nedeniyle çok sayıda güzergâh/gün/sayfa çağrısı gerekir. Sonraki gün adaylarını ve zaman penceresindeki tüm eşleşmeleri kaçırma riski vardır. |

## 6. Aşama A tasarımı

`ConnectingTripSearchService`, `IApplicationDbContext`, `IClock` ve `IOptions<ConnectingTripSearchOptions>` ile adayları okur, veri erişim sınırlarını uygular, `ConnectingTripMatcher` ile saf eşleştirme yapar ve sayfayı döndürür. Aday okuması bookings, biletler ve Identity tablolarına erişmez. `IgnoreQueryFilters([QueryFilters.CompanyIsolation])` yalnızca kamuya açık sefer projeksiyonu için kullanılır. Her ayaktaki aktif firma koşulu zorunludur. Public controller ayrı route ve geçici envanter için `NoStore` kullanır. HTTP kesintisi DB çağrılarına ve eşleştirme döngüsüne iptal sinyali olarak taşınır.

`/aktarmali-seferler` bağımsız bir sayfa olarak elle açılır. Türkçe **Nereden**, **Nereye** ve **İlk kalkış tarihi** alanlarını kullanır. `CityCache` ve mevcut tarih biçimleme yeniden kullanılır. Sonuçlar iki ayak ve arada **Aktarma · Ankara · 30 dk** gibi okunur bir satırla verilir. Her ayakta şirket, güzergâh, İstanbul tarih/saatleri ve boş koltuk sayısı görünür. Varış saatine göre sıralama açıkça belirtilir. Gece aktarımında tarih her iki kalkış/varışta görünür. Küçük ekranda ayaklar tek sütuna iner. Yükleme, bağlantı yok, doğrulama, sonuç yok ve arama sınırı aşıldı ayrı Türkçe durumlardır. Yeni arama veya sayfa isteği önceki isteği iptal eder, geç gelen yanıt yeni sonucu değiştiremez. Ana sayfa, menü ve `/seferler` bağlantısı eklemek sonraki entegrasyon kararıdır.

Aşama A'nın kabulü, demo veya izole fixture ile doğru saat ve toplamları gösteren, taşma ve boş sonuçları ayıran çalışan bağımsız arama akışı, mevcut doğrudan arama regresyonu ve §11'deki doğrulamadır.

## 7. Aşama B — iki ayağın birlikte satın alınması

**Bugünkü sınır.** `CreateBookingRequest` bir `TripId` ve 1–5 yolcu taşır. `Booking` bir sefer, PNR ve kullanıcıya bağlı idempotency anahtarı tutar. `PurchaseAsync` ilk işlemde tek seferin koltuklarını `Pending` yapar, komşuların sürümlerine dokunur ve rezervasyonu kaydeder. Ödeme çağrısı DB işlemi dışındadır. Onayda sefer, firma ve koltuklar kilit altında yeniden okunur. Başarısızlık koltukları bırakır. Ödeme başarılı olup onay mümkün olmadığında tazminat iadesi başlatılır. `BookingSweeper` rezervasyon bazında işler. `BookingDto` tek `Trip` projekte eder. `ChargeRequest` booking kimliğini, `Payment` bir booking'i, `Refund` bir ödeme ve gerektiğinde bir bilet kimliğini taşır. `TicketService` sahiplik ve iadeyi tek biletin seferine göre değerlendirir. `TripCancellationService` o seferin biletlerini kendi booking ödemeleri üzerinden iade eder. PDF sefer ve bilet bazındadır.

Kanıt `src/BusTicket.Application/Bookings/BookingService.cs:44,212,384`, `src/BusTicket.Application/Bookings/BookingSweeper.cs:52`, `src/BusTicket.Application/Abstractions/IPaymentGateway.cs:19`, `src/BusTicket.Domain/Bookings/Booking.cs:30`, `src/BusTicket.Infrastructure/Persistence/Configurations/BookingConfigurations.cs:17,67`, `src/BusTicket.Application/Tickets/TicketService.cs:38,155` ve `src/BusTicket.Application/Trips/TripCancellationService.cs:32`.

| Yaklaşım | Etki |
| --- | --- |
| İki ayrı `POST /api/bookings` | İki tahsilat, iki PNR ve ayrı iptal. İkinci ayak dolarsa veya ikinci ödeme reddedilirse ilk bilet kalır. Otomatik ilk bilet iptali kısmi iadeye, sağlayıcı hatasına veya kalkış engeline takılabilir. Bu yöntem yalnızca yolcunun iki bağımsız satın alma yaptığını açıkça seçtiği ayrı bir akışta değerlendirilebilir. |
| Mevcut tek-sefer rezervasyonuna ikinci ayağı ekle | `Booking.TripId`, `BookingDto`, ödeme ilişkisi, sweeper, iptal ve PDF varsayımları değişir. Geriye uyumluluk ve veri geçişi geniş etkilenir. |
| Ayrı üst satın alma işlemi ve iki ayak rezervasyonu | Bir satın alma niyeti, iki ayrı koltuk seçimi, bir idempotency kaydı ve iki ayakta tutarlı durum. Güvenilirlik açısından önerilen adaydır. Kalıcı model, ödeme dağıtımı ve ekip onayı gerekir. |

Önerilen aday, her yolcu için bağımsız iki koltuk seçimini ve fiyatı yeniden doğrular. İki seferi ve transfer koşulunu kontrol eder. Bir kısa SQLite işleminde her iki ayağın koltuklarını ayırıp üst satın alma niyetini kaydeder. Bir ayağın başarısızlığı ilk işlemin tamamını geri alır. Doğrudan satın almayla yarışta mevcut koltuk sürümleri, komşu kuralı ve unique kısıtlar korunur. Üst idempotency anahtarı kullanıcıya bağlıdır ve iki ayak, koltuklar ve yolcu bilgilerinin özetini kapsar. Ödeme, DB işlemi dışında bir üst sağlayıcı referansıyla bir kez yapılır. Onay işlemi iki ayağı kilit altında yeniden doğrular ve ikisini birden onaylar. Ödeme alınmışken onay mümkün olmazsa iki ayak serbest bırakılır ve tekilleştirilmiş tam tazminat kalıcı olarak izlenir. Belirsiz sağlayıcı sonucunda yeni tahsilat kararı mutabakata bağlanır. Üst işlem için süpürme ve geri kazanım gerekir.

Tek tahsilatın iki firmaya/biletlere dağıtımı ve kısmi iadeler, bir ayak iptal edilince diğer ayağın yükümlülüğü, aktarmalı yolculuk referansı, sahiplik ve audit ekip kararıdır. Mevcut `Payment.BookingId` tek booking'e bağlı olduğu için tek ödeme, yeni bir ilişki veya tahsis modeli ister. İki ayak PNR'si ve mevcut bilet başına PDF korunabilecek seçeneklerdir. Aşama B ancak sözleşme, ödeme, iptal ve My Bookings etkileri ayrı incelenip onaylandıktan sonra planlanır.

## 8. Önerilen dosyalar ve sınıflar

| Yol | İçerik |
| --- | --- |
| `src/BusTicket.Contracts/Trips/ConnectingTripContracts.cs` | `ConnectingTripSearchQuery`, `ConnectingTripLegDto`, `ConnectingJourneyDto` ve özelliğe ait arama sınırı hata kodu. |
| `src/BusTicket.Application/Trips/ConnectingTripSearchService.cs` | `IConnectingTripSearchService`, `ConnectingTripSearchService`, iki EF projeksiyonu ve bütçeler. |
| `src/BusTicket.Application/Trips/ConnectingTripSearchOptions.cs` | Transfer sürelerinin varsayılanları ve aralık doğrulaması. |
| `src/BusTicket.Application/Trips/ConnectingTripMatcher.cs` | Saf `ConnectingTripMatcher`, şehir gruplama, ikili arama, tekillik ve sıralama. |
| `src/BusTicket.Api/Controllers/ConnectingTripsController.cs` | Ayrı anonim GET ve API model doğrulaması. |
| `src/BusTicket.Api/Extensions/ConnectingTripsExtensions.cs` | `AddConnectingTrips`, scoped servis ve ayar bağlama + `ValidateOnStart`. |
| `src/BusTicket.Api/Program.cs` | Ortak başlangıçta tek `builder.Services.AddConnectingTrips()` kaydı. |
| `src/BusTicket.Web/Api/BusTicketApi.ConnectingTrips.cs` | `SearchConnectingTripsAsync`. `QueryString.Build`, `QueryString.Day` ve mevcut `GetAsync<T>` kullanımı. |
| `src/BusTicket.Web/Pages/ConnectingTrips.razor` | Bağımsız form, kartlar, durumlar ve sayfalama. Gerekirse kart işaretlemesi `src/BusTicket.Web/Components/ConnectingJourneyCard.razor` altında ayrılır. |
| `tests/BusTicket.UnitTests/Trips/ConnectingTripMatcherTests.cs`, `tests/BusTicket.IntegrationTests/Trips/ConnectingTripSearchTests.cs` | Eşleştirme ve gerçek HTTP/SQLite. Ortak test altyapısı mevcut yardımcılar üzerinden kullanılır. |

## 9. Önerilen API sözleşmesi

```http
GET /api/connecting-trips?originCityId=61&destinationCityId=34&date=2026-12-10&page=1&size=20
```

| Alan | Sözleşme |
| --- | --- |
| `originCityId`, `destinationCityId` | Zorunlu farklı `int` iller, 1–81. Referans veri migration ile yüklenir. |
| `date` | Zorunlu `DateOnly`, `yyyy-MM-dd`, ilk kalkış İstanbul günü. Geçmiş gün `200` boş sonuç. Gün bitişi temsil edilemiyorsa (örneğin `9999-12-31`) `400`. |
| `page`, `size` | Sayfa 1–10.000 (varsayılan 1), boyut 1–50 (varsayılan 20). Sonuç aralığı dışındaki geçerli sayfa `200` ve boş `items`, toplam aynı. |
| `200` | `PagedResult<ConnectingJourneyDto>`. `items`, `page`, `size`, `totalCount`. Son varış UTC, ilk kalkış UTC ve sefer kimlikleriyle sıralı. Eşleşme yoksa `totalCount: 0`. |
| Yolculuk | `firstLeg`, `secondLeg`, `transferWaitMinutes`, `totalDurationMinutes`, `totalPricePerPassenger`. B, ilk ayağın varış ilinden okunur. Dakika ölçeği mevcut tarifeye uyar. Aralık kontrolü UTC anlarının tam farkıyla yapılır. |
| Ayak | `tripId`, `companyName`, `originCityId`, `originCityName`, `destinationCityId`, `destinationCityName`, `departureUtc`, `arrivalUtc`, `pricePerPassenger`, `availableSeatCount`. Tarih/saat UTC `Z`, para TRY `decimal`. |
| `400` ve `422` | Model hatası mevcut `ProblemDetails` ile `400`. İşleme bütçesi aşılırsa `AppException.BusinessRule` ile `422` ve özelliğe ait `connecting_search_limit`. Web bu kod için Türkçe mesaj, diğerleri için `ErrorMessages` kullanır. |

Doğrudan aramadaki `TripSearchQuery`, `TripSummaryDto`, `SeatMapDto` ve satın almadaki `BookingDto` sözleşmeleri kendi çağrılarında kalır. Ortak zarf olarak `PagedResult<T>` kullanılır. API ayarları `ConnectingTrips__MinimumTransferMinutes` ve `ConnectingTrips__MaximumTransferMinutes` üzerinden verilebilir.

## 10. Performans ve sınır durumları

- **Bütçe.** Ölçüm için ilk öneri ayak başına **2.000** aday ve toplam **10.000** benzersiz eşleşme. Aday `limit + 1` ile taşmayı saptar. Eşleştirme 10.001'inci sonuçta durur. Taşma `422` verdiğinden eksik `200` ve yanıltıcı `totalCount` oluşmaz. UI, “Bu rota ve tarih için arama sınırı aşıldı. Farklı bir tarih deneyin.” gösterir.
- **Maliyet.** F ilk ayak, S ikinci, R benzersiz eşleşme. Grupları sıralama `O(S log S)`, aralık bulma `O(F log S)`, eşleşme üretme `O(R)`, nihai sıralama `O(R log R)`. Bellek `O(F + S + R)`. Birinci ayak yoksa ikinci sorgu çalışmaz. İkinci sorgu B kümesi ve genel UTC pencere ile sınırlanır. Tüm koltuk varlıkları yerine gerekli sayaçlar ve kart alanları seçilir.
- **SQLite.** `TripConfigurations.cs` rota ve kalkış için `(OriginCityId, DestinationCityId, DepartureUtc)`, koltuk için `(TripId, SeatNumber)` indekslerini tanımlar. İlk sorguda varış sabit olmadığı için tarih bileşeninin tam kullanımı garanti değildir. Gerçek SQLite'ta üretilen SQL ve `EXPLAIN QUERY PLAN` kontrol edilir. İndeks veya migration kararı ölçüm ve ekip koordinasyonuna bağlıdır.
- **Veri tazeliği.** İki okuma aynı sorgu saatini kullanır ancak SQL ifadeleri arasında satış veya iptal olabilir. Sonuç, okuma anlarında görülen koltuk sayısıdır. Sayfa değişirken sonuçlar oynayabilir. Kararlı sıralama veri değişmediğinde garantilenir, Aşama A yazma kilidi veya envanter ayırma gerektirmez.
- **Zaman.** Seçilen günde `[başlangıç, bitiş)`, beklemede iki sınır dahil. UTC anları üzerinden karşılaştırılır. `date.AddDays(1)` ve UTC pencere toplamasında uç değerler taşmadan ele alınır. İkinci ayak ilk ayak varışına göre sonraki bir İstanbul gününde başlayabilir.
- **Kamuya açık uç.** Parametreli LINQ, sınırlı girdi ve yalnızca mevcut kamuya açık sefer alanları. Yolcu/rezervasyon bilgisi projekte edilmez. İstek iptali DB ve C# eşleştirmeye iletilir. Ölçülmüş yük sorunu olursa yalnız yeni uç için oran sınırı değerlendirilebilir.

## 11. Otomatik test planı

| Seviye | Kanıt |
| --- | --- |
| Saf eşleştirme | Geçerli A→B→C ve iki firma. Tam alt/üst eşik, bir dakika dışı ve negatif aralık. Gece yarısı ve ertesi gün eşleşmeleri. Yanlış aktarma, aynı il döngüsü ve tekrar eden adayların elenmesi. Doğru bekleme, toplam süre ve `decimal` fiyat. Kararlı eşitlik sırası. |
| HTTP ve SQLite | Anonim `GET`. Eşit/geçersiz iller, eksik/temsil edilemeyen tarih, geçersiz sayfa/boyut. Boş sonuç. Birinci ve ikinci ayakta ayrı ayrı: iptal, kalkışı geçmiş/tam kalkışta, pasif firma, koltuk yok veya bütün koltuklar `Pending` / `Sold`. İki firma ve kişisel veri olmadan boş sayıları. |
| Sayfa ve sonuç sınırı | Geçerli eşleşme adayların sonunda olsa da `size=1` ile bulunur. Aynı saate sahip sonuçlarda sayfalar, kesin toplam ve sayfa dışı boş sonuç. Birinci/ikinci aday bütçesi veya kombinasyon bütçesi aşımında `422`. Ayar değişimi aynı fixture'da beklenen sonucu değiştirir. |
| Mevcut davranış | `TripSearchTests`, `SeatMapTests`, `PurchaseTests`, `IdempotencyTests`, `SeatConcurrencyTests`, `TicketCancellationTests` ve `TripCancellationTests`. Doğrudan uçta dolu seferin görünür kalması, aktarmalı uçta elenmesi ayrıca doğrulanır. |
| Web | HTTP yol ve parametre eşlemesi test edilebilir. Tarayıcıda geçersiz alan, sonuç, boş/hata, mobil, sayfalama ve hızlı sorgu değişiminde eski yanıt davranışı görülür. |

Mevcut `BusTicketApiFactory`, `TestClock`, `TempSqliteDatabase` ve `TripTestHelpers` kullanılarak bağımsız firma, araç ve sefer fixture'ı kurulur. Sefer koltuk durumları mevcut domain geçişleriyle veya test satın almasıyla üretilir. Demo ve paylaşılan veritabanı fixture olarak kullanılmaz. Kaynak kod incelendi. Bu oturumda ürün derleme, test ve tarayıcı çalıştırması yapılmadı.

## 12. Manuel demo

`src/BusTicket.Infrastructure/Persistence/Seed/DemoCatalog.cs:97–151` tarifelerinden iki uygun kombinasyon hesaplandı. D, taze demo verisinin ilk takvim günü. D+1 de yüklenen sefer aralığında olmalı. Saatler İstanbul saati, tutarlar bir yolcu içindir.

| Arama | Ayaklar | Bekleme · süre · fiyat |
| --- | --- | --- |
| Trabzon → İstanbul (D) | Karadeniz Hatları Trabzon D 20.00 → Ankara D+1 08.00. Anadolu Ekspres Ankara D+1 08.30 → İstanbul D+1 14.00. | 30 dk · 18 sa · ₺1.500,00 |
| İzmir → Trabzon (D) | Ege Yıldızı Turizm İzmir D 10.00 → Ankara D 19.00. Karadeniz Hatları Ankara D 21.00 → Trabzon D+1 09.00. | 120 dk · 23 sa · ₺1.530,00 |

1. README ile API ve Web'i Development profiliyle başlat. JWT ve demo parolası API user-secrets'ta tutulur. Kullanılabilir taze demo seferi yoksa API'yi `ConnectionStrings__Default` ile ayrı yeni bir yerel SQLite dosyasına yönelt. Mevcut demo verisi korunur.
2. `https://localhost:7090/aktarmali-seferler` sayfasında D tarihi ve Trabzon/İstanbul ile ara. İlk örneğin iki firmasını, ertesi gün saatini, 30 dakika bekleme ve toplamını gör. Ankara'dan 12.00'de kalkan ikinci seçenek de var. `size=1` ile iki API sayfasını dene.
3. Yerel API'yi `ConnectingTrips__MinimumTransferMinutes=31` ile yeniden başlat. 08.30 seçeneği elenir. 12.00 bağlantısı 240 dakika bekleme ile kalır. Aynı şehir doğrulaması, Edirne → Hakkâri boş örneği, API bağlantı hatası ve 375 px görünümü kontrol et.
4. Mevcut `/seferler` ile Ankara → İstanbul doğrudan sonuçlarını, koltuk haritasını ve uygun yerel test hesabında normal satın almayı doğrula. Aktarmalı aramanın booking, bilet veya ödeme yazmadığını kontrol et.

## 13. Developer sırası ve devir

1. Kullanıcı **Aşama A** kapsamını ve transfer varsayımlarını onaylayıp Developer oturumunu elle başlatır. Developer §2'deki Git kontrolünü tekrarlar, seçilen bazda repo kurulumunu doğrular.
2. Sözleşmeyi ve API servislerini ekle. Gerçek SQLite üzerinde gece eşleşmesi, boş/taşma sonuçları ve mevcut uçla satılabilirlik koşullarının eşliğini doğrula. SQL çevirisi ve yoğun aday ölçümünü al.
3. Aynı teslimde bağımsız Web rotasını bağla. Türkçe gün/saat, iki ayak, aktarma, fiyat, envanter ve istikrarlı arama durumlarını tamamla.
4. `dotnet build BusTicket.slnx` ve `dotnet test` ile uyarısız derleme ve testleri doğrula. Devirde baz revizyon, değişen yollar, komutların gerçek sonucu, §11–12 kanıtı ve kalan riskler yer alır.

| Oturum | Rol |
| --- | --- |
| Planner | Güncel baz, uygulanabilir Aşama A ve açık ürün kararlarını sunar. |
| Developer | Kullanıcı başlatınca onaylanan Aşama A'yı uygular ve test/demo kanıtını verir. |
| Independent Reviewer | Kullanıcı başlatınca diff'i, sorgu planını, kabul kriterlerini ve doğrudan arama/işlem regresyonlarını inceler. |
| Issue Fixer | Kullanıcı somut bir bulgu için başlatırsa tek yazarlı checkout'ta hedefli düzeltme ve regresyon kanıtı üretir. Aynı kriterlerle yeniden inceleme yapılır. |

## 14. Riskler ve ekip kararları

| Karar / risk | Çıkış ölçütü |
| --- | --- |
| Ürün varsayımları | 30–360 dakika, dahil sınırlar ve bugünkü satılabilirlik tanımı onay bekliyor. Pasif araç yorumu §4'te ayrı karar. |
| Aktarma doğruluğu | Planlanan saat ve il düzeyinde bağlantı kanıtlanabilir. Terminal veya gecikme garantisi için ek veri gerekir. |
| Sorgu maliyeti | Bütçeleri yoğun fixture ile dene, gerçek SQLite SQL/planını ve süreyi kaydet. Ölçüm gerekçe verirse SQL yaklaşımını değerlendir. |
| Kullanıcı giriş noktası | Bağımsız rota ilk demoyu karşılar. Menü veya `/seferler` entegrasyonu, ilgili ekip sahibiyle ayrı bir değişikliktir. |
| İki ayak satın alma | Paylaşılan sözleşme, rezervasyon/ödeme, kısmi iade, PNR ve audit etkileri incelenip onaylanmadan Aşama B uygulamaya açılmaz. |

**Onaya sunulan teslim** bağımsız arama endpoint'i ve yolcu rotası, iki gerçek ayak için hesapların doğrulanması ve doğrudan arama regresyonu. İlk teslim varsayımları, varsayılan transfer penceresi ve arama bütçeleridir.

**PLANNING STATUS: PROPOSED — AWAITING USER APPROVAL**
