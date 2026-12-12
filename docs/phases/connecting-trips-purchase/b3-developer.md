# BusTicket B3 geliştirici teslimi · 12 Aralık 2026

**Derleme FAIL · Test aşaması SKIP · Kabul doğrulanamadı**

Dal `feat/connecting-trips-purchase`, başlangıç `f8edb08cca0cb5c4b787389295e7739c9afe83bf`. Başlangıç çalışma ağacı temizdi. Kullanıcı B1 ve B2 kabulünü, ürün ve firma kurallarını ve ortak dosya değişikliklerini onayladı. Commit veya dağıtım yapılmadı.

## Değişen dosyalar ve akış

- `src/BusTicket.Application/Bookings/RefundExecutor.cs` ödeme ve rezervasyon bağlantısından aktarmalı iadeleri ayırır. Tekil iadeler mevcut sağlayıcı akışında kalır. Grup iadesinden sonra izlenen kaydı yeniden okur.
- `src/BusTicket.Application/Bookings/ConnectingRefundService.cs` yeni ortak yürütme ve kurtarma hizmetidir. B2 simülatörünün kalıcı işlem tablosunu ve işlem sorgusunu kullanır.
- `src/BusTicket.Application/Bookings/ConnectingPurchaseRecovery.cs` plan §5 tablosundaki dört ortak dosyaya ek olarak değiştirildi. B2 taraması bittiğinde aynı görev turunda bekleyen grup iadelerini çağırmak için iki erken dönüş döngü çıkışına çevrildi.
- `src/BusTicket.Application/Trips/TripCancellationService.cs` ve `src/BusTicket.Contracts/Bookings/TicketContracts.cs` firma cevabında talimat toplamı RefundedAmount ile birlikte SucceededRefundAmount ve PendingRefundCount döndürür. FailedRefundCount korunur.
- `src/BusTicket.Web/Management/TripForms.cs` tamamlanan tutarı, farklıysa toplam talimatı, bekleyen ve başarısız adetleri gösterir.
- `tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs` yeni entegrasyon senaryolarını içerir.
- `docs/phases/connecting-trips-purchase/b3-developer.md` bu rapordur.

## İstekten yanıta beklenen davranış

Yolcu iptalinde mevcut TicketService sahipliği, aktifliği ve kalkışı denetler. Örneğin 300,05 TL bilet kalkışa tam iki saat kala iptal edilirse %50 oranıyla 150,03 TL talimat oluşur. Bilet iptali, koltuğun bırakılması ve Pending kayıt tek işlemde yazılır. %0 için iade satırı açılmaz. Firma iptali yalnız kendi seferindeki aktif biletleri %100 oranıyla işler. Diğer ayağın durumu korunur.

Simülatör sonucu kilit dışında hazırlanır. Yazma kilidinde Refund.Id, bilet, Payment, Booking, sefer, firma, üst satın alma ve tahsilat tekrar doğrulanır. Henüz durum güncellemesi yapılmamış başarılı operasyonlar da pay ve tahsilat sınırına dahildir. Tekil TicketRefund anahtarıyla sonuç kalıcılaşır. Ayrı işlemde güncel Pending satırı kesin sonuca göre Succeeded veya Failed olur. Teknik belirsizlik Pending kalır. HTTP yanıtı yeniden okunan durumu kullanır.

## Doğrulama ve engel

| Komut | Çıkış | Sonuç |
| --- | --- | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | 1 | FAIL, 0 uyarı, 2 hata, 13,91 sn |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | Yok | SKIP, derleme başarısız olduğu için başlatılmadı |

İki hata da `tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs` içinde **CS8602** (olası null başvuru). 121. satır 81. sütunda ve 167. satır 95. sütunda `leg.Booking.Pnr` okunurken Booking nullable. Tek tur kuralı gereği onarım ve ikinci koşu yapılmadı. Çalıştırılan test sayısı 0. Test çalıştırıcısı PASS, FAIL veya SKIP toplamı üretmedi.

## Bağımsız inceleme için kalanlar

Aşağıdaki senaryolar yazıldı ancak çalışma zamanı kanıtı yoktur. Tüm B3 kabul ölçütleri ve doğrudan sefer regresyonları doğrulama bekliyor.

- Her iki ayak, 12 ve 2 saat sınırları, kuruş, sıfır iade, geçmiş kalkış, diğer ayağın PDF erişimi, yabancı yolcu ve firma kontrolleri.
- Aynı seferde tekil ve aktarmalı satış, firma audit tutarları, iki firmanın paylarının tamamının iadesi ve yetersiz paya karşı koruma.
- Kontrollü simülatör bariyeriyle yolcu ve firma sıraları, farklı biletlerin paralel iadesi, HTTP sürerken kurtarma.
- SQLite tetikleyicileriyle operasyon yazımı veya sonuç güncellemesi kesintisi, aynı dosyada bağımsız host ve iki kurtarma turu. Kayıtlı sonuçta yeni sağlayıcı çağrısı olmaması, bilinmeyen sonuçta tek kalıcı etki ve kesin ret kontrolü.

Yeni bir düzeltme görevinde önce iki nullable erişim ele alınmalı. Sonrasında bağımsız incelemede ödeme payları, operasyonlar, firma audit kayıtları ve yönetim cevabı karşılaştırılmalı. B2-R02 ve B2-R03 değiştirilmedi. Kod incelemesinde yeni bir bağımlılık saptanmadı. Gerçek HTTP iletim kesintisi denenmedi. B4 kapsamına girilmedi.
