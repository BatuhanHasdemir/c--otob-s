# B3 düzeltme 02 · Geliştirici teslimi · 12 Aralık 2026

`feat/connecting-trips-purchase` · HEAD `f8edb08cca0cb5c4b787389295e7739c9afe83bf` · B3 ve düzeltme 01 çalışma ağacında. Kullanıcı Stage B kararlarını ve ortak dosya değişikliklerini onayladı.

## HTTP 500 ve kanıt

**Test hazırlığı hatası.** Mevcut Release ikilisinde yalnız `ConnectingMigrationTests` sınıfını çalıştırınca `Upgrade_preserves_direct_sale_refund_relationships_and_filtered_unique_index` hatası tekrarlandı. Sunucu günlüğündeki SQL ve istisna aşağıdadır.

```text
FROM "ConnectingPurchaseLegs" AS "c"
Microsoft.Data.Sqlite.SqliteException (0x80004005): SQLite Error 1: 'no such table: ConnectingPurchaseLegs'.
ToHashSetAsync → RefundExecutor.CompleteAsync (RefundExecutor.cs:36)
TicketService.CancelAsync (TicketService.cs:87) → TicketsController.Cancel (TicketsController.cs:41)
```

Başlangıçta DatabaseInitializer bekleyen migration'ları uygular. Test çalışan API'nin geçici SQLite dosyasını AddAuditLogs sürümüne geri aldı. AddConnectingPurchases.Down dört aktarma tablosunu kaldırdı. Doğrudan satış çalıştı. İptal isteğinde TicketService bilet iptalini, koltuğun bırakılmasını ve Pending iadeyi birlikte kaydetti. Ardından RefundExecutor, Payment üzerinden BookingId veya AllocationPaymentId eşleşmesini sorgularken eksik tabloya erişti. HTTP 500, ConnectingRefundService veya testte IPaymentGateway olarak kayıtlı TestPaymentGateway iade çağrısından önce oluştu.

Güncel şemada üretim regresyonu saptanmadı. Eksik tabloyu doğrudan iade olarak yorumlamak tahsis denetimini atlayabileceğinden yönlendirme ve hata işleme korundu.

## Değişiklik ve kapsam

- `tests/BusTicket.IntegrationTests/Persistence/ConnectingMigrationTests.cs` içinde doğrudan satış ve ilk HTTP iptali geri alma öncesine taşındı. Önceki şemada AddConnectingPurchases'ın beklediği ve tek iadenin başarılı olduğu doğrulanıyor. Yükseltmeden sonra aynı Refund.Id ve PaymentId aranıyor. Mevcut tutar, PNR, bilet, ödeme, FK ve filtreli benzersiz indeks kontrolleri korundu.
- Aynı testte yükseltme sonrası kalan aktif bilet de HTTP 200 ile iptal ediliyor. İki iptal için iki sağlayıcı çağrısı, aynı ödemede iki başarılı iade ve sıfır aktarma operasyonu doğrulanıyor. Ayrı bir teste gerek kalmadı.
- `docs/phases/connecting-trips-purchase/b3-remediation-02-developer.md` bu rapordur. Üretim kodu, migration, önceki raporlar ve diğer testler değişmedi.

Tam koşuda TicketCancellationTests ve ConnectingRefundTests geçti. Kapsam doğrudan ve aktarmalı iptalleri, karma seferi, firma paylarını, paralel iadeleri, Refund.Id ile kurtarmayı, sahiplik ve PDF kontrollerini içeriyor.

## Tek geçişte son doğrulama

| Komut | Çıkış | Sonuç |
| --- | ---: | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | PASS · 0 uyarı, 0 hata · 2,83 sn |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | PASS · 799 toplam, 799 PASS, 0 FAIL, 0 SKIP · 26,050 sn |

UnitTests, Web.Tests ve IntegrationTests geçti. Bu görevin açık kalan ölçütü yok.

## Risk ve bağımsız inceleme

Test önceki şemadaki gerçek kayıtların yükseltmesini doğruluyor. Eski uygulama ikilisi çalıştırılmadı. Güncel API çalışırken şemayı geri almak hâlâ eksik tablo hatasına ve Pending iadeye yol açabilir. Doğrudan iadeler için otomatik kurtarma eklenmedi.

B3 bağımsız Reviewer incelemesine hazır. Sağlayıcı operasyonları, firma tahsisleri, firma bazlı audit ve yönetim yanıtının bağımsız karşılaştırması bekliyor. B3 kabulü verilmedi. Başka rol başlatılmadı. B2-R02, B2-R03 ve B4 kapsam dışında kaldı.
