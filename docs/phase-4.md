# Faz 4 — Satın alma

**Durum:** tamamlandı.

- `dotnet build`: 0 uyarı, 0 hata.
- `dotnet test`: 350/350 yeşil (143 birim, 207 entegrasyon). Satın alma testleri art arda 3 koşuda da kararlı.

## Faz başında alınan karar

| Konu | Karar |
|---|---|
| Faz 0'da önerilen ek güvenlik ağı | **Eklendi.** `Tickets` tablosunda `TripSeatId` üzerinde `Status = 'Active'` filtreli unique index. Aynı koltuğa ikinci aktif bilet DB tarafından da reddediliyor (testle doğrulandı). |

## Ne yapıldı

- **Domain:**
  - `Booking`: `Start`, `Confirm` (PNR + biletler), `Fail` (sebep kodu). `Version` concurrency token.
  - `Ticket`, `Payment` (`Succeeded`/`Declined`/`Failed`), `Refund` (`Compensation`, %100).
  - `TripSeat` durum geçişleri: `Claim`, `MarkSold`, `Release`, `Touch`. Her biri `Version++` yapar, geçersiz geçiş `DomainException` fırlatır.
  - Saf kurallar: `SeatSelectionPolicy` (§5.1 yan koltuk kuralı) ve `SeatClaims` (claim + komşuya `Touch`). `BookingReference` (PNR biçimi).
- **Application:**
  - `BookingService`: satın alma akışı, idempotency, "rezervasyonlarım", PNR ile getirme.
  - `BookingSweeper`: süresi dolan `PendingPayment` booking'leri kapatma.
  - `IPaymentGateway`. `IPnrGenerator` ve `RandomPnrGenerator` (CSPRNG).
  - `BookingRequestHash`, `PaymentOptions`, `BookingSweeperOptions`.
  - `Contracts/Bookings/*`. Yeni hata kodları.
  - `TripService.DeleteAsync`: başarısız bile olsa booking'i olan sefer silinemez.
- **Infrastructure:**
  - `FakePaymentGateway`: token'a göre sonuç, ayarlanabilir gecikme.
  - `BookingSweeperService` (`BackgroundService`, `PeriodicTimer`).
  - Fluent konfigürasyonlar: iki filtreli unique index, `(UserId, IdempotencyKey)` unique, PNR unique, `TripSeat.BookingId` yabancı anahtarı.
  - Yeni enum'lar ad olarak saklanıyor. Açılışta "ödeme zaman aşımı < süpürücü eşiği" doğrulanıyor.
  - Migration: `AddBookingsAndPayments`.
- **Api:** `BookingsController` (3 uç, yalnızca `Passenger`). `Idempotency-Key` başlık doğrulaması, `Idempotent-Replayed` başlığı, `Cache-Control: no-store`.
- **Dokümanlar:** `docs/architecture.md` (satın alma bölümü + sıralama diyagramı), `docs/domain-model.md` ve `README.md` (uçlar, test token'ları, ayarlar) güncellendi.

## Uçtan uca iz: `POST /api/bookings`

1. **Yetki ve doğrulama:**
   - `BookingsController` → `Passenger` policy.
   - `Idempotency-Key` başlığı zorunlu: 8–100 görünür ASCII karakter.
   - `CreateBookingRequest`: 1–5 yolcu, koltuk 1–99, ad 2–100 (boşluklar kırpılınca da), cinsiyet ve `paymentToken` zorunlu, aynı koltuk iki kez yok.

   Herhangi biri bozuksa `400 validation_failed`.
2. **Servis:** `BookingService.PurchaseAsync` (`src/BusTicket.Application/Bookings/BookingService.cs`):
   1. Yolcu adları temizlenir. `BookingRequestHash.Compute` istek özetini hesaplar: sefer + yolcular, sıradan bağımsız, token hariç.
   2. **Idempotency (§6.2):** Aynı `(UserId, key)` ile booking varsa sonucu `ReplayAsync` belirler (ilk sonuç, 422 ya da 409).
   3. **Sefer kontrolü:** `LoadBookableTripAsync`, firma filtresini bilinçli olarak kapatarak seferi okur.
      - Sefer yoksa `404`.
      - `Scheduled` değilse ya da firma pasifse `409 trip_unavailable`.
      - Kalkış geçmişse `422 trip_departed`.
3. **Domain (saf):** `SeatSelectionPolicy.Evaluate` (`src/BusTicket.Domain/Bookings/SeatSelectionPolicy.cs`):
   - koltuk seferde yok → `422 seat_not_found`
   - koltuk dolu → `409 seat_unavailable` + `seatNumbers`
   - yan koltuk farklı cinsiyetle dolu → `422 gender_rule_violation` + `seatNumbers`
4. **TX-1:**
   1. `Booking.Start` (`PendingPayment`, toplam = fiyat × koltuk) ve `SeatClaims.Claim` (`src/BusTicket.Domain/Bookings/SeatClaims.cs`): istenen koltuklar `Pending` olur (cinsiyet ve booking ile, `Version++`). İstekte olmayan komşulara `Touch()` (`Version++`).
   2. Tek `SaveChangesAsync`:
      - `INSERT Bookings`
      - `UPDATE TripSeats SET … WHERE Id=@id AND Version=@eski` (alınan koltuklar ve dokunulan komşular için)
   3. Bir satır bile tutmazsa `DbUpdateConcurrencyException` → `409 seat_unavailable` ve hiçbir şey yazılmaz. Aynı anahtarla eşzamanlı bir istek unique index'e takılırsa ilk isteğin durumuna göre cevap verilir.
5. **Ödeme (transaction dışında):** `IPaymentGateway.ChargeAsync` → `FakePaymentGateway` (`src/BusTicket.Infrastructure/Payments/FakePaymentGateway.cs`). 30 sn zaman aşımı var. İstisna ya da zaman aşımı `payment_gateway_error` sayılır. Bu noktadan sonra istemcinin bağlantıyı koparması akışı durdurmaz.
6. **Başarılıysa TX-2** (`ConfirmAsync`): `ChangeTracker.Clear()` + `BEGIN IMMEDIATE`, ardından booking, sefer ve booking'in `Pending` koltukları yeniden okunur.
   - **Hâlâ geçerliyse:**
     - `GenerateUniquePnrAsync`: kilit altında çakışma kontrolü, çakışırsa yeni kod.
     - `Booking.Confirm`: PNR, biletler, `Confirmed`, `Version++`.
     - `TripSeat.MarkSold`, `Payment(Succeeded)`.
     - `COMMIT` → `201 Created` + `Location: /api/bookings/{pnr}`.
   - **Geçerli değilse** (süpürücü kapatmış, sefer satıştan çıkmış ya da koltuklar kaybolmuş):
     - `Payment(Succeeded)` + `Refund(Compensation, %100)` → `COMMIT`.
     - `RefundAsync` → iade `Succeeded`.
     - `409 booking_expired` ya da `409 trip_unavailable`.
7. **Başarısızsa** (`FailAsync`): `Payment(Declined|Failed)` yazılır, booking `Fail(kod)` olur, koltuklar `Release` ile `Available` olur (`Version++`). Cevap `402 payment_declined` / `402 payment_insufficient_funds` / `502 payment_gateway_error`.
8. **Güvenlik ağı:** Süreç 4. ile 6. adımlar arasında ölürse `BookingSweeperService` 30 sn'de bir `BookingSweeper.SweepOnceAsync`'i çağırır. 2 dakikadan eski `PendingPayment` booking'ler `booking_expired` ile kapatılır, koltuklar serbest bırakılır. Her booking ayrı transaction'da işlenir.

## Kararlar ve nedenleri

- **Saf kurallar Domain'de, deterministik testler aynı kodu çalıştırıyor.** Plandaki "iki ayrı DbContext" kanıtı elle yazılmış SQL değil, gerçek `SeatClaims.Claim` kodu üzerinden yapılıyor. Kodda bir satır değişirse test de değişikliği görür.
- **Testlerin gerçekten başarısız olabildiği elle denendi (§11):**
  1. **`Touch()` kaldırıldı:**
     - Deterministik write skew testi kırmızıya döndü ("No exception was thrown").
     - Planda "SQLite kilidi yarışı zaten engelleyebilir" deniyordu, ama bu kurulumda paralel stres testi de 3/3 kırmızıya döndü: yan yana koltuklar farklı cinsiyetlere satıldı. Kural kontrolü transaction dışında yapıldığı için yarış gerçekten oluşuyor, `Touch()` gerçekten gerekli.
  2. **`TripSeat.Version` concurrency token'ı kaldırıldı:**
     - Deterministik çift satış testi kırmızıya döndü.
     - 20 paralel istek testinde bir istek 500 aldı: iki booking aynı koltuğu aldı ve ilk booking'in onay adımı kendine ait koltuk bulamadı.

     Bu deney TX-2'ye bir savunma eklenmesine yol açtı: koltuklar kaybolmuşsa 500 yerine iade + `409 booking_expired`.

  Her iki değişiklik de geri alındı ve tüm testler yeniden yeşil.
- **TX-1 iyimser, TX-2 kilitli.** TX-1 planın tarif ettiği gibi concurrency token'larla çalışıyor ve kısa tutuluyor. TX-2 ise `BEGIN IMMEDIATE` ile yazma kilidini en başta alıp booking'i ve seferi yeniden okuyor. Böylece süpürücü ve sefer değişiklikleriyle yarış, "son durumu kilit altında oku, karar ver" düzenine iniyor. PNR tekillik kontrolü de aynı kilit altında, bu yüzden yarışmıyor.
- **İstemci iptali TX-1'den sonra yok sayılıyor.** Bağlantısı kopan bir istemci yüzünden ödeme kaydedilmeden kalmamalı ya da koltuk `Pending`'de asılı kalmamalı.
- **İdempotency özetinde ödeme token'ı yok.** Token'dan türetilmiş hiçbir şey saklanmıyor (§10). Sonuç: aynı anahtar + yalnızca token farklı istek "aynı satın alma" sayılıyor ve ilk sonuç dönüyor.
- **`Booking.FailureCode` eklendi.** Plan "başarısız booking aynı anahtarla tekrar denenemez, aynı hata döner" diyor. Tazminat ve süre dolması durumlarında bu hata `Payment` kaydından çıkarılamıyor, bu yüzden sebep booking'de tutuluyor.
- **TX-2'de tazminat.** Plandaki §6.1-f uygulandı. Ek olarak firma ödeme sırasında kapatılırsa da (Faz 2 kararı) aynı yol izleniyor.

## Eklenen paketler

Yeni paket yok.

## Testler

| Proje | Test sınıfı | Kanıtladığı |
|---|---|---|
| UnitTests | `SeatSelectionPolicyTests` (9) | §11 tablosu: boş komşu, aynı cinsiyetli dolu komşu, farklı cinsiyetli dolu komşu (iki yön), komşu aynı istekte, komşusuz koltuk, dolu koltuk `unavailable`, olmayan koltuk, cinsiyeti bilinmeyen dolu komşu |
| UnitTests | `TripSeatTransitionTests` (6), `SeatClaimsTests` (4) | Geçişler `Version++` yapıyor. Geçersiz geçişler ve başka booking'in işlemi reddediliyor. Claim komşuya `Touch` uyguluyor. İstekteki komşu iki kez sayılmıyor |
| UnitTests | `BookingTests` (6) | Başlangıç, onay (PNR, temizlenmiş adlar, aktif biletler), tutarsız toplam, başarısızlık sebebi, yalnızca `Pending` değişebiliyor, tazminat %100 ve bir kez |
| UnitTests | `BookingReferenceTests` (8), `BookingRequestHashTests` (2) | PNR alfabesi ve uzunluğu (2000 örnek), biçim kontrolü. Özet yolcu sırasından bağımsız, her alan değişikliği farklı özet veriyor |
| IntegrationTests | `PurchaseTests` (20) | Mutlu yol: 201, PNR, `Location`, biletler, `Sold`, `Payment`, koltuk haritası. 3 ödeme hatası (402/402/502): koltuklar boş, booking `Failed`, `Payment` kaydı. Çok koltuktan biri doluysa hiçbiri alınmıyor. Cinsiyet kuralı. 8 bozuk istek → 400. Başlık zorunlu. `seat_not_found`. Bilinmeyen, kalkmış ve kapalı firma seferi. Yalnızca yolcu satın alabiliyor. Herkes yalnızca kendi rezervasyonunu görüyor. Satış ya da başarısız booking varken sefer değiştirilemiyor ve silinemiyor |
| IntegrationTests | `IdempotencyTests` (5) | Aynı istek → aynı cevap, tek ödeme. Farklı istek → 422. Başarısız booking aynı hatayı veriyor, yeni anahtarla yeniden denenebiliyor. Ödeme sürerken aynı anahtar → `409 request_in_progress`. Anahtarlar kullanıcıya özel |
| IntegrationTests | `SeatConcurrencyTests` (6) | 20 paralel istek → tam 1 satış, 19 × 409, 500 yok, tek aktif bilet. **Deterministik çift satış.** **Deterministik write skew.** Deterministik çok koltuk atomikliği. DB ikinci aktif bileti reddediyor. Yan yana koltuklarda paralel stres |
| IntegrationTests | `SweeperTests` (3), `CompensationTests` (3), `PnrTests` (1) | Çökme sonrası askıda kalan booking süpürülüyor. Yenisi eşik dolana kadar bekliyor. Onaylı booking'e dokunulmuyor. Ödeme sırasında süpürücü çalışması, kalkış zamanının geçmesi ya da firmanın kapanması → iade + 409. PNR çakışması yeni kodla çözülüyor |

**Test altyapısı:**
- `TestPaymentGateway`: gerçek simülatörün gecikmesiz hali. Ödeme sürerken çalışan bir kanca (saat, süpürücü, firma kapatma) ve çağrı sayaçları var.
- `TestPnrGenerator`: sırayla belirli kodlar verdirebiliyor.
- Testlerde süpürücü kapalı ve açıkça çağrılıyor, zamanlama deterministik.

**Elle doğrulama (smoke):** API gerçek ayarlarla (800 ms gecikme, süpürücü açık) çalıştırıldı:
- Satın alma 201 döndü (~1 sn), Türkçe adlar doğru.
- Aynı anahtar aynı PNR'yi döndürdü (`Idempotent-Replayed: true`).
- `tok_insufficient_funds` 402 döndü ve koltuk serbest kaldı. Yanındaki koltuk başka bir kadın yolcuya satılabildi.
- Koltuk haritası 36/39 boş gösterdi. "Rezervasyonlarım" en yeni önce sıralandı.
- **Log'larda `tok_` hiç geçmiyor.**

## Varsayımlar

1. **Satın alma yalnızca `Passenger` rolüne açık** (§3). CompanyAdmin ve PlatformAdmin 403 alır.
2. **Idempotency-Key:** 8–100 görünür ASCII karakter, kullanıcıya özel. Tekrar edilen başarılı istek ilk cevabı aynı durum koduyla (201) ve `Idempotent-Replayed: true` başlığıyla alır.
3. **Yeni hata kodu `seat_not_found` (422):** Seferde olmayan koltuk numarası için. Plandaki listede yoktu.
4. **Bilinmeyen `paymentToken`:** `payment_declined` sayılır. Ödeme zaman aşımı 30 sn, simülatör gecikmesi varsayılan 800 ms (testlerde 0).
5. **Kalkış, sefer iptali ve firma kapanması:** Ödeme sırasında kalkış saati geçerse, sefer `Scheduled` olmaktan çıkarsa ya da firma kapanırsa `trip_unavailable` + iade. Süpürücü booking'i kapatmışsa `booking_expired` + iade.
6. **"Rezervasyonlarım":** Başarısız denemeler de listeleniyor (PNR'siz, biletsiz). Faz 5'te arayüz bunları filtreleyebilir. Liste sayfalanmıyor.
7. **Eşzamanlılık hataları:** `DbUpdateConcurrencyException` claim adımında `409 seat_unavailable` dönüyor. `SQLITE_BUSY` (çok nadir) global olarak `409 concurrency_conflict` dönüyor.
8. **PNR alfabesi:** Planda yazdığı gibi (`L` dahil, 0/O ve 1/I hariç).
9. **Sefer silme:** Başarısız bile olsa herhangi bir booking'i olan sefer silinemez. Bu kayıtlar ödeme geçmişi taşıyor, sefer yalnızca iptal edilebilir (Faz 6).

## Bilinen eksikler ve notlar

- **Ödeme alınıp TX-2'den önce süreç çökerse:** Para çekilmiş olur ama `Payment` kaydı yoktur. Süpürücü booking'i kapatır ve iade tetiklenmez. Aynı durum, zaman aşımına uğrayıp aslında sağlayıcı tarafında tamamlanmış ödemeler için de geçerli. Gerçek bir sağlayıcıda çözüm booking kimliğiyle mutabakattır (`ChargeRequest.BookingId` referans olarak hazır). Simülatörde gerçek para olmadığı için kapsam dışı (Faz 0'da not edilmişti).
- **Başarısız iade yeniden denenmiyor** (§5.3: manuel yeniden deneme kapsam dışı). `Failed` olarak kalır ve log'lanır. Audit Faz 7'de.
- **Audit yok (Faz 7).** Booking, bilet, ödeme ve iade değişiklikleri henüz audit'e yazılmıyor.
- **Tek sunucu varsayımı.** Süpürücü her uygulama örneğinde çalışır. SQLite tek sunuculu bir kurulum olduğu için sorun değil.
- **Migration uyarısı:** `TripSeats.BookingId` yabancı anahtarı için SQLite tabloyu yeniden kuruyor. Açılışta bir kez `PRAGMA foreign_keys = 0` uyarısı loglanır (Faz 2'dekiyle aynı durum).
- **Faz 5'e not:** "Biletlerim" ekranı `GET /api/bookings` ile çalışacak. Hata kodlarının Türkçe karşılıkları (`seat_unavailable`, `gender_rule_violation`, `payment_*` ...) orada eşlenecek. §13'teki DTO paylaşım kararı Faz 5 başında sorulacak.
