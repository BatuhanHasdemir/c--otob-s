# BusTicket B2 · Düzeltme 02 bağımsız yeniden inceleme

**B2-R01 (P1) · CLOSED.** Tam sınırda ve sınırdan sonra ilk POST ve aynı anahtarla tekrar, **409 booking_expired** ve **Expired** sonucu verdi. SQLite’ta tahsilat veya tazminat oluşmadı. Sınırdan 1 ms önce kabul edilen tahsilatın tam tazminatla kapanması doğrulandı. [Önceki bulgu](b2-reviewer.md#b2-r01--p1--son-kullanım-anında-başarılı-tahsilat-kaydedilebiliyor)

## Git kapsamı

12 Aralık 2026. Dal **feat/connecting-trips-purchase**, B1 tabanı ve güncel HEAD **bdc0c8087da42aca37be7e632b0d458e78365da0**. Origin farkı **0/0**, staging alanı boş. İnceleme öncesi çalışma ağacında **11 izlenen değişiklik** ve **13 izlenmeyen dosya** vardı. Geçerli bir AGENTS.md bulunmadı. Düzeltme 02, Git’e alınmamış B2 çalışma ağacında bulunduğu için karşılaştırma önceki bağımsız inceleme, o incelemede üretilen adaptör derlemesi ve güncel çalışma ağacı üzerinden yapıldı. Önceki B2 incelemesindeki diğer değişiklikler bu hedefli incelemenin tabanıdır. [Plan §2–3 ve §6 B2](plan.md) · [Önceki inceleme](b2-reviewer.md) · [Düzeltme 02 geliştirici teslimi](b2-remediation-02-developer.md)

| Düzeltme 02 kapsamında incelenen yol | Git durumu ve incelenen içerik | İncelenen Git blob kimliği |
| --- | --- | --- |
| [RecordedSimulatedGateway.cs](../../../src/BusTicket.Infrastructure/Payments/RecordedSimulatedGateway.cs#L31) | İzlenmiyor. Yazma işleminin içindeki son saat denetimi ve aynı değerin CreatedUtc olarak kaydedilmesi. | 60bef017ba1c7e6bca8876de73d9d7e1c3e6d2fa |
| [TestClock.cs](../../../tests/BusTicket.IntegrationTests/Infrastructure/TestClock.cs#L10) | İzlenen değişiklik. Teste özel saat okuma kancası ve Reset sırasında kancanın temizlenmesi. | 5beed85db218cfc67b18a1242060c1ff9c2559c6 |
| [ConnectingPurchaseTests.cs](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs#L187) | İzlenmiyor. −1, 0 ve +1 ms için yeni HTTP ve SQLite doğrulamaları. | d6623957bcb6fd66482b4ada39e4291ca1c0c9f4 |
| [b2-remediation-02-developer.md](b2-remediation-02-developer.md) | İzlenmiyor. Düzeltme teslimi ve geliştiricinin doğrulama kaydı. | 54276a756b16c478bf841718f4e95cd571a84e55 |

## Süre sınırı ve SQLite işlemi

Simülatör sonucu yazma kilidi dışında hazırlanıyor. Adaptör ertelenmeyen SQLite yazma işlemi açtıktan sonra satın almayı ve **(Kind, BusinessKey)** kaydını yeniden okuyor. Varsa mevcut işlem, beklemede olmayan üst durum veya dolmuş süre yeni yazımı durduruyor. Son saat okuması **chargeTime** aynı kilit altında **ExpiresUtc** ile karşılaştırılıyor. **chargeTime >= ExpiresUtc** dalı INSERT öncesi çıkıyor. Daha erken değer satırın **CreatedUtc** alanına aynen yazılıyor. Erken uygunluk okuması, daha sonraki sınır denetimini geçersiz kılamıyor. Benzersiz operasyon indeksi, ayrı context ve tek commit ile idempotency korunuyor. [Tahsilat akışı](../../../src/BusTicket.Infrastructure/Payments/RecordedSimulatedGateway.cs#L18) · [SQLite işlem sözleşmesi](../../../src/BusTicket.Application/Abstractions/IApplicationDbContext.cs#L56) · [Benzersiz indeks](../../../src/BusTicket.Infrastructure/Persistence/Configurations/ConnectingPurchaseConfigurations.cs#L53)

**CreatedUtc**, kilit altındaki kabul kararının zamanıdır. Operasyonun diğer bağlantılara görünmesi ve parasal etkinin kalıcılaşması SQLite commit’iyle gerçekleşir. Bağımsız deneyde −1 ms’de kabul edilen işlemin commit’inden hemen önce kontrollü saat **+1 ms** değerine ilerletildi. Ayrı okuyucu commit öncesi **0**, commit tamamlanınca **1** tahsilat gördü. Kaydedilen zaman **−1 ms** kaldı. Bu aralıkta tahsilat işlemi yazma kilidini tuttuğu için başka bir yazıcı satın almayı arada kapatamaz. Sınırdan sonra çalışan TX-2 bilet üretmeden tek tam tazminata geçti. Deney, fiziksel commit süresini ölçmek yerine işlem olayları ve bağımsız okuyucuyla görünürlük sırasını doğruladı. Bu sıra, onaylı kayıtlı simülatör sözleşmesinde ek kabul riski oluşturmuyor. [Planın kesinlik noktası](plan.md#2-kalıcı-model-ve-ödeme-sınırı) · [TX-2 süre kontrolü](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseSettlement.cs#L19)

## Bağımsız sınır kanıtı

Önceki incelemenin ödeme adaptörü DLL’si, güncel test çıktısının geçici bir kopyasına yerleştirildi. Yeni üç testten **−1 ms** geçti. **0 ms** ve **+1 ms** testleri beklenen **Expired** yerine eski **CompensationFailed** sonucuyla düştü. Önceki bağımsız deney de eski adaptörle sınırda başarılı tahsilatı ve kesin tazminat reddiyle **502** tekrar sonucunu yeniden üretti. Güncel adaptörle aynı üç kalıcı test geçti. Böylece sıralı saat kancasının, özgün iki okuma hatasını gerçekten yakaladığı görüldü. [Kalıcı sınır testi](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs#L187)

Ek deney, ortak TestClock kancasından bağımsız bir saat kullandı. Simülatör kancası gerçek SQLite’tan ExpiresUtc’yi, iki bekleyen çocuğu ve iki sefere dağılmış dört tutulan koltuk kimliğini okudu. Saat, tahsilat yazma işleminin **TransactionStartedAsync** olayında hedef değere getirildi. Böylece deney sonucu saat okuma sayısına bağlı değildi.

| Son karar zamanı | İlk POST ve aynı anahtarla tekrar | SQLite sonucu |
| --- | --- | --- |
| **ExpiresUtc − 1 ms** | İkisinde **409 booking_expired**, aynı purchaseId | **Compensated**. Tam −1 ms damgalı tek başarılı **1.600 TL** tahsilat ve özgün tahsilat kimliğine bağlı tek başarılı **1.600 TL** tazminat. |
| **ExpiresUtc** | İkisinde **409 booking_expired**, aynı purchaseId | **Expired**. Sıfır Charge ve Compensation kaydı, sıfır iade çağrısı. |
| **ExpiresUtc + 1 ms** | İkisinde **409 booking_expired**, aynı purchaseId | **Expired**. Sıfır Charge ve Compensation kaydı, sıfır iade çağrısı. |

Üç durumda da iki çocuk **Failed/booking_expired**, PNR’ler null ve başlangıçta tutulan dört koltuk **Available** oldu. Koltukların Booking ve yolcu cinsiyeti alanları temizlendi. Yolcu taslağı, Payment, ayak tahsisi ve bilet kalmadı. Aynı anahtarla tekrar simülatörde ikinci tahsilat çağrısı üretmedi.

## Odaklı regresyon ve komutlar

.NET **10.0.405** ve Microsoft.Testing.Platform kullanıldı. Geliştiricinin §6 G teslimi **783 PASS, 0 FAIL, 0 SKIP**. Bağımsız koşu bu düzeltmenin sınırına ve komşu risklere odaklandı. Ödeme ve SQLite deneyleri test fixture’larının kendi geçici dosyalarında çalıştı.

| Bağımsız koşu | Çıkış | Sonuç |
| --- | --- | --- |
| Standart Release derleme | 0 | 0 uyarı, 0 hata |
| Odaklı entegrasyon koşusu | 0 | **70 PASS, 0 FAIL, 0 SKIP** |
| Güncel adaptörle üç kalıcı sınır testi, ayrı tekrar | 0 | **3 PASS, 0 FAIL, 0 SKIP** |
| Önceki incelemenin özgün hata deneyi, eski derleme | 0 | **2 PASS**, eski başarılı sınır tahsilatı ve tazminat sonucu gözlendi |
| Güncel sınır testleri, yalnız eski adaptör DLL’siyle | 2 | **1 PASS, 2 FAIL, 0 SKIP**. 0 ve +1 ms için beklenen negatif kontrol. |
| Bağımsız SQLite işlem deneyi | 0 | Derleme 0 uyarı ve 0 hata. **3 PASS, 0 FAIL, 0 SKIP**. |

Odaklı koşu süre içinde onayı, eşzamanlı POST ve idempotency tekrarını, kesin ret ile belirsiz sonucu, kalıcı tahsilattan yeni hostta kurtarmayı, tam tazminatı ve B1 atomik koltuk ayırma yarışlarını kapsadı. [B2 senaryoları](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs#L41) · [B1 geri alma ve yarışlar](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingReservationTests.cs#L109)

~~~powershell
git status --short --branch --untracked-files=all
git diff --check HEAD
dotnet build BusTicket.slnx -c Release -v:q
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory tests/BusTicket.IntegrationTests/bin/Release/net10.0 -- --filter-class '*ConnectingPurchaseTests' --filter-class '*ConnectingReservationTests' --filter-class '*SeatConcurrencyTests' --filter-class '*SweeperTests' --filter-class '*CompensationTests' --filter-class '*PurchaseTests' --filter-class '*IdempotencyTests'
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory tests/BusTicket.IntegrationTests/bin/Release/net10.0 -- --filter-method '*Charge_timestamp_must_precede_expiration_even_when_the_prior_check_passed'

$prior = Join-Path $env:TEMP 'busticket-b2-review-11e260e1f9034b9f9e94d7acc2941584/bin/Release/net10.0'
$probe = Join-Path $env:TEMP 'busticket-b2-r02-review-1352cbee11d749d0b248411cb68b4b38'
dotnet test --test-modules B2ReviewProbe.dll --root-directory $prior -- --filter-method '*Charge_at_deadline_can_be_committed_then_compensated_or_left_with_rejected_compensation'
$base = Join-Path $probe 'old-adapter'
New-Item -ItemType Directory -Path $base | Out-Null
Copy-Item -Path 'tests/BusTicket.IntegrationTests/bin/Release/net10.0/*' -Destination $base -Recurse
Copy-Item -LiteralPath (Join-Path $prior 'BusTicket.Infrastructure.dll') -Destination $base -Force
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory $base -- --filter-method '*Charge_timestamp_must_precede_expiration_even_when_the_prior_check_passed'

dotnet build (Join-Path $probe 'Rem02ReviewProbe.csproj') -c Release -v:q
dotnet test --test-modules Rem02ReviewProbe.dll --root-directory (Join-Path $probe 'bin/Release/net10.0') -- --filter-class '*Rem02BoundaryProbe'
~~~

## Kalan bulgular ve kabul

| Bulgu | Durum |
| --- | --- |
| **B2-R01 · P1** | **CLOSED.** Özgün kusur eski adaptörde yeniden üretildi. Güncel adaptör üç sınır vakasını ve odaklı regresyonları geçti. |
| **B2-R02 · P2** | Açık, kabulü engellemiyor. Salt okunur detay ve by-key sorgularının SQLite yazma kilidi bulgusu önceki derecesiyle geçerli. |
| **B2-R03 · P3** | Açık, kabulü engellemiyor. Gerçek HTTP iletim kesintisi için kalıcı regresyon testi kapsamı önceki derecesiyle geçerli. |

B2 için zorunlu ek düzeltme kalmadı. **B2 kullanıcı kabulüne hazır.**

APPROVED — READY FOR USER DECISION
