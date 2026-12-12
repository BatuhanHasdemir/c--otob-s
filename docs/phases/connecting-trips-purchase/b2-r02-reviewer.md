# B2-R02 bağımsız yeniden inceleme

12 Aralık 2026 · **B2-R02 CLOSED** · **Zorunlu ek düzeltme yok.**

## Kapsam ve revizyon

Dal **feat/connecting-trips-purchase**. Taban ve HEAD **5a6494743cda42b29d1fc596df4e263221a6eb60**, origin dalıyla aynı. Ana dal ile ortak taban **ec3dfbeea60bbf0832def0c3ace58c5b14c7e119**. `IApplicationDbContext.cs`, `AppDbContext.cs`, `ConnectingPurchaseService.cs` ve `ConnectingPurchaseTests.cs` dosyalarının çalışma ağacındaki farklarını inceledim. İzlenmeyen `b2-r02-developer.md` okundu. Staging alanı boştu ve uygulanabilir `AGENTS.md` bulunmadı. Kabul dayanağı önceki B2-R02 bulgusu ve planın §3–4’ündeki durum sorgusu sözleşmesiydi. [Plan](plan.md) · [B2 incelemesi](b2-reviewer.md) · [B3 incelemesi](b3-reviewer.md) · [Geliştirici teslimi](b2-r02-developer.md)

## Kilitli yazıcı ve SQLite işlemi

Aynı bağımsız HTTP deneyini HEAD arşivinde ve çalışma ağacı değişiklikleri uygulanmış ayrı kopyada çalıştırdım. WAL açık, havuz kapalı ve sağlayıcı komut zaman aşımı bir saniyeydi. İki firmalı **1.600 TL** satışın **201** yanıtı iki ayak ve dört bilet içeriyordu. Ayrı bağlantı `BEGIN IMMEDIATE` altında toplamı **7 TL** yaptı ve dört biletin yolcu adını değiştirdi. Her iki GET de yazıcı geri alınmadan tamamlandı.

| Gözlem | HEAD | Güncel kod |
| --- | --- | --- |
| Kilit altındayken detay | **409** `concurrency_conflict` | **200**, `no-store`, satış JSON’uyla birebir aynı |
| Kilit altındayken by-key | **409** `concurrency_conflict` | **200**, `no-store`, satış JSON’uyla birebir aynı |
| Kilit altındayken koleksiyon | **200** | **200** |
| Yazıcı geri alındıktan sonra detay ve by-key | İkisi de **200**, özgün JSON | İkisi de **200**, özgün JSON |

Her iki koşuda da `PRAGMA data_version` değişmedi. Simülatör sayacı bir tahsilat ve sıfır iadede kaldı. SQLite’ta bir parasal operasyon, **600 TL** ve **1.000 TL** tutarında iki tahsis ve dört bilet korundu. İsteklerden sonra ayrı bağlantıda `PRAGMA wal_checkpoint(TRUNCATE)` için `busy=0` gözlendi. [Depodaki kilit testi](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs#L48)

Her iki uç sahiplik filtresini ilk satın alma `SELECT`’ine uyguluyor. `BeginTransaction(deferred: true)` sağlayıcıda `BEGIN` açıyor. `UseTransactionAsync` aynı `SqliteConnection` üzerindeki işlemi EF Core’a ödünç veriyor. Komut gözlemcisinde satın alma, ayaklar, rezervasyon ve biletler, iki ayağın iadeleri ve son ödeme operasyonu sorgusu aynı `DbConnection` ve `DbTransaction` nesnelerini kullandı. İlk `SELECT` öncesinde tamamlanan commit’i o GET gördü. İlk `SELECT` sonrasındaki commit aynı GET’e yansımadı. Gözlenen sorgu komutları `SELECT` idi ve değişiklik izleyicisi boştu. DTO’lar işlem içindeyken oluşturuluyor. `SaveChanges` ve ödeme simülatörü çağrısı GET akışında yok. Bağlantı açılışındaki `PRAGMA busy_timeout` yalnız ilgili bağlantının ayarıdır. [İşlem ve bağlantı](../../../src/BusTicket.Infrastructure/Persistence/AppDbContext.cs#L67) · [Durum sorguları](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs#L79) · [Bilet ve iade sorguları](../../../src/BusTicket.Application/Bookings/BookingService.cs#L384) · [Microsoft.Data.Sqlite 10.0.15](https://github.com/dotnet/efcore/blob/v10.0.15/src/Microsoft.Data.Sqlite.Core/SqliteTransaction.cs) · [SQLite işlem yalıtımı](https://sqlite.org/isolation.html)

## Eşzamanlı durum geçişleri

- **Onay, biletler ve tahsisler.** Depodaki bariyerli testlerde iki uç için POST tekrarıyla `Pending/Unrecorded` → `Confirmed/Succeeded` geçişi sınandı. Bağımsız deneyde başarılı tahsilatı kaydedilmiş, kesinleştirmesi kesilmiş bir satın almayı ilk `SELECT` sonrasında durdurdum. Gerçek kurtarma servisi bu sırada `Confirmed`, iki tahsis ve dört bilet kaydetti. Bekleyen GET önceki `Pending/Succeeded` gövdesini eksiksiz döndürdü. Sonraki GET onayı ve dört bileti gördü. Bariyer ilk `SELECT` öncesine alındığında her iki uç da kurtarmanın yeni commit’ini aynı istekte gördü. [Depodaki bariyer testi](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs#L128) · [Kurtarma servisi](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseRecovery.cs#L25)
- **Bilet iptali ve iade.** Depodaki iki iptal yarışında bilet sorgusundan sonra iptal ve iade tamamlandı. İlk GET aktif bileti ve önceki iade bilgisini korudu. Sonraki GET iptali ve başarılı iadeyi birlikte gösterdi. Bağımsız deneyde iptal edilmiş bilet ve `Pending` iade ile başladım. İade sorgusu bariyerdeyken kurtarma, önceden kaydedilmiş operasyonu kullanarak iadeyi `Succeeded` yaptı. Her iki uçta ilk GET `Pending`, sonraki GET `Succeeded` gördü. Defter ve simülatör sayacı bir tahsilat ve bir iadede kaldı. [Bilet ve iade okuması](../../../src/BusTicket.Application/Bookings/BookingService.cs#L384) · [İade kurtarma yazımı](../../../src/BusTicket.Application/Bookings/ConnectingRefundService.cs#L36)

## Bağlantı ömrü, yetkilendirme ve regresyon

Başarı, SQLite sorgu hatası, ikinci sorgu sırasında iptal ve açılıştan önce iptal sonrasında kapsam hâlâ yaşarken `CurrentTransaction == null` ve bağlantı durumu `Closed` gözlendi. Açılmış işlemin sağlayıcı bağlantısı da temizlenmişti. Aynı `AppDbContext` sonraki sorguda kullanılabildi. Normal çıkışta EF işlem kaydını ve kendi bağlantı referansını bırakıyor, sağlayıcı işlemi geri alıyor, `finally` dış bağlantı referansını kapatıyor. HTTP deneylerinde yanıt sonrasında işlem ve bağlantı kapanmıştı. [Uygulama](../../../src/BusTicket.Infrastructure/Persistence/AppDbContext.cs#L67) · [EF Core RelationalConnection 10.0.16](https://github.com/dotnet/efcore/blob/v10.0.16/src/EFCore.Relational/Storage/RelationalConnection.cs) · [EF Core RelationalTransaction 10.0.16](https://github.com/dotnet/efcore/blob/v10.0.16/src/EFCore.Relational/Storage/RelationalTransaction.cs)

Her iki GET için yabancı yolcu ve bulunmayan kimlik veya anahtar **404**, oturumsuz istemci **401**, şirket yöneticisi **403** aldı. GET’lerde yolcu politikası, `no-store` ve DTO sözleşmesi korundu. POST sonuç okuması yeni yardımcıyı kullanıyor. Aynı anahtarlı tekrar, farklı gövdeye **422**, eşzamanlı satın alma, tek tahsilat, terminal durumlar, süre sınırı ve yeniden başlatma testleri geçti. Rezervasyon, tahsilat, kesinleştirme, tazminat, kurtarma ve iade yazma işlemlerinin kaynak farkı boştu. B1 rezervasyonları, B2 ödeme ve kurtarma, B3 iadeleri ve ilgili doğrudan satış regresyonları odaklı koşuya dahil edildi. [Uçlar ve politika](../../../src/BusTicket.Api/Controllers/ConnectingPurchasesController.cs#L11) · [POST sonuç eşlemesi](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs#L47) · [Satın alma regresyonları](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs#L176)

## Bulgular

**B2-R04 · P3 · Açılış sırasında iptal edilen bağlantı, istek kapsamı kapanana kadar açık kalabiliyor.** Beklenen, başarısız okuma kurulumunun kendi açtığı bağlantıyı dönüşte bırakması. SQLite bağlantısının `StateChange` olayı `Open` bildirir bildirmez token iptal edildiğinde mevcut `SqlitePragmaInterceptor` iptali `OpenConnectionAsync` dışına taşıdı. Açma çağrısı `try` öncesinde olduğu için yardımcıdan çıkışta sağlayıcı bağlantısı `Open`, EF işlemi boş ve `sqlite3_get_autocommit=1` idi. Kapsam kapatılınca bağlantı `Closed` oldu. Taban revizyondaki `BeginTransactionAsync` ile de aynı sonuç yeniden üretildi. Etki, bu dar iptal aralığında aynı kapsam içinde açık kalan bağlantıyla sınırlı. Açık işlem ya da kapsam sonrasında bağlantı sızıntısı gözlenmedi. **Hedefli tekrar.** `Cancellation_during_real_open_pragma_leaves_connection_until_scope_disposal` vakasını açılış hata temizliği sonrasında yeniden çalıştırın. Başlangıçta kapalı olan bağlantının yardımcı döndüğünde kapsam hâlâ açıkken `Closed` olduğunu ve aynı bağlamdan yeni sorgu çalışabildiğini doğrulayın. [Açılış ve temizleme](../../../src/BusTicket.Infrastructure/Persistence/AppDbContext.cs#L67) · [İptal edilen PRAGMA](../../../src/BusTicket.Infrastructure/Persistence/SqlitePragmaInterceptor.cs#L28)

Ayrı izlenen açık bulgular önceki dereceleriyle geçerli.

- **B2-R03 · P3.** Gerçek HTTP iletim kesintisi için kalıcı regresyon testi. [B2 incelemesi](b2-reviewer.md)
- **B3-R01 · P2.** Eşzamanlı kurtarmada firma iptali yanıtının eski iade özeti. [B3 incelemesi](b3-reviewer.md)
- **B3-R02 · P3.** Geçmiş iadelerin tarama maliyeti. [B3 incelemesi](b3-reviewer.md)

## Çalıştırılan doğrulamalar

| Koşu | Çıkış | Sonuç |
| --- | ---: | --- |
| Depo Release derlemesi | 0 | 0 uyarı, 0 hata |
| Depodaki odaklı entegrasyon koşusu | 0 | **133 PASS, 0 FAIL, 0 SKIP**, beş yeni vaka dahil |
| Taban deneyi | 0 | **2 PASS, 0 FAIL, 0 SKIP**, eski 409 ve açılış iptali doğrulandı |
| Güncel kod deneyi | 0 | **12 PASS, 0 FAIL, 0 SKIP**, açılış iptali gözlemi dahil |

.NET SDK **10.0.405** ve Microsoft.Testing.Platform kullanıldı. Plan §6’daki geliştirici kapısı için teslim **804 PASS** bildiriyor. Bağımsız yeniden incelemeyi değişen okuma yolu ve bitişik regresyonlara odakladım. Tam çözüm sayısı bu incelemede tekrar ölçülmedi. Deneyler yalnız fixture’a ait geçici SQLite dosyalarını kullandı. Depo dışındaki deney kaynağı `$probe\B2R02IndependentProbe.cs`, SHA-256 `82D3F4CB576FFA1F836FC711322B7D283F5872527AF1CA6E415AD9982DE6ADB5`.

~~~powershell
dotnet build BusTicket.slnx -c Release -v:q
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory tests/BusTicket.IntegrationTests/bin/Release/net10.0 -- --filter-class '*ConnectingPurchaseTests' --filter-class '*ConnectingReservationTests' --filter-class '*ConnectingRefundTests' --filter-class '*ConnectingMigrationTests' --filter-class '*IdempotencyTests' --filter-class '*SeatConcurrencyTests' --filter-class '*PurchaseTests' --filter-class '*TicketCancellationTests' --filter-class '*TripCancellationTests' --filter-class '*AppDbContextIsolationTests' --filter-class '*AuthorizationTests' --filter-class '*SecurityHeadersTests'

$probe = Join-Path $env:TEMP 'busticket-b2-r02-independent-1ed991a9b98c43818e544faeb914e594'
Push-Location (Join-Path $probe 'baseline')
dotnet build tests/BusTicket.IntegrationTests/BusTicket.IntegrationTests.csproj -c Release -v:q
$env:BUSTICKET_R02_BASELINE = '1'
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory tests/BusTicket.IntegrationTests/bin/Release/net10.0 -- --filter-class '*B2R02IndependentProbe'
Remove-Item Env:BUSTICKET_R02_BASELINE
Pop-Location

Push-Location (Join-Path $probe 'current')
dotnet build tests/BusTicket.IntegrationTests/BusTicket.IntegrationTests.csproj -c Release -v:q -p:DefineConstants=R02_CURRENT
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory tests/BusTicket.IntegrationTests/bin/Release/net10.0 -- --filter-class '*B2R02IndependentProbe'
Pop-Location
~~~

APPROVED — READY FOR USER DECISION
