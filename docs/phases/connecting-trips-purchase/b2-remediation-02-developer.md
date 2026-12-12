# B2 düzeltme 02 · B2-R01

12 Aralık 2026 · `feat/connecting-trips-purchase` · Bağımsız inceleme bekleniyor.

## Değişen dosyalar

- `src/BusTicket.Infrastructure/Payments/RecordedSimulatedGateway.cs`
- `tests/BusTicket.IntegrationTests/Infrastructure/TestClock.cs`
- `tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs`
- `docs/phases/connecting-trips-purchase/b2-remediation-02-developer.md`

## Kök neden ve düzeltme

SQLite yazma kilidi altında uygunluk kontrolü geçtikten sonra adaptör CreatedUtc için saati yeniden okuyor, bu okumanın süre sınırına ulaşıp ulaşmadığını denetlemiyordu. Geç tahsilat, kurtarmayı tazminata yönlendiriyordu.

Adaptör aynı yazma işleminde üst kaydı ve operasyon anahtarını yeniden denetledikten sonra son saat okumasını chargeTime olarak alır. chargeTime >= ExpiresUtc ise satır eklemeden çıkar. Aksi halde CreatedUtc için aynı değeri kullanır. Karar ile zaman damgası arasında yeni saat okuması yoktur. Rezervasyon süresi, benzersiz anahtar, commit ve tazminat akışı korunmuştur.

## Deterministik SQLite regresyonu

`Charge_timestamp_must_precede_expiration_even_when_the_prior_check_passed` simülatör kancasında SQLite'tan ExpiresUtc değerini okur. TestClock ilk işlem içi kontrolde bu değerden 1 ms öncesini verir. İkinci okumayı aşağıdaki tablo belirler. TX-2 süre dolduktan veya tam sınıra ulaşıldıktan sonra çalışır. Gerçek zamanlı bekleme kullanılmaz.

| Son karar zamanı | Kalıcı sonuç | İlk POST ve aynı anahtarla tekrar |
| --- | --- | --- |
| −1 ms | Compensated, tam −1 ms damgalı tek başarılı tahsilat ve ona bağlı tek başarılı tam tazminat | 409 booking_expired |
| 0 ms | Expired, sıfır operasyon | 409 booking_expired |
| +1 ms | Expired, sıfır operasyon | 409 booking_expired |

Üç vaka da geçti. İki çocuk Failed, PNR yok, koltuklar serbest, Payment, tahsis bağlantısı ve bilet yok. Tekrarda simülatöre ikinci tahsilat çağrısı yapılmadı. Sınırda ve sonrasında tazminat reddi ayarlıydı ve iade çağrısı yapılmadı. Eski kod ikinci okumayı doğrudan kaydettiğinden bu vakalarda Compensated veya Expired yerine CompensationFailed ve 502 üretirdi. Tam sınırdaki eski davranış [bağımsız raporda](b2-reviewer.md) yeniden üretildi. Bu teslimde eski sürüm ayrıca çalıştırılmadı.

## Tek geçişte Release doğrulaması

| Komut | Çıkış | Sonuç | Süre |
| --- | --- | --- | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | PASS, 0 uyarı, 0 hata | 13,87 sn |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | 783 toplam, 783 PASS, 0 FAIL, 0 SKIP | 31,902 sn |

UnitTests, Web.Tests ve IntegrationTests geçti. Tam koşu B1 atomik rezervasyon, B2 eşzamanlı ödeme, ret, belirsiz sonuç, tekrar ve yeni hostta kurtarma testlerini kapsadı.

## Kalan riskler ve bağımsız incelemeye devir

Reviewer, son karar zamanı ile CreatedUtc eşitliğini, sınırda sıfır operasyonu ve −1 ms tahsilatının tam tazminatını bağımsız doğrulasın. Ölçülen zaman operasyon kararıdır. SQLite commit'inin fiziksel tamamlanma anı ayrıca ölçülmez. Testteki saat dizisi adaptörün okuma sırasına bağlıdır. B2-R02 salt okunur sorgu kilidi ve B2-R03 gerçek HTTP iletim kesintisi için kalıcı test kapsamı ayrı karara bırakıldı. B2 kabulü verilmedi.
