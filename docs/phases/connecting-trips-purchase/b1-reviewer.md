# BusTicket B1 · Bağımsız inceleme

## Kapsam ve revizyon

`feat/connecting-trips-purchase` dalında `ec3dfbe` (`HEAD` ve `origin/main`) üzerindeki B1 çalışma ağacı incelendi. Dal farkı boştu. İnceleme `git status --short --untracked-files=all`, `git diff HEAD` ve `git ls-files --others --exclude-standard` ile dokuz izlenen değişikliği ve on bir izlenmeyen dosyayı kapsadı. `git diff --check HEAD` çıkış kodu 0 döndürdü. Geçerli bir `AGENTS.md` bulunmadı. Kabul ölçütleri onaylı `plan.md` §2, §3 TX-1 ve §6 B1 ile `b1-developer.md` üzerinden değerlendirildi. B2–B4 işlevleri kapsam dışıydı.

| Alan | İncelenen dosyalar ve bağımlılıklar |
| --- | --- |
| Rezervasyon ve sözleşme | `ConnectingReservationService.cs`, `ConnectingPurchaseContracts.cs`, `ConnectingPurchase.cs`, `SimulatedPurchaseOperation.cs`, `BookingService.cs`, `SeatClaims.cs`, `TripSeat.cs`, `ConnectingTripMatcher.cs`, `BookingsController.cs` |
| Süre dolumu ve ortak davranış | `BookingSweeper.cs`, `IApplicationDbContext.cs`, `DependencyInjection.cs`, `ErrorKind.cs`, `GlobalExceptionHandler.cs`, `ProblemDetailsExtensions.cs`, `TripCancellationService.cs` |
| EF Core ve SQLite | `AppDbContext.cs`, `PersistenceConventions.cs`, `ConnectingPurchaseConfigurations.cs`, `BookingConfigurations.cs`, `TripConfigurations.cs`, `SqlitePragmaInterceptor.cs`, `20261211083026_AddConnectingPurchases.cs`, migration designer ve `AppDbContextModelSnapshot.cs` |
| Testler | `ConnectingReservationTests.cs`, `ConnectingMigrationTests.cs`, `SeatConcurrencyTests.cs`, `SweeperAndCompensationTests.cs`, `ErrorHandlingTests.cs` ve bunların SQLite/API fixture'ları |

## Bağımsız doğrulama

.NET SDK 10.0.405 kullanıldı. Derleme çıktıları ve ek deneyler çalışma ağacı dışında, her deneyin verileri geçici SQLite dosyalarındaydı. Plan §6 G’nin tam çözüm koşusu geliştirici tesliminde 768 PASS, 0 FAIL, 0 SKIP olarak kayıtlı. Bu incelemede Release yeniden derlendi ve B1 ile doğrudan satış için risk odaklı 85 test çalıştırıldı.

```powershell
# $inceleme, bu inceleme için oluşturulan geçici kök dizin.
dotnet build BusTicket.slnx -c Release -v:q --artifacts-path (Join-Path $inceleme 'artifacts')
$mod = Join-Path $inceleme 'artifacts/bin/BusTicket.IntegrationTests/release'
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory $mod -- --filter-class '*ConnectingReservationTests' --filter-class '*ConnectingMigrationTests' --filter-class '*SeatConcurrencyTests' --filter-class '*SweeperTests' --filter-class '*CompensationTests' --filter-class '*PurchaseTests' --filter-class '*IdempotencyTests' --filter-class '*ErrorHandlingTests' --filter-class '*PersistenceConventionsTests' --filter-class '*AppDbContextIsolationTests' --filter-class '*TripCancellationTests'
```

- **Release derleme** · Çıkış 0, 0 uyarı, 0 hata.
- **Microsoft.Testing.Platform entegrasyon koşusu** · Çıkış 0, 85 PASS, 0 FAIL, 0 SKIP. İki yeni test sınıfındaki 19 B1 vakası ve doğrudan satış regresyonları dahil.
- **Ek doğrulama** · Geçici `B1ReviewProbe.dll`, gerçek API test hostu üzerinden B1 servisini çağırdı. `dotnet B1ReviewProbe.dll` ve `dotnet B1ReviewProbe.dll --skip-lock` çıkış 0 verdi. İkinci koşu geç yazma hatasını, eşzamanlı farklı gövdeyi ve yeni SQLite kısıtlarının negatif örneklerini de çalıştırdı. Test rotası yalnız geçici hosta kaydedildi.

## Atomiklik

`ConnectingReservationService.cs:38–64` SQLite yazma işlemini ilk veritabanı okumasından önce açıyor. İki ayak için çağrılan `ClaimLegAsync` aynı context’te rezervasyonu, ayak bağlantısını, koltuk talebini ve seçilmeyen komşuların sürüm artışını hazırlıyor. İki ayak ve taslaklar tek `SaveChangesAsync` ve tek commit ile kalıcılaşıyor. İki seferin farklı oluşu, üç şehir, aktarma aralığı ve güncel fiyat/saat bilgisi işlem altında doğrulanıyor. Sahiplik doğrulanmış Passenger kimliğinden geliyor. Alt rezervasyon anahtarındaki görünür ASCII dışı önek, doğrudan API anahtar alanıyla çakışmayı önlüyor.

Depodaki testler ikinci ayakta koltuk yokluğu, doluluk, cinsiyet uyuşmazlığı ve zorlanan INSERT hatasında iki ayaktaki koltuk görüntüsünün ve dört rezervasyon tablosunun eski hâlini kontrol etti. Ek deneyde ikinci ayağın **koltuk UPDATE’i** durduruldu. Tetikleyici hatayı vermeden önce birinci ayaktaki talebi ve komşu sürüm artışını, iki yeni Booking’i ve yolcu taslağını aynı işlem içinde gördü. Hata sonrasında her iki ayağın sahiplik, durum, cinsiyet ve sürümleri önceki değerlerindeydi. Başarısız denemeden üst kayıt, çocuk, ayak veya taslak kalmadı.

## Eşzamanlılık ve idempotency

Grup-grup ve doğrudan-grup aynı koltuk yarışları tek sahip üretti. Karşı cins komşu koltuk yarışında iki talep birden kaydedilemedi. `SeatConcurrencyTests.cs:65` iki context’in aynı eski görüntüden geçebildiği durumda komşu `Touch` sürüm artışının ikinci yazmayı reddettiğini doğruladı. Grup servisi bilgileri yazma kilidi altında okuyor. Doğrudan akış daha önce okumuş olsa bile ortak `TripSeat.Version` belirteci, eski sürümle koltuk veya komşu yazımını reddediyor. `ConnectingReservationService.cs:67–72` sürüm çakışmasında önce başarısız işlemin context’ini bırakıyor, ardından aynı kullanıcı/anahtarı temiz context ile okuyup varsa tekrar sonucu, yoksa koltuk çakışması döndürüyor.

Aynı kullanıcı, anahtar ve içerikle eşzamanlı iki çağrı tek üst kayıt ve iki çocuk üretti. Yolcu dizisi sırası değiştiğinde ilk ve ikinci koltuk eşleşmesi korunarak aynı kayıt döndü. Başka kullanıcı aynı anahtarla ayrı işlem oluşturabildi. Ek deneyde aynı kullanıcı ve anahtarla eşzamanlı iki farklı geçerli gövdeden biri kaydedildi. Diğeri kazanan `purchaseId` ile `422 idempotency_key_reuse` aldı.

## Süre dolumu ve süpürücü yalıtımı

`ConnectingReservationService.cs:76–99` yazma kilidi altında, `now >= ExpiresUtc` sınırında, tahsilat kaydı bulunmayan bekleyen grubun iki çocuğunu kapatıyor. Yalnız bu çocukların tuttuğu `Pending` koltukları bırakıyor ve taslakları aynı commit’te siliyor. İkinci ayaktaki boşaltma yazısına hata enjekte edildiğinde üst durum/sürüm, iki çocuk, tüm koltuklar ve taslak eski hâlinde kaldı. Hata kaldırılıp süre dolumu tekrar çağrıldığında iki ayak birlikte boşaldı.

`BookingSweeper.cs:35–39` grup çocuklarını aday listesine almıyor. `BookingSweeper.cs:58–64` kilit altında güncel durumu ve üyeliği tekrar okuyor. Ek deneyde bir Booking seçildikten sonra ve süpürücünün işlemi başlamadan hemen önce ayrı context ile grup bağlantısı eklendi. Süpürücü sıfır kayıt kapattı ve iki çocuğun durumu beklemede kaldı. Sınırdaki grup süresi dolumu testi başarılı `Charge` kaydı bulunan grubu ve koltuklarını korudu. Sorgu `Succeeded` ayrımı yapmadığı için kesin ret içeren bir `Charge` kaydı da ödemesiz süre dolumuna girmez. Bu koruma B1’deki kilitli sorgu ve kalıcı operasyon kaydı üzerinden değerlendirildi.

## Migration ve veritabanı kısıtları

`20261211083026_AddConnectingPurchases.cs:12–222` dört tablo ve bunların indekslerini ekliyor. Mevcut tablolara yazan veya onları yeniden kuran bir migration adımı yok. Önceki şemada oluşturulmuş iki biletli doğrudan satış ve tek bilet iadesi yükseltmeden sonra aynı rezervasyon kimliğini, sahibi, seferi, PNR’yi, 1.000,50 TL tutarı, ödeme/bilet/iade ilişkilerini ve aktif bilet indeksini korudu. `pragma_foreign_key_check` ihlal sayısı sıfırdı. Odaklı koltuk testi mevcut indeksin aynı koltuğa ikinci aktif bileti reddettiğini de doğruladı.

Yeni SQL kısıtları kullanıcı/anahtar, çocuk Booking, ayak sırası, her ayak için ayrı yolcu koltuğu, tahsis ve operasyon benzersizliğini modeldeki karşılıklarıyla koruyor. Ek negatif yazmalarda yinelenen kullanıcı/anahtar, yinelenen birinci veya ikinci koltuk, üçüncü ayak ve yinelenen veya eksik Booking bağlantısı SQLite tarafından reddedildi. `PRAGMA foreign_keys` değeri 1’di. Tam iki ayak, aynı sahip ve üst toplamın çocuk toplamına eşitliği plan §2 uyarınca rezervasyon işleminin bütünlük kuralları. EF’nin `Database.HasPendingModelChanges()` sonucu `false` ve designer ile snapshot’ın model gövdeleri eşleşiyor.

## Ortak kod ve regresyonlar

| Değişiklik | Değerlendirme |
| --- | --- |
| `BookingService.cs:161` | Mevcut koltuk doğrulamasının uygulama içinden yeniden kullanımına izin veriyor. Doğrudan satın almanın koltuk, ödeme, PNR ve hata akışları odaklı koşuda geçti. |
| `BookingSweeper.cs:35–64` | Grup üyeliği iki noktada denetleniyor. Doğrudan bekleyen rezervasyonların süre dolumu ve geç tamamlanan ödemenin tazmini testleri geçti. |
| `AppDbContext.cs:41–64` ve `IApplicationDbContext.cs:37–65` | Yeni tabloları ve SQLite kilit hata sınıflandırmasını sağlıyor. Mevcut şirket filtresi testleri geçti. |
| `PersistenceConventions.cs:24–29` | Yeni durum ve operasyon enum’ları mevcut ada göre saklama kuralını kullanıyor. Önceki enum’lar, UTC ve kuruş dönüşümleri odaklı koşuda geçti. |
| `DependencyInjection.cs:25` | Grup servisini scoped ekliyor. Geçici HTTP rotası servisi gerçek DI kaydından çözebildi. Mevcut servis kayıtlarında değişiklik yok. |
| `ErrorKind.cs:31–33` ve `GlobalExceptionHandler.cs:67–95` | Ek enum değeri ve eşleme `reservation_busy` için 503 üretiyor. Ham SQLite busy hatasının 409 sözleşmesi ile doğrudan ödeme reddi 402 ve ağ geçidi arızası 502 testleri geçti. |

## SQLite kilit zaman aşımı ve bulgular

**B1-R01 · P3 · Kalıcı kilit zaman aşımı testi eksik.** `ConnectingReservationService.cs:102–113`, `AppDbContext.cs:63–64`, `GlobalExceptionHandler.cs:92` ve `ConnectingReservationTests.cs:164–212`. Beklenen davranış, süreyi aşan yazma kilidinde yeniden denenebilir 503 ve sıfır kısmi değişiklik. Depodaki yarış testleri kilidi süre sonuna kadar açık tutmuyor. Bağımsız deneyde ayrı bağlantı `BEGIN IMMEDIATE` kilidini tuttu. Varsayılan bağlantı ayarlarıyla **35,05 saniye** sonra `503 application/problem+json` ve `reservation_busy` döndü. Veritabanında yeni grup, ayak, Booking, taslak, koltuk sahibi veya sürüm değişikliği yoktu. Kilit kalkınca aynı anahtarla ayırma başarılı oldu ve bir sonraki tekrar aynı üst kimliği döndürdü. Bu kabul için yeterli çalışma zamanı kanıtı. Daha kısa bir istemci zaman aşımı cevaptan önce dolabilir. Kalıcı regresyon testi için ayrı bağlantıda gerçek yazma kilidi, sınırlı test zaman aşımı, 503/kod, sıfır yazı ve aynı anahtarla başarılı tekrar birlikte doğrulanabilir.

**B1-R02 · P3 · Beklenen 503 hata düzeyinde günlüğe yazılıyor.** `GlobalExceptionHandler.cs:33–43,92`. Kilit baskısı nedeniyle beklenen bir yeniden deneme, mevcut 5xx günlükleme dalında `Unhandled exception` mesajıyla `LogError` olarak göründü. Geçici API deneyinde HTTP sözleşmesi ve veritabanı durumu doğruydu. Etkisi hata günlükleriyle sınırlı ve yoğun kilit baskısında hata sayısını artırabilir. Günlükleme ayarlanırsa aynı 503 ile beklenmeyen 500’ün günlük düzeyi ve ProblemDetails cevapları ayrı ayrı doğrulanabilir.

## Gerekli düzeltme

B1 kabulünü engelleyen bulgu veya zorunlu düzeltme yok.

APPROVED — READY FOR USER DECISION
