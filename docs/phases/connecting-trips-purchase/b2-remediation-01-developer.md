# B2 düzeltme 01 geliştirici teslimi

Dal `feat/connecting-trips-purchase`. Release derlemesi ve tam test koşusu geçti. B2 kabulü bağımsız incelemeye açık. Önceki B2 geliştirici raporu korundu.

## Bu teslimde değişen dosyalar

- `tests/BusTicket.IntegrationTests/Infrastructure/BusTicketApiFactory.cs`
- `src/BusTicket.Domain/Bookings/ConnectingPurchase.cs`
- `src/BusTicket.Application/Bookings/ConnectingPurchaseSettlement.cs`
- `src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs`
- `src/BusTicket.Infrastructure/Persistence/Migrations/20261212000000_AddConnectingLegFailure.cs`
- `src/BusTicket.Infrastructure/Persistence/Migrations/20261212000000_AddConnectingLegFailure.Designer.cs`
- `src/BusTicket.Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs`
- `tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs`
- `docs/phases/connecting-trips-purchase/b2-remediation-01-developer.md`

## Düzeltmeler

Önceki derlemede aynı fixture için 35 xUnit1056 tanısı vardı. Paylaşılan SQLite dosyasını alan kurucuya `internal` erişim verildi. xUnit tek public parametresiz kurucuyu kullanıyor. Yeniden başlatma testleri aynı dosya üzerinde iki ayrı host kurabiliyor. Her host kendi servis sağlayıcısını, ödeme simülatörünü ve PNR üreticisini oluşturuyor.

TX-2, ayak doğrulama hatasını koda indirgediği için tazminat sonrası POST yanıtı hangi ayağın değiştiğini kaybediyordu. TX-2 artık neden kodunu, birden başlayan ayak sırasını ve uygulanabiliyorsa eşleşmeyen talep koltuklarını tazminat talimatıyla aynı commit içinde saklıyor. Yeni nullable sütun eski kayıtlarla uyumludur. Düzeltmeden önce tamamlanan işlemlerin kayıp ayrıntıları geriye dönük üretilemez.

İlk POST ve aynı anahtarla tekrar, terminal hatada aynı purchaseId ve hata kodunu döndürür. Tam tazminat başarıyla işlendiyse HTTP 409, sağlayıcı tazminatı reddettiyse sağlayıcının hata koduyla HTTP 502 döner. Ayak hatasında ProblemDetails ek alanları legIndex ve uygulanabildiğinde seatNumbers ile sınırlıdır. Durum sorgusu Compensated veya CompensationFailed durumunu korur. Regresyon testi ikinci seferin iptalini her iki tazminat sonucuyla, ikinci ayakta yalnız 2 numaralı koltuğun kaybını da başarılı tazminatla sınar.

## Tek geçişte doğrulama

| Komut | Sonuç | Çıkış kodu | Ölçüm |
| --- | --- | --- | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | PASS | 0 | 0 uyarı, 0 hata, 11,19 sn |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | PASS | 0 | 780 PASS, 0 FAIL, 0 SKIP, 22,213 sn |

UnitTests, IntegrationTests ve Web.Tests geçti. Yeni çalışma zamanı hatası gözlenmedi.

## Bağımsız incelemeye devir

Reviewer, aynı SQLite dosyasında host değişiminden sonra işlemin durumunu ve parasal operasyon sayısını karşılaştırsın. Ayak kaybında ilk POST ve tekrar için hata alanlarını, iki çocuğun kapanmasını, sıfır bilet/tahsisi ve tek tam tazminat operasyonunu denetlesin. Doğrudan satış ve PNR erişimi önceki B2 raporundaki inceleme kapsamındadır.

Önceki rapordaki kapsama sınırları sürüyor. Onay commit’i sonrası gerçek HTTP iletim kesintisi, uzun süreli veritabanı kilidi ve 64 satırı aşan kurtarma turu bu teslimde ayrıca sınanmadı. Bağımsız B2 kabul kararı bekleniyor.
