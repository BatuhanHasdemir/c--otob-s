# BusTicket B2 · Bağımsız inceleme

## Kapsam ve revizyon

12 Aralık 2026. İnceleme, bağımsız onaylı B1 üzerine kurulan B2 çalışma ağacını ve Düzeltme 01’i kapsadı. Dal **feat/connecting-trips-purchase**, B1 tabanı ve HEAD **bdc0c8087da42aca37be7e632b0d458e78365da0**. HEAD ile origin dalı arasında commit farkı ve staging alanında değişiklik yoktu. B2 için 10 izlenen değişiklik ve 11 izlenmeyen dosya incelendi. Bunlara API, uygulama ve ödeme adaptörü, alan modeli, DI ve süpürücü, migration ve snapshot, entegrasyon testleri, fixture ve iki geliştirici teslimi dahil. Uygulanabilir bir AGENTS.md bulunmadı. Rapor eklenmeden önce ve sonra Git farkı denetlendi.

Kabul dayanağı planın §2–4’teki B2 kararları ve §6 B2 ölçütleri, B1 incelemesi ve iki geliştirici teslimiydi. [Plan](plan.md) · [B1 incelemesi](b1-reviewer.md) · [B2 teslimi](b2-developer.md) · [Düzeltme 01](b2-remediation-01-developer.md)

## Bağımsız doğrulama

.NET SDK **10.0.405** ve Microsoft.Testing.Platform kullanıldı. Geliştirici teslimindeki §6 G tam çözüm sonucu **780 PASS, 0 FAIL, 0 SKIP**. Bağımsız koşular B2, bağlantılı B1 ve doğrudan satış regresyonlarıyla sınırlandı. Ek deneyler, test fixture’ının oluşturduğu geçici SQLite dosyalarında ve depo dışındaki bir test projesinde çalıştı.

| Bağımsız koşu | Çıkış | Sonuç |
| --- | --- | --- |
| Release derleme | 0 | 0 uyarı, 0 hata |
| Odaklı entegrasyon koşusu | 0 | 138 PASS, 0 FAIL, 0 SKIP. Depodaki 12 B2 vakası dahil. |
| Geçici deney projesi Release derlemesi | 0 | Son derlemede 0 uyarı, 0 hata |
| Geçici deney koşusu | 0 | 11 PASS, 0 FAIL, 0 SKIP. Aralarında aşağıdaki iki davranış kusurunu yeniden üreten testler var. |
| Kurtarma taraması hedefli tekrar | 0 | 1 PASS. 129 kaydın ilk tur sonunda kapandığı ayrıca doğrulandı. |
| Git diff denetimi | 0 | İzlenen değişikliklerde boşluk hatası bulunmadı. |

Koşuları yeniden üretmek için kullanılan komutlar aşağıda.

~~~powershell
git diff --check HEAD
dotnet build BusTicket.slnx -c Release -v:q
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory tests/BusTicket.IntegrationTests/bin/Release/net10.0 -- --filter-class '*ConnectingPurchaseTests' --filter-class '*ConnectingReservationTests' --filter-class '*ConnectingMigrationTests' --filter-class '*PurchaseTests' --filter-class '*IdempotencyTests' --filter-class '*SeatConcurrencyTests' --filter-class '*SweeperTests' --filter-class '*CompensationTests' --filter-class '*PnrTests' --filter-class '*TicketCancellationTests' --filter-class '*TicketPdfTests' --filter-class '*TripCancellationTests' --filter-class '*ErrorHandlingTests' --filter-class '*AuthorizationTests' --filter-class '*AppDbContextIsolationTests' --filter-class '*PersistenceConventionsTests' --filter-class '*CompanyDeactivationTests' --filter-class '*SecurityHeadersTests'
$probe = Join-Path $env:TEMP 'busticket-b2-review-11e260e1f9034b9f9e94d7acc2941584'
dotnet build (Join-Path $probe 'B2ReviewProbe.csproj') -c Release -v:q
dotnet test --test-modules B2ReviewProbe.dll --root-directory (Join-Path $probe 'bin/Release/net10.0') -- --filter-class '*B2IndependentProbe'
dotnet test --test-modules B2ReviewProbe.dll --root-directory (Join-Path $probe 'bin/Release/net10.0') -- --filter-method '*Scan_passes_two_page_boundaries_with_a_repeatably_failed_first_row'
~~~

## Tahsilat, firma payları ve TX-2

- **Tek kalıcı tahsilat.** Adaptör simülatörü yazma kilidi dışında çağırıyor. SQLite yazma işleminde üst kaydı ve operasyon anahtarını tekrar okuyor. Benzersiz **(Kind, BusinessKey)** indeksi süreçlerden bağımsız. Bariyerli eşzamanlı POST’lar aynı satın alma için tek başarılı **1.600 TL** tahsilat üretti. İki farklı firmanın **600 TL** ve **1.000 TL** payı kendi Booking kaydına ve aynı tahsilat referansına bağlandı. Toplamlar veritabanından karşılaştırıldı. Ayrı host ve yeniden gönderim aynı kalıcı operasyonu kullandı. [Adaptör](../../../src/BusTicket.Infrastructure/Payments/RecordedSimulatedGateway.cs#L18) · [EF kısıtları](../../../src/BusTicket.Infrastructure/Persistence/Configurations/ConnectingPurchaseConfigurations.cs#L53)
- **Kesin ret ve belirsizlik.** Teknik hata **202/Pending** ve sıfır operasyon üretti. GET durumu okudu ve ödeme çağrı sayısını artırmadı. Aynı anahtarla geçerli token tekrar verildiğinde onaylanabildi. Kesin ret **402/Declined** üretti, iki ayağı bıraktı ve geçerli token ile tekrar da 402 kaldı. Ayırt edilebilir bir test token’ı hata gövdesinde, operasyon kaydında, SQLite dosyasında ve WAL’da bulunmadı. Token, istek özetinin girdisi dışında. [POST akışı](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs#L17) · [Kanonik istek](../../../src/BusTicket.Application/Bookings/ConnectingReservationService.cs#L34)
- **Atomik onay.** TX-2 yazma kilidinde üst kaydı, tahsilatı, çocukları, iki firmanın uygunluğunu, seferleri, fiyat/saat/rotayı, aktarmayı ve tutulan koltukları denetliyor. İki farklı geçerli PNR, iki Booking onayı, dört bilet, satılan koltuklar, iki tahsis ve taslak silme tek commit’te. İlk PNR’nin ikinci ayakta tekrar üretilmesi ve yolcuların çapraz koltuk eşleşmesi sınandı. PNR benzersizliği ve koltuk başına tek aktif bilet ayrıca SQLite indeksleriyle korunuyor. [Kesinleştirme](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseSettlement.cs#L19) · [PNR ve bilet indeksleri](../../../src/BusTicket.Infrastructure/Persistence/Configurations/BookingConfigurations.cs#L18)
- **Geç TX-2 yazma hatası.** Geçici deneyde tetikleyici, ilk tahsis FK’si işlemin içinde yazılmışsa ikinci tahsis FK’sini durdurdu. Dışarıdan iki bekleyen Booking, dört bekleyen koltuk ve iki taslak kaldığı, PNR, bilet, Payment veya tahsis FK’si görünmediği doğrulandı. Aynı dosyayla yeni host açılıp kurtarma ile POST yarıştırılınca özgün tahsilat kimliği değişmeden iki PNR ve dört bilet üretildi. İkinci host ödeme simülatörünü çağırmadı. [TX-2 yazma ve commit](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseSettlement.cs#L43)

Bu idempotency garantisi kayıtlı simülatöre ait. Simülatör bir sonuç öneriyor ve parasal etkiyi SQLite commit’i oluşturuyor. Gerçek sağlayıcı entegrasyonunda tahsilat ve tazminat için sağlayıcı tarafında kalıcı idempotency anahtarları, belirsiz sonuçların güvenilir biçimde sorgulanması ve sağlayıcı ile yerel kayıtların uzlaştırılması gerekir. Yerel benzersiz indeks, sağlayıcıdaki parasal etkiyi tek başına sınırlayamaz.

## Kurtarma ve tazminat

| Senaryo | Bağımsız gözlem |
| --- | --- |
| TX-1 sonrası ve tahsilat commit’inden önce | Simülatör kesintisi ve SQLite INSERT hatası ayrı vakalarda sınandı. Yeni host aynı niyeti beklemede buldu. Tekrar sağlanan token ile tek kalıcı tahsilat ve dört bilet oluştu. |
| Tahsilat commit’i sonrası, TX-2 içinde | İkinci PNR öncesi hata ve ikinci tahsis FK’si sırasında SQLite yazma hatası onayı geri aldı. Yeni host mevcut tahsilat üzerinden onayladı. |
| TX-2 commit’i sonrası HTTP iletimi | Geçici Kestrel deneyinde istemci **201** başlıklarını ve JSON gövdesinin ilk baytını aldıktan sonra bağlantıyı kapattı. Sunucu **RequestAborted** sinyalini gördü. Yeni host by-key ve POST tekrarında aynı üst kimliği döndürdü. SQLite’ta bir tahsilat ve dört bilet vardı. |
| Tazminat commit’i sonrası | Tazminatı kaydedip üst durum güncellemesini durduran tetikleyiciyle ilk hostta **CompensationPending** ve iki kalıcı operasyon gözlendi. İkinci host simülatörü çağırmadan **Compensated** yaptı. |
| HTTP ve canlı arka plan görevi | Aynı SQLite dosyasındaki iki hostta canlı süpürücü ve POST, birer simülatör iadesine kadar ilerledi. SQLite’ta tek başarılı tam tazminat, özgün tahsilat FK’si ve eşit tutar kaldı. Bilet veya tahsis oluşmadı. |
| Süre dolumu ve terminal tekrar | Geciken simülatörden önce süre dolumu kilidi kazandığında iki ayak bırakıldı ve gecikmiş çağrı sıfır tahsilat üretti. Kalıcı tahsilatlı süresi dolmuş grup tam tazminata gitti. Ret, onay ve tazminat terminal tekrarları ek parasal etki üretmedi. Kesin zaman sınırındaki farklı yol B2-R01’de. |
| 64 kayıt sınırı ve hata yalıtımı | 130 aday hazırlandı. İlk kaydın durum yazısı iki tur boyunca tetikleyiciyle sürekli başarısız oldu. İlk turda üçüncü parti dahil diğer **129** grup kapandı, **258** çocuk başarısız duruma geçti ve 129 taslak silindi. İlk grubun iki çocuğu ve taslağı korundu. İkinci tur hata veren ilk grubu yeniden denedi. |

Kesinti noktaları servis, PNR ve SQLite hata enjeksiyonlarıyla sınandı. Yeniden başlatma deneyleri aynı dosyada bağımsız hostlar kullandı. Kestrel deneyi taşıma katmanında gerçek bağlantı kapanmasını kapsadı. İşletim sistemi düzeyinde zorla süreç sonlandırma denenmedi. [Kurtarma taraması](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseRecovery.cs#L25) · [Depodaki yeniden başlatma vakaları](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs#L186)

## API, yetki ve Düzeltme 01

- POST ilk satışta **201 + Location**, aynı anahtarla onay tekrarında **200 + Idempotent-Replayed**, bekleyen işlemde **202 + Location** döndürdü. Aynı kullanıcı ve anahtarda farklı geçerli gövde **422** üretti. Kesin ret **402**, süre sonu ve tamamlanmış tazminat **409**, kesin tazminat reddi **502** olarak gözlendi. Eksik anahtar ve eksik cinsiyet için **400** alındı. [Controller](../../../src/BusTicket.Api/Controllers/ConnectingPurchasesController.cs#L11) · [Durumdan hata eşlemesi](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs#L57)
- Yolcu politikası ve sorgudaki **UserId** kısıtı doğrulandı. Oturumsuz istekte **401**, firma rolünde **403**, yabancı kimlik ve by-key isteğinde **404**, yabancı koleksiyonda boş sonuç gözlendi. Sahip koleksiyonu yeni → eski sıralanıyor. Salt okunur GET deneyinde satın alma ya da parasal operasyon oluşmadı. Bekleyen ve kesin ret yanıtlarında **no-store** görüldü. Detay ve by-key sorgularının SQLite kilit davranışı B2-R02’de. [Sahiplik ve durum sorguları](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs#L79)
- Düzeltme 01 ayak ayrıntısını tazminat talimatıyla aynı commit’te saklıyor. İkinci seferin iptalinde **legIndex=2** ve **purchaseId** vardı, **seatNumbers** alanı yoktu. Yalnız ikinci ayağın 2 numaralı koltuğu bırakıldığında **seatNumbers=[2]** döndü. İlk yanıt ve tekrar aynı üst kimliği ve beklenen kodu taşıdı. Yeni hostta tekrarlanan **502** de **compensation_failed**, aynı **purchaseId**, **legIndex=2** ve yalnız **seatNumbers=[2]** verdi. Yabancı kullanıcının iki lookup çağrısı **404** verdi ve özel hata ayrıntısını içermedi. İki başarısız çocuk, sıfır bilet/tahsis ve özgün toplamla tek tazminat operasyonu veritabanında kontrol edildi. [Ayak hatasının saklanması](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseSettlement.cs#L65) · [ProblemDetails alanları](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs#L64)

## Fixture, migration ve regresyon

- **BusTicketApiFactory** yansıma ile tek public kurucu gösterdi. Paylaşılan geçici dosya kurucusu internal. xUnit fixture kullanan mevcut sınıflar odaklı koşuda geçti. Aynı SQLite dosyasındaki iki hostta servis sağlayıcı, ödeme simülatörü ve PNR üreticisinin nesne kimlikleri farklıydı. İlk hosta eklenen PNR kuyruğu ikinci hostta paylaşılmadı. Dosyanın sahibi dış fixture olduğunda ilk hostun kapanışı veritabanını korudu. [Fixture](../../../tests/BusTicket.IntegrationTests/Infrastructure/BusTicketApiFactory.cs#L23)
- **Migration ve model.** Yeni migration nullable TEXT sütunu ekliyor. Designer ile snapshot model gövdeleri eşleşti. B1 şemasında oluşturulan üst kayıt, yükseltmeden sonra kimlik, sahip, anahtar, durum, sürüm ve **1.600 TL** toplamını korudu. Yeni sütun eski satırda null, **HasPendingModelChanges()** false ve **pragma_foreign_key_check** ihlal sayısı sıfırdı. Mevcut yükseltme testi doğrudan bilet, iade, PNR ve filtreli indeksin korunduğunu doğruladı. [Migration](../../../src/BusTicket.Infrastructure/Persistence/Migrations/20261212000000_AddConnectingLegFailure.cs#L5) · [Snapshot](../../../src/BusTicket.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs#L220)
- **B1 ve doğrudan satış.** Ayırma, koltuk yarışı, doğrudan satın alma, PNR, yolcu/firma iptali, PDF sahipliği, API hata ve güvenlik başlıkları testleri geçti. Doğrudan liste grup çocuklarını eliyor ve sahip, grup ayağını eski PNR adresinden açabiliyor. Tekil süpürücü bağlı çocuğu seçimde ve yazma işlemi içinde eliyor. Hosted service her iki işi ayrı scope ile çağırıyor. [Liste ve PNR](../../../src/BusTicket.Application/Bookings/BookingService.cs#L109) · [Tekil süpürücü](../../../src/BusTicket.Application/Bookings/BookingSweeper.cs#L31) · [Hosted service](../../../src/BusTicket.Infrastructure/BackgroundJobs/BookingSweeperService.cs#L25)
- **Paket sınırı.** Farkta B3 bilet iadesi yönlendirmesi, B4 Web değişikliği, güvenlik paketi, analiz kuralı veya uyarı ayarı değişikliği bulunmadı. B2 API’si doğrudan çağrılabilir. Plan §5 uyarınca dış ortama açılması, grup bilet iadelerinin B3’e bağlanmasından sonraya ait. [Plan §5](plan.md#5-sahiplik-ve-uygulamaya-geçiş-koşulları)

## Bulgular

### B2-R01 · P1 · Son kullanım anında başarılı tahsilat kaydedilebiliyor

Beklenen, **now >= ExpiresUtc** olduğunda yeni tahsilat olmaması. Adaptör, yazma kilidi altında süreyi denetledikten sonra operasyonun zaman damgası için saati yeniden okuyor. Bu ikinci okuma son kullanım anına ulaşmış olsa bile INSERT ve commit devam ediyor. Kontrollü saat deneyinde kilit içi kontrol **ExpiresUtc − 1 ms**, sonraki okuma **ExpiresUtc** döndürdü. SQLite, **CreatedUtc = ExpiresUtc** olan başarılı **1.600 TL** tahsilatı kaydetti. Süpürücü, beklenen tahsilatsız **Expired** yerine tam tazminata geçti. İzin verilen kesin tazminat reddi sonucu da enjekte edildiğinde kalıcı durum **CompensationFailed**, POST tekrarı **502** ve para kaydında başarılı tahsilat ile reddedilmiş tazminat kaldı. Her iki deneyde sıfır bilet vardı. [İki saat okuması ve commit](../../../src/BusTicket.Infrastructure/Payments/RecordedSimulatedGateway.cs#L31) · [Süre sınırı ve tazminata geçiş](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseSettlement.cs#L38)

**Hedefli tekrar.** Süre sınırını SQLite yazma işlemi içindeki tahsilat kaydına bağlayıp saat kontrolü ile yazım arasındaki aralığı kapatın. Kontrollü saati kilit içindeki denetim ile kalıcı yazım arasında son kullanım anına ilerletin. HTTP **409** ve **Expired**, sıfır tahsilat/tazminat/Payment/bilet ve iki çocuk için koltukların serbest kalmasını doğrulayın. Süresi içinde kaydedilmiş bir tahsilat için mevcut tam tazminat yolu da geçmeli.

### B2-R02 · P2 · Salt okunur detay ve by-key sorguları SQLite yazma kilidi alıyor

Beklenen, WAL açıkken durum sorgusunun ilgisiz bir yazma işleminden bağımsız olarak son commit edilmiş tutarlı görüntüyü okuyabilmesi. **GetAsync** ertelenmeyen SQLite işlemi açıyor. Geçici bağlantı zaman aşımı kısaltılarak ayrı bağlantıda **BEGIN IMMEDIATE** tutulduğunda aynı satın almanın koleksiyonu **200**, detay ve by-key uçları **409 concurrency_conflict** döndürdü. Kilit kalkınca by-key **200** döndü ve ödeme çağrı sayısı sabit kaldı. Bu kilit, yanıtı kaybolan bir işlemin durumunu öğrenmeyi geciktiriyor ve 409 iş kuralı yanıtlarıyla aynı HTTP durumunu kullanıyor. [Durum detayı işlemi](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs#L91) · [SQLite işlem sözleşmesi](../../../src/BusTicket.Application/Abstractions/IApplicationDbContext.cs#L57) · [Busy eşlemesi](../../../src/BusTicket.Api/Middleware/GlobalExceptionHandler.cs#L67)

**Hedefli tekrar.** Detay ve by-key için tutarlı bir SQLite okuma işlemi kullanıldığında, ayrı yazma bağlantısı kilidi tutarken her ikisinin de önceki tutarlı durumu **200** ile okuduğunu ve hiçbir parasal operasyon oluşturmadığını doğrulayın.

### B2-R03 · P3 · Gerçek HTTP iletim kesintisi için kalıcı test yok

Depodaki onay sonrası yeniden başlatma vakası ilk POST’un **201** yanıtını alıp sonraki hostta kimliği anahtardan buluyor. İlk yanıt gövdesinin iletimi sırasında kesinti enjekte edilmiyor. Bu nedenle kalıcı test, taşıma kesintisinin yeniden deneme sonucunu değiştirdiği bir regresyonu yakalayamayabilir. Geçici gerçek Kestrel deneyinde bir JSON baytından sonra istemci bağlantısının kapanması, sunucunun iptal sinyali ve yeni hosttaki tek tahsilatla aynı satın alma sonucu doğrulandı. Açık kalan risk kalıcı regresyon kapsamıyla sınırlı. [Mevcut vaka](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs#L198)

**Hedefli tekrar.** Kalıcı bir test eklenirse ilk gövde baytında bağlantıyı kapatın. Yeni hostta by-key ve aynı anahtarla POST’un aynı üst kimliği ve iki PNR’yi döndürdüğünü, DB’de bir tahsilat, iki tahsis ve dört bilet kaldığını doğrulayın.

## Kabul kararı

B2-R01 B2 kabulünden önce düzeltilmeli. B2-R02 ve B2-R03 tek başlarına kabulü engellemiyor.

CHANGES REQUIRED — NOT READY
