# BusTicket B2 geliştirici teslimi

**Durum: Derleme FAIL, test kapısı SKIP.** B2 kabulü açık. Başlangıç revizyonu `bdc0c8087da42aca37be7e632b0d458e78365da0`, dal `feat/connecting-trips-purchase`. Çalışma ağacı başlangıçta temizdi. Teslim bu daldaki yerel değişikliklerden oluşuyor. Yetki dayanağı proje sahibinin B2 görevlendirmesi ve bağımsız B1 kabulü.

## Değişen dosyalar

| Dizin | Dosyalar |
| --- | --- |
| src/BusTicket.Api/Controllers | ConnectingPurchasesController.cs |
| src/BusTicket.Contracts/Bookings | ConnectingPurchaseContracts.cs |
| src/BusTicket.Domain/Bookings | ConnectingPurchase.cs |
| src/BusTicket.Application | DependencyInjection.cs, Abstractions/IConnectingPaymentGateway.cs |
| src/BusTicket.Application/Bookings | BookingService.cs, ConnectingReservationService.cs, ConnectingPurchaseService.cs, ConnectingPurchaseSettlement.cs, ConnectingPurchaseRecovery.cs |
| src/BusTicket.Infrastructure | DependencyInjection.cs, Payments/RecordedSimulatedGateway.cs, BackgroundJobs/BookingSweeperService.cs |
| tests/BusTicket.IntegrationTests | Infrastructure/BusTicketApiFactory.cs, Bookings/ConnectingReservationTests.cs, Bookings/ConnectingPurchaseTests.cs |
| docs/phases/connecting-trips-purchase | b2-developer.md |

## İstek ve işlem sözleşmesi

Yolcu POST isteği iki gözden geçirilmiş ayak, eşleşmiş yolcular, ödeme token’ı ve Idempotency-Key taşır. B1, kullanıcı ve anahtar altında iki rezervasyonu TX-1 ile ayırır. Simülatör toplam tutarı kilit dışında değerlendirir. Adaptör yazma işleminde mevcut operasyonu, üst durumu ve süreyi yeniden okur. Tahsilatın kalıcı etkisi (Charge, PurchaseId) satırının commit’i ile oluşur. Token yalnız çağrı sırasında kullanılır. Operasyon sorgusu işlem türünü ve iş anahtarını kullanır. TicketRefund türü ve Refund.Id anahtar alanı B3 için kullanılabilir.

TX-2 iki seferi, firmaları, fiyat ve saatleri, bağlantıyı, çocuk sahipliğini, tutarları, koltuk durumunu ve cinsiyeti doğrular. İki PNR, iki Booking onayı, yolcu başına iki bilet, satılan koltuklar, iki tahsis, taslakların silinmesi ve üst onay aynı commit’e girer. Örnek test verisi 300 ve 500 TL fiyatlı iki ayakta iki yolcu için 1.600 TL tahsilat ile 600 ve 1.000 TL tahsis bekler.

İlk onay 201 ve Location, aynı içerikle onay tekrarı 200 ve Idempotent-Replayed, bekleme 202 ve Location üretir. Farklı içerikle aynı anahtar 422, ödeme reddi 402, süre dolumu ve tamamlanmış tazminat 409, kesin tazminat hatası 502 üretir. GET koleksiyon, GUID ve by-key sorguları yolcuya göre süzülür. Doğrudan rezervasyon listesi bağlı çocukları eler. PNR sorgusu mevcut BookingDto yolunu kullanır.

## Durumlar ve kurtarma

| Kalıcı bulgu | Kodun uyguladığı geçiş |
| --- | --- |
| Kesin sonuç yok, süre açık | Pending. Aynı niyet ve yeniden sağlanan token ile devam edilebilir. |
| Kesin sonuç yok, süre dolmuş | Expired. İki çocuk kapanır, tuttukları pending koltuklar bırakılır. |
| Kesin ret | Declined. İki çocuk ve taslaklar aynı işlemde kapatılır. |
| Geçerli tahsilat ve geçerli iki ayak | Confirmed. TX-2 yazma hatasında rollback sonrası kalıcı tahsilat sonraki turda yeniden okunur. |
| Başarılı tahsilat, kesinleşme koşulu bozulmuş | CompensationPending. Çocuklar kapatılır. (Compensation, PurchaseId) işlemi özgün tahsilata bağlı tam tutarı işler. |
| Kalıcı tazminat sonucu | Başarıda Compensated, kesin rette CompensationFailed. |

Hosted service ayrı scope ile kurtarma turunu çağırır. Adaylar kimliğe göre sıralanmış 64 satırlık partilerden alınır. Her üst işlem kendi scope ve transaction’larında yeniden okunur. Bir satırın hatası sonraki adaylara geçişi engellemez.

## Zorunlu tek geçiş

| Komut | Sonuç | Çıkış ve kanıt |
| --- | --- | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | FAIL | Çıkış 1, 0 uyarı, 35 hata, 00:00:16.15 |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | SKIP | Derleme bağımlılığı başarısız. Çalışan test sayısı 0. |

35 tanının tamamı IntegrationTests projesinde xUnit1056. Örnek konum `Api/CorsTests.cs(5,21)`. Tanı metni: `Fixture 'BusTicket.IntegrationTests.Infrastructure.BusTicketApiFactory' must have a single public non-static constructor`. Aynı SQLite dosyasını iki hosta vermek için eklenen kurucu, parametresiz public kurucuyla birlikte bu kuralı ihlal ediyor. Son kapıdan sonra kaynak düzeltmesi veya ikinci koşu yapılmadı.

## Test kapsamı ve bağımsız inceleme

ConnectingPurchaseTests içinde 11 yeni vaka yazıldı. Aşağıdaki davranışlar test beklentileridir. Bu revizyon için çalışma zamanı kanıtı yoktur.

| Test metodu | Vaka |
| --- | --- |
| Concurrent_posts_confirm_two_crossed_seat_maps_with_one_charge | 1. Bariyerli tekrar, iki firma, ters koltuk eşleşmesi, PNR çakışması, tahsisler, sahiplik, liste ve PNR erişimi. |
| Rejection_and_unknown_result_have_distinct_replay_contracts | 2. Kesin ret ve belirsiz sonuç sonrası aynı niyetle POST. |
| Cancelled_second_trip_requires_one_full_compensation | 2. İkinci sefer iptali sonrası kesin iade başarısı veya reddi. |
| Delayed_charge_cannot_write_after_recovery_expires_both_children | 1. Süreyi geçen çağrı sırasında kurtarma ve POST tekrarı. |
| Fresh_host_recovers_only_durable_effects | 5. TX-1 sonrası, tahsilat yazılırken, ikinci PNR üretiminde, onay commit’inden sonra ve tazminat commit’inden sonra aynı dosyada yeni host. |

İlk host ile ikinci hostun ödeme sayacı ve PNR üreticisi ayrıdır. Testler SQL tetikleyicisi, PNR çakışması, denetlenebilir saat ve simülatör kancası kullanır. Onay sonrası yanıt kaybı örneği ilk hostun tamamlanmış yanıtından işlem kimliğini kullanmadan yeni hostta anahtar sorgusu yapar. HTTP yanıtının iletim sırasında kesilmesi ayrıca enjekte edilmiyor.

**Açık işler.** Fixture için tek public kurucu koşulu sağlanmalı. Tüm B2 senaryoları ve mevcut doğrudan satış regresyonları çalıştırılmayı bekliyor. TX-1 ayak hatalarının ayrıntıları korunuyor. TX-2’de değişen ayağın doğrulama hatası kod düzeyine indirgeniyor, tazminat sonrası yanıtta legIndex ve varsa seatNumbers eksik. Uzun süreli veritabanı kilidi ve 64 satırı aşan kurtarma turu için B2 çalışma zamanı kanıtı yok. Reviewer’a aktarılacak bağımsız doğrulamada parasal operasyon sayıları, iki çocuk için rollback, terminal durumdaki tekrarlar ve mevcut bilet erişimi önceliklidir.
