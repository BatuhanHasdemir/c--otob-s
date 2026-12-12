# BusTicket B3 bağımsız kabul incelemesi · 12 Aralık 2026

Zorunlu Release derlemesi ve tam çözüm testi geçti. SQLite kayıtları tek tahsilat, iki firma tahsisi ve her bilet iadesi için tek kalıcı parasal etkiyi doğruladı. Açık bulgular, eşzamanlı kurtarma sırasında yönetim yanıtının eski bir iade durumunu gösterebilmesi ve kurtarma sorgusunun geçmiş iadeler büyüdükçe yapabileceği ek okumadır.

## Git kapsamı

- **Dal ve B3 tabanı** · `feat/connecting-trips-purchase`, HEAD ve izlenen origin `f8edb08cca0cb5c4b787389295e7739c9afe83bf` (B2), ileride/geride 0/0. Stage B başlangıcı `ec3dfbeea60bbf0832def0c3ace58c5b14c7e119`. Kabul ölçütü plan §6 B3 ve mali, kalıcılık, iptal ve sahiplik sözleşmeleri §2–5. [Plan](plan.md)
- **İncelenen çalışma ağacı** · Staging boştu. Aşağıdaki altı izlenen değişiklik ve iki izlenmeyen kaynak/test dosyası ile üç izlenmeyen geliştirici teslimi incelendi. Geçerli bir `AGENTS.md` bulunmadı. [B3 teslimi](b3-developer.md) · [Düzeltme 01](b3-remediation-01-developer.md) · [Düzeltme 02](b3-remediation-02-developer.md)
- **Kapsam** · B3 farkı iade yürütme, kurtarma, firma yanıtı ve yönetim metni ile ilgili testlerle sınırlı. Paket referansı, migration veya model snapshot farkı, B4 checkout sayfası ya da B4 yönlendirmesi yok. İnceleme çalışma ağacına yalnız bu raporu ekledi.

| İncelenen kod ve test | Git durumu | İçerik kimliği |
| --- | --- | --- |
| [ConnectingPurchaseRecovery.cs](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseRecovery.cs) | Değişmiş | `b5d99dc78d12` |
| [ConnectingRefundService.cs](../../../src/BusTicket.Application/Bookings/ConnectingRefundService.cs) | İzlenmiyor | `6b68a00b21a2` |
| [RefundExecutor.cs](../../../src/BusTicket.Application/Bookings/RefundExecutor.cs) | Değişmiş | `5126134ac339` |
| [TripCancellationService.cs](../../../src/BusTicket.Application/Trips/TripCancellationService.cs) | Değişmiş | `3390971f16e4` |
| [TicketContracts.cs](../../../src/BusTicket.Contracts/Bookings/TicketContracts.cs) | Değişmiş | `3019f26a9662` |
| [TripForms.cs](../../../src/BusTicket.Web/Management/TripForms.cs) | Değişmiş | `f7d5d78c1f9a` |
| [ConnectingMigrationTests.cs](../../../tests/BusTicket.IntegrationTests/Persistence/ConnectingMigrationTests.cs) | Değişmiş | `5ee1d1fd2d2c` |
| [ConnectingRefundTests.cs](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs) | İzlenmiyor | `8f7012f88826` |

## Bağımsız doğrulama

.NET SDK **10.0.405**, Microsoft.Testing.Platform, gerçek API hattı ve geçici SQLite dosyaları kullanıldı. Standart derleme ve tam çözüm komutları plan §6 G uyarınca birer kez çalıştırıldı. Ek deneyler ayrı geçici projede ve arşivlenmiş tabanın geçici kopyasında çalıştı. Yönetim mesajı doğrulaması gerçek `CompanyTripRules.CancelledMessage` işlevini çağırdı.

| Koşu | Çıkış | Gözlenen sonuç |
| --- | ---: | --- |
| Standart Release derleme | 0 | 0 uyarı, 0 hata |
| Zorunlu tam çözüm testi | 0 | 799 başarılı, 0 başarısız, 0 atlandı |
| B3, migration ve doğrudan bilet/firma iptali odaklı koşu | 0 | 39 başarılı, 0 başarısız, 0 atlandı |
| `ec3dfbe` eski API test projesi derlemesi | 0 | 0 uyarı, 0 hata |
| Eski API’de geçmiş satış ve iade oluşturma | 0 | 1 başarılı, 0 başarısız, 0 atlandı |
| Geçici bağımsız deney projesi derlemesi | 0 | 0 uyarı, 0 hata |
| Bağımsız deneyler | 0 | 5 başarılı, 0 başarısız, 0 atlandı. Yarış deneyi B3-R01’deki kusuru doğrular. |
| `git diff --check HEAD` | 0 | Boşluk hatası yok. Git, değiştirilmiş migration test dosyası için sonraki dokunuşta LF→CRLF uyarısı verdi. |

~~~powershell
git status --short --branch --untracked-files=all
git diff --check HEAD
dotnet --version
dotnet build BusTicket.slnx -c Release -v:q
dotnet test --solution BusTicket.slnx -c Release --no-build
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory tests/BusTicket.IntegrationTests/bin/Release/net10.0 -- --filter-class '*ConnectingRefundTests' --filter-class '*ConnectingMigrationTests' --filter-class '*TicketCancellationTests' --filter-class '*TicketPdfTests' --filter-class '*TripCancellationTests'

$probe = 'C:/Users/Windows11/AppData/Local/Temp/busticket-b3-review-c3e6aa34f5e84b3ca8c9569c856d6364'
$legacy = $probe + '-legacy'
$env:BUSTICKET_B3_REVIEW_LEGACY_DIR = $probe
# Arşiv hazırlığı ve iki deney projesinin dosyaları yalnız geçici dizinlerde.
git archive --format=zip -o (Join-Path $probe 'legacy-ec3dfbe.zip') ec3dfbe
Expand-Archive -LiteralPath (Join-Path $probe 'legacy-ec3dfbe.zip') -DestinationPath $legacy
Push-Location -LiteralPath $legacy
dotnet build tests/BusTicket.IntegrationTests/BusTicket.IntegrationTests.csproj -c Release -v:q
dotnet test --test-modules BusTicket.IntegrationTests.dll --root-directory tests/BusTicket.IntegrationTests/bin/Release/net10.0 -- --filter-class '*B3ArchivedSchemaSeed'
Pop-Location
dotnet build (Join-Path $probe 'B3ReviewProbe.csproj') -c Release -v:q
dotnet test --test-modules B3ReviewProbe.dll --root-directory (Join-Path $probe 'bin/Release/net10.0') -- --filter-class '*B3IndependentScenarios' --filter-class '*B3HistoricUpgradeProbe'
~~~

## Tahsilat, tahsis ve iade

- İki yolculu, farklı firmalı satışta tek **1.600,10 TL** başarılı tahsilat ile **600,10 TL** ve **1.000,00 TL** `Payment` tahsisleri oluştu. Tahsisler iki ayrı `Booking` ve PNR ile aynı tahsilat referansına bağlı. Tam firma iptallerinde dört başarılı `TicketRefund` toplamı tam olarak **1.600,10 TL** oldu. Denetlenen zincir `Refund.Id → TicketRefund.BusinessKey → ChargeId`, `Refund.PaymentId → Payment → Booking → Trip → Company` ve `ConnectingPurchaseLeg.AllocationPaymentId` alanlarını birleştirdi. [Kesinleştirme ve tahsis](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseSettlement.cs#L48) · [SQLite ilişki doğrulamaları](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L65) · [İki firmanın tam iadesi](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L318)
- Kayıt sırasında yazma kilidinde bilet, doğrulanmış satın alma, `Booking`, tahsis, sefer, firma ve başarılı tahsilat yeniden doğrulanıyor. Sınır hesabı, `Refund.Status` değeri hâlâ `Pending` olan kalıcı başarılı operasyonları da topluyor. Kalıcı testte önceki operasyon **600 TL** iken ikinci ayağın sonraki **450 TL** iadesi **1.000 TL** pay tavanında durdu. Bağımsız negatif kontrolde ilk ayağın geçmiş başarılı tutarı SQLite’ta **650,10 TL** olarak bozuldu. Diğer ayağın ilk **500 TL** iadesi işlendi. İkincisi kendi payına sığmasına rağmen toplam **1.650,10 TL** olacağı için yazılmadı. Tekrarlanan tarama sonucu değiştirmedi. [Kilit ve operasyon kaydı](../../../src/BusTicket.Application/Bookings/ConnectingRefundService.cs#L79) · [Bağ ve tutar denetimleri](../../../src/BusTicket.Application/Bookings/ConnectingRefundService.cs#L104) · [Pay tavanı testi](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L297)
- Olağan doğrudan `Payment` eski sağlayıcı yolunda kaldı. Aynı seferde bir doğrudan ve iki aktarmalı bilet için firma yanıtı **1.500 TL** tamamlandı gösterdi. Tutarın **1.000 TL**’si aktarmalı operasyon defterinde, **500 TL**’si doğrudan iade kaydındaydı. Doğrudan iade için `TicketRefund` operasyonu oluşmadığını migration deneyi de doğruladı. [Yönlendirme ve doğrudan sağlayıcı](../../../src/BusTicket.Application/Bookings/RefundExecutor.cs#L34) · [Karma satış ve firma toplamı](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L131)

## Yolcu ve firma iptali

- İki ayak ayrı senaryolarda seçildi. 12 saat kala **%90**, 719 dakika ve tam 2 saat kala **%50**, 119 dakika kala **%0** uygulandı. **300,05 TL × %50 → 150,03 TL** ile kuruşa yuvarlama doğrulandı. Bilet iptali ve koltuğun `Available` olup rezervasyon bağının silinmesi birlikte kaydedildi. %0’da iade talimatı ve parasal operasyon sayısı sıfırdı. Seçilen ayağın diğer yolcusu ile karşı ayağın aktif bileti erişilebilir kaldı. İkinci iptal ve iptal edilmiş PDF **409**, diğer ayağın aktif PDF’si **200** verdi. [Yolcu işlemi](../../../src/BusTicket.Application/Tickets/TicketService.cs#L49) · [Oran ve koltuk testleri](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L99)
- İlk ayağın kalkışından sonra o ayaktaki yolcu iptali **422** döndü. İkinci firma kendi seferinin aktif doğrudan ve aktarmalı biletlerini **%100** iade etti. İlk ayağın biletleri aktif kaldı ve PDF erişimi sürdü. Firma iptal edilen seferi `Cancelled` yapar. Bu sefer halka açık satış ve koltuk haritasından çıkar. İptal edilmiş seferde geçmiş `TripSeat` kayıtlarının korunması mevcut doğrudan davranışla uyumlu. [Firma işlemi](../../../src/BusTicket.Application/Trips/TripCancellationService.cs#L36) · [Satılabilir sefer filtresi](../../../src/BusTicket.Application/Trips/TripSearchService.cs#L77) · [Kalkış sonrası karma senaryo](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L131)

## Eşzamanlılık, yeniden başlatma ve kalıcı kurtarma

- Yolcu ve firma işlemleri bilet durumunu SQLite yazma kilidinde okuyor. `Refund.TicketId` benzersizliği ikinci koruma. Bariyerle firma önce, yolcu önce ve aynı tahsise bağlı iki farklı biletin paralel iptali denendi. HTTP devam ederken aynı kurtarma hizmeti çalıştı. İki bilette tam firma, yolcu ardından firma ve iki yolcu iptali sırasıyla **1.000 TL**, **950 TL** ve **900 TL** üretti. Her senaryoda iki emir ve `Refund.Id` başına tek operasyon kaldı. [Yolcu işlem kilidi](../../../src/BusTicket.Application/Tickets/TicketService.cs#L56) · [Benzersiz bilet iadesi](../../../src/BusTicket.Infrastructure/Persistence/Configurations/BookingConfigurations.cs#L75) · [Bariyer testleri](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L235)
- Sağlayıcı simülatörünün çağrısı kilit dışında bir sonuç hazırlar. Parasal etki, SQLite operasyon kaydının commit’iyle gerçekleşir. Aynı girişim paralel olarak simülatör çağrısı yapabilse de yazma kilidindeki ikinci anahtar denetimi ve benzersiz `(Kind, BusinessKey)` indeksi ikinci parasal etkiyi engelledi. Kayıt başarılı ve durum güncellemesi başarısız olduğunda yeni host sonucu doğrudan defterden aldı ve sıfır yeni sağlayıcı çağrısı yaptı. Kayıt öncesi teknik kesintide iki `Pending` emir yeni hostta birer kez işlendi. Kalıcı kesin ret `Failed` oldu ve yeniden denenmedi. Önceki iptal isteğinin tekrarı **409** verdi. [İki commit ve yeniden okuma](../../../src/BusTicket.Application/Bookings/ConnectingRefundService.cs#L36) · [Benzersiz operasyon anahtarı](../../../src/BusTicket.Infrastructure/Persistence/Configurations/ConnectingPurchaseConfigurations.cs#L53) · [Yeni host ve kesin ret testleri](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L186)
- Bağımsız deneyde yedi aktarmalı satışın **70** bilet iadesi aynı dosyada kaydedildi. İlk host kapandı. Kimliğe göre ilk iadenin durum yazımı kalıcı tetikleyiciyle engellenirken, yeni hostun gerçek zamanlayıcısı ilk partinin kalanlarını ve ikinci partiyi tamamladı. SQLite’ta **69 Succeeded, 1 Pending**, **70 başarılı iade operasyonu**, toplam **28.001,75 TL** ve yeni hostta **0 sağlayıcı iade çağrısı** kaldı. İkinci sayfa `Id > @after_Value` kullandı. İki sayfanın sorgu planında mevcut ilişki indeksleri ve geçici sıralama görüldü. [Kurtarma taraması](../../../src/BusTicket.Application/Bookings/ConnectingRefundService.cs#L12) · [Kurtarma bağlantısı](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseRecovery.cs#L25) · [Hosted service çağrısı](../../../src/BusTicket.Infrastructure/BackgroundJobs/BookingSweeperService.cs#L40)

## Yetkilendirme, denetim ve yönetim

- Yabancı yolcu iki PNR, iki biletin iade teklifi, PDF ve iptali ile grup detayı için **404** aldı. Her iki firma için karşı firmanın sefer detayı ve iptali **404** döndü. Kendi ayağındaki biletin denetiminde ayak fiyatı görünürken yolcu adı yoktu. Karşı firmanın bilet geçmişi ve iade girdileri görünmedi. [PNR sahipliği](../../../src/BusTicket.Application/Bookings/BookingService.cs#L120) · [Grup sahipliği](../../../src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs#L79) · [Bilet sahipliği](../../../src/BusTicket.Application/Tickets/TicketService.cs#L152) · [İzolasyon testi](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L157)
- Bağımsız 70 iade deneyinde iki şirketin HTTP denetim yanıtlarındaki talimat tutarları sırasıyla **10.501,75 TL** ve **17.500 TL** oldu. Bunlar SQLite’taki kendi `Payment` tahsis ve iade kayıtlarıyla eşleşti. Her dönen satır kendi `CompanyId` değerini taşıdı. Arka planın yazdığı **69** durum değişikliğinde aktör boş, firma ise `Payment → Booking → Trip` zinciriyle doğrulanan şirketti. Denetim alan listesi firma payı, bilet fiyatı ve ilgili kimliklerle sınırlı. Paylaşılan üst tahsilat operasyonu ve yolcu adı firma denetimine alınmıyor. [Denetim alanları](../../../src/BusTicket.Infrastructure/Audit/AuditPolicy.cs#L141) · [Firma çözümleme](../../../src/BusTicket.Infrastructure/Audit/AuditCompanyResolver.cs#L29) · [Şirket sorgusu](../../../src/BusTicket.Application/Audit/AuditLogService.cs#L29)
- `RefundedAmount` toplam talimat anlamını ve mevcut DTO kurucu sözleşmesini koruyor. `SucceededRefundAmount` başarılı durumdaki tutarı, bekleyen ve başarısız alanları kendi durumlarındaki adetleri veriyor. Kararlı senaryolarda **1.000 TL talimat / 0 TL tamamlanan / 2 bekleyen** ve **600,10 TL talimat / 0 TL tamamlanan / 2 başarısız** yanıtları SQLite ile uyumluydu. Web metni tamamlanan tutarla talimat ve bekleyen adetlerini ayrı gösterdi. Eski yanıtta yeni alan eksikse önceki tutar metni korunuyor. B3-R01, kurtarma aynı yanıt hazırlanırken tamamlandığında görülen sapmadır. [Yönetim cevabının hesaplanması](../../../src/BusTicket.Application/Trips/TripCancellationService.cs#L79) · [Sözleşme](../../../src/BusTicket.Contracts/Bookings/TicketContracts.cs#L26) · [Yönetim metni](../../../src/BusTicket.Web/Management/TripForms.cs#L192)

## Düzeltmeler ve regresyon

- **Düzeltme 01.** İki yerde `Assert.NotNull(leg.Booking)` ve `Assert.NotNull(leg.Booking.Pnr)` çalışma zamanında doğrulama yapıyor. İlk test aynı PNR ile kalan biletin aktifliğini, ikinci test yabancı yolcunun iki PNR’sinin de **404** verdiğini kontrol etmeyi sürdürüyor. CS8602 giderilirken bu kontroller korundu. [Birinci doğrulama](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L105) · [İkinci doğrulama](../../../tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs#L164)
- **Düzeltme 02, kök neden.** Ayrı geçici DB’de çalışan güncel API, `AddAuditLogs` seviyesine geri alındı. İptal, bilet durumunu ve koltuk bırakmayı yazdı. `RefundExecutor` 36. satırdaki tahsis sorgusu SQLite hata 1, `no such table: ConnectingPurchaseLegs` verdi. HTTP **500**, doğrudan iade çağrısı **0**, iade satırı `Pending` olarak gözlendi. Güncel hostun arkasında canlı şema düşürmek desteklenmez. Yeniden başlatılan host ileri migration’ları uygulayınca kalan bilet **200** ile iptal edildi ve doğrudan sağlayıcı çağrıldı. [Başlangıç migration’ı](../../../src/BusTicket.Infrastructure/Persistence/DatabaseInitializer.cs#L13) · [Tahsis sorgusu](../../../src/BusTicket.Application/Bookings/RefundExecutor.cs#L34)
- **Düzeltme 02, testin kapsamı.** Kalıcı test eski şemadayken başarılı iade satırını okuyor ve aktarma migration’ının beklediğini doğruluyor. İlk satış ve ilk iptal güncel şemada hazırlanıyor. Yükseltme sonrası aynı iade ve `Payment` kimlikleri, `Booking`, PNR, bilet ilişkileri, FK kontrolü ve aktif biletin filtreli benzersiz indeksi sınanıyor. Kalan bilet güncel şema hazır olduktan sonra HTTP üzerinden iptal ediliyor. İki başarılı iade, iki sağlayıcı çağrısı ve sıfır aktarma operasyonu doğrulanıyor. Remediation 02 değişikliği test hazırlığındadır. [Kalıcı migration testi](../../../tests/BusTicket.IntegrationTests/Persistence/ConnectingMigrationTests.cs#L19)
- **Gerçek eski veriyle bağımsız yükseltme.** Arşivlenmiş `ec3dfbe` API’si, son migration’ı `AddAuditLogs` olan sıfırdan bir SQLite dosyasında **1.000,50 TL** ödeme, iki bilet ve **450,23 TL** başarılı iade üretti. Eski host kapatıldı. Dosya kopyasının eski şeması ve başarılı iade satırı yeni host başlamadan salt okunur sorgulandı. Güncel host ilk API çağrısından önce her iki aktarma migration’ını uyguladı. Model snapshot farkı ve FK ihlali bulunmadı. Kimlikler, PNR, sağlayıcı referansı ve filtreli indeks korundu. Kalan aktif biletin PDF’si **200**, iptal **200** ve ikinci **450,23 TL** iade başarılıydı. İki iade aynı `Payment` kimliğine bağlı kaldı.
- **B1 ve B2.** Tam koşuda B1 iki ayak atomik ayırma, geri alma, koltuk ve komşu yarışları ile tekil süpürücü izolasyonu geçti. B2 tek tahsilat ve iki PNR, tekrar, süre sınırı, yeni host ve tam tazminat senaryoları geçti. B2-R02 (**P2**, salt okunur sorguda yazma kilidi) ve B2-R03 (**P3**, gerçek HTTP iletim kesintisinin kalıcı regresyon testi) önceki kapsam ve derecelerinde açık. B3 için ayrıca gerçek ağ kesintisi üretilmedi. İşlem kaybı SQLite hata enjeksiyonu ve bağımsız host ile sınandı. [B1 testleri](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingReservationTests.cs#L109) · [B2 testleri](../../../tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs#L42) · [B2 yeniden inceleme](b2-remediation-02-reviewer.md)

## Bulgular

### B3-R01 · P2 · Firma iptali yanıtında tamamlanmış iade bekliyor görünebiliyor

**Beklenen** · İptal yanıtının özetindeki tutar ve adetler yanıt hazırlanırken kaydedilmiş iade durumlarından hesaplanmalı. **Gözlenen** · `RefundExecutor` her aktarmalı iadeyi sırası geldiğinde kendi izlenen nesnesine yüklüyor. `TripCancellationService` özet için aynı nesneleri daha sonra tekrar kullanıyor. İlk satırın yeniden yüklenmesinden sonra arka planın kaydettiği değişiklik HTTP bağlamına yansımıyor. [RefundExecutor.cs:42–47](../../../src/BusTicket.Application/Bookings/RefundExecutor.cs#L42) · [TripCancellationService.cs:79–88](../../../src/BusTicket.Application/Trips/TripCancellationService.cs#L79) · [TripForms.cs:192–198](../../../src/BusTicket.Web/Management/TripForms.cs#L192)

**Yeniden üretim** · Aynı seferde iki adet **500 TL** aktarmalı biletle firma iptalini başlat. İlk iadenin durum yazımını tetikleyiciyle kes ve ikinci simülatör çağrısını bariyerde beklet. Tetikleyiciyi kaldırıp kurtarmayı çalıştır. HTTP bariyeri açılmadan önce SQLite ve denetim izi iki başarılı iade gösterir. HTTP **200** yanıtı ise `RefundedAmount=1000`, `SucceededRefundAmount=500`, `PendingRefundCount=1`, `FailedRefundCount=0` döndürür. Web metni **“1 iade bekliyor.”** gösterir. Geçici deney `Cancellation_response_exposes_a_stale_pending_status_after_recovery_finishes_both` bunu tekrar üretti.

**Etki ve hedefli tekrar** · İptal bildirimi firmaya eksik tamamlanmış tutar ve fazla bekleyen adet gösteriyor. Defterde iki doğru parasal operasyon ve doğru denetim satırları kalıyor. Sonuçlar hazırlanırken bu isteğin `Refund.Id` kümesini tek güncel, izlemesiz sorguda tekrar okumak sapmayı giderir. Aynı bariyerle HTTP yanıtında **1.000 TL tamamlanan, 0 bekleyen**, iki operasyon ve iki başarılı audit kaydı doğrulanmalı.

### B3-R02 · P3 · Kurtarma sorgusu geçmiş iade satırlarını da tarıyor

**Beklenen** · Sayfalama ve indeksler tarama maliyetini bekleyen işlere yakın tutmalı. **Gözlenen** · İlk ve ikinci sayfanın gerçek SQL’i üzerinde `EXPLAIN QUERY PLAN`, `IX_ConnectingPurchases_State_ExpiresUtc` → ayak PK’si → `IX_Refunds_PaymentId` yolunu ve `USE TEMP B-TREE FOR ORDER BY` adımını gösterdi. `Pending` filtresini karşılayan bir iade indeksi yok. SQL 64 sonuçla sınırlı ve doğru ilerliyor. Her sorguda ilgili tahsislerin tamamlanmış iadeleri de okunabilir. [ConnectingRefundService.cs:14–32](../../../src/BusTicket.Application/Bookings/ConnectingRefundService.cs#L14) · [Refund indeksleri](../../../src/BusTicket.Infrastructure/Persistence/Configurations/BookingConfigurations.cs#L73)

**Etki ve hedefli tekrar** · Tarihsel kayıt sayısı büyüdükçe boş veya az dolu turlar ek okuma ve sıralama yapabilir. Bu deney gecikme ya da iş açlığı göstermedi. Üretim hacmi için süre ölçülmedi. Bekleyen bilet iadelerine özgü sıralı kısmi indeks, tamamlanmış satırların çoğunlukta olduğu bir örnekte gerçek sorgu planı ve 70 kayıtlık ilerleme deneyiyle değerlendirilebilir.

Her iki bulgu kabul açısından engelleyici olmayan düzeyde. Zorunlu ek düzeltme yok.

APPROVED — READY FOR USER DECISION

