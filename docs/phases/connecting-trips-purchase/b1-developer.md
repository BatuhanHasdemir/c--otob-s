# BusTicket B1 · Geliştirici teslimi

`feat/connecting-trips-purchase` dalında, `ec3dfbe` üzerine çalışma ağacı değişiklikleri. Proje sahibi §2–3 mimarisini, paylaştırma ve iptal kararlarını, ortak dosya değişikliklerini ve B1 kapsamını onayladı. Mevcut `plan.md` içindeki durum işareti güncellendi.

## Uygulama ve örnek işlem

300 TL ve 500 TL’lik iki seferde beş yolcu için `ReserveAsync`, Passenger kimliğinden sahibi alır, adları ve fiyatları normalleştirir, iki koltuk arasındaki yolcu eşleşmesini koruyarak istek özetini hesaplar. SQLite yazma kilidi altında kullanıcı ve anahtar aranır. Yeni istekte güncel sefer, firma, rota, fiyat ve saatler doğrulanır. Aktarma penceresini Stage A matcher’ı denetler. Her ayak için mevcut koltuk politikası ve komşu sürümü koruması uygulanır. Tek commit, 4.000 TL tutarında üst işlem, 1.500 TL ve 2.500 TL tutarında iki bekleyen rezervasyon, iki ayak ve beş yolcu taslağı üretir. İç servis üst kimliği, durumu ve sabit son kullanma zamanını döndürür.

Aynı içerikle tekrar ilk işlemi döndürür. Değişen içerikte aynı anahtar reddedilir. Sürüm çatışmasında yeni context ile kullanıcının anahtarı yeniden okunur. SQLite yazma kilidi zaman aşımı aynı anahtarla tekrar denenebilir hizmet hatasına çevrilir.

`ExpireUnpaidAsync` son kullanma anından itibaren, yazma kilidi altında tahsilat operasyonunu kontrol eder. Ödemesiz üst işlemi ve iki çocuğu birlikte kapatır, çocukların tuttuğu bekleyen koltukları bırakır ve yolcu taslaklarını siler. Tekil süpürücü hem aday seçiminde hem işlem içinde bağlı çocukları dışlar. Grup süre dolumunun zamanlayıcıdan çağrılması §5 uyarınca B2 entegrasyonuna aittir.

## Değişen yollar

| Dizin | Dosyalar |
|---|---|
| `src/BusTicket.Domain/Bookings` | `ConnectingPurchase.cs`, `SimulatedPurchaseOperation.cs` |
| `src/BusTicket.Contracts/Bookings` | `ConnectingPurchaseContracts.cs` |
| `src/BusTicket.Application` | `Abstractions/IApplicationDbContext.cs`, `Bookings/ConnectingReservationService.cs`, `Bookings/BookingService.cs`, `Bookings/BookingSweeper.cs`, `Common/Errors/ErrorKind.cs`, `DependencyInjection.cs` |
| `src/BusTicket.Api/Middleware` | `GlobalExceptionHandler.cs` (hizmet geçici olarak kullanılamadığında 503 eşlemesi) |
| `src/BusTicket.Infrastructure/Persistence` | `AppDbContext.cs`, `Configurations/ConnectingPurchaseConfigurations.cs`, `Conventions/PersistenceConventions.cs` |
| `src/BusTicket.Infrastructure/Persistence/Migrations` | `20261211083026_AddConnectingPurchases.cs`, eşlik eden `.Designer.cs`, `AppDbContextModelSnapshot.cs` |
| `tests/BusTicket.IntegrationTests` | `Bookings/ConnectingReservationTests.cs`, `Persistence/ConnectingMigrationTests.cs` |
| `docs/phases/connecting-trips-purchase` | `plan.md`, `b1-developer.md` |

## Tek geçişte doğrulama

| Komut | Çıkış | Gözlenen sonuç |
|---|---:|---|
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | PASS · 0 uyarı, 0 hata |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | 768 PASS, 0 FAIL, 0 SKIP · 24,410 saniye |

UnitTests, Web.Tests ve IntegrationTests geçti. Yeni 19 vaka, aynı ve farklı firmayı, 1 ve 5 yolcuyu, iki yerleşimi, 30 ve 360 dakika sınırlarını, reddedilen seçimleri, ikinci ayakta zorlanan yazma hatasında rollback’i, anahtar ve koltuk yarışlarını, süre dolumunu ve migration uyumluluğunu kapsar. Migration testi önceki şemada iki biletli gerçek bir doğrudan satış ve tek bilet iadesi oluşturur. Yükseltmeden sonra PNR’yi, kuruşlu tutarları, ilişkileri, SQLite FK bütünlüğünü ve aktif biletin filtreli benzersiz indeksini kontrol eder.

## Reviewer için

Engellenen B1 kabul kriteri yok. Bağımsız incelemede ikinci ayak hatasından önceki ve sonraki koltuk sahipleri ile komşu sürümleri, iki süpürücü kontrolü ve eşzamanlı tekrarın tek üst kayıt üretmesi izlenebilir. Bariyerli testler ayrı bağlantılardan yarış başlatır. SQLite kilidinin gerçek zaman aşımına kadar tutulduğu ve 503’e çevrildiği yol için ayrı süreli test yoktur. Bağımsız kabul Reviewer’a aittir.
