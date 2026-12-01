# Faz 3 — Sefer

**Durum:** tamamlandı.

- `dotnet build`: 0 uyarı, 0 hata.
- `dotnet test`: 277/277 yeşil (108 birim, 169 entegrasyon).

## Faz başında alınan karar ve plana not

| Konu | Karar |
|---|---|
| "Trip CRUD" (§12) ile §8'deki API listesi (yalnızca oluştur, listele, iptal) farklı | **Satıştan önce serbest.** Hiç koltuğu alınmamış sefer düzenlenebilir (PUT) ve silinebilir (DELETE). Düzenlemede koltuklar yeni otobüse göre yeniden kopyalanır. İlk satıştan sonra tek yol iptaldir (Faz 6). |
| Plana not (madde 5) | §5.5'teki "toplam ≤ 500 sefer" sınırı korundu, ama mevcut girdiyle hiç devreye girmez. Girdi tek otobüs ve tek kalkış saati içerdiği için günde en fazla bir sefer üretilir, 90 günlük aralıktan en fazla 91 sefer çıkar. |

## Ne yapıldı

- **Domain:**
  - `City`: kimliği ilin plaka kodu.
  - `Trip` (`ICompanyOwned`): `Schedule` ve `Reschedule` metotları. Otobüs aktif mi, otobüs kendi firmasının mı, şehirler farklı mı, fiyat geçerli mi kontrol edilir ve şablon kopyalanır.
  - `TripSeat`: `Version` concurrency token'ı hazır. Durum geçişleri Faz 4'te gelecek.
  - `TripStatus`, `TripSeatStatus`, `Gender` enum'ları.
  - `TripSchedule.Generate` ve `FindConflicts`: saf kurallar.
  - `TurkeyTime`: İstanbul ↔ UTC dönüşümleri, gün aralığı, yaz saatiyle atlanan saatin reddi.
- **Application:**
  - `TripService` (CompanyAdmin): liste, getir, tekli/toplu oluştur, düzenle, sil.
  - `TripSearchService` (anonim): arama ve koltuk haritası. `CityService`.
  - `PagedResult<T>`. Sözleşmelere kendi enum'ları eklendi (`GenderDto`, `TripStatusDto`, `SeatAvailability`), böylece DTO'lar Domain'e bağımlı değil (§13).
  - `IApplicationDbContext`'e `Cities`, `Trips`, `TripSeats` ve `Database` (açık transaction için) eklendi.
  - `BusService.DeleteAsync`: seferi olan otobüs → `409 bus_has_trips`.
- **Infrastructure:**
  - Konfigürasyonlar: check constraint'ler, arama, çakışma ve listeleme index'leri, `(TripId, SeatNumber)` unique, `TripSeat.Version` concurrency token.
  - Enum'lar DB'de ad olarak saklanıyor (convention).
  - 81 il `HasData` ile migration'da. Migration: `AddCitiesAndTrips`.
- **Api:**
  - `CitiesController` ve `TripsController` (anonim), `CompanyTripsController` (6 uç).
  - JSON'da enum'lar ad olarak yazılıp okunuyor (`AddApiJson`).
- **Dokümanlar:** `docs/architecture.md` (sefer bölümü + akış diyagramı), `docs/domain-model.md` ve `README.md` güncellendi.

## Uçtan uca iz: `POST /api/company/trips/bulk`

1. **Yetki:** `CompanyTripsController` → `CompanyAdmin` policy'si: rol, `company_id` claim'i ve DB'den admin ile firmanın aktifliği.
2. **Doğrulama:** `[ApiController]` `CreateTripsBulkRequest`'i doğrular:
   - şehir 1–81, saat `HH:mm`, süre 10–2880 dk, 1–7 gün
   - fiyat 0,01–100.000 (kültürden bağımsız okunur)
   - zorunlu alanlar `null` olamaz

   Bozuksa `400 validation_failed`.
3. **Servis:** `TripService.CreateBulkAsync` → `ScheduleAsync` (`src/BusTicket.Application/Trips/TripService.cs`):
   1. `ICurrentUser.RequireCompanyId()`: firma token'dan gelir.
   2. `FindBusAsync`: otobüs bu firmanın olmalı, yoksa 404. Otobüsün tipi koltuklarıyla birlikte yüklenir.
   3. `EnsureCitiesExistAsync`.
4. **Domain (saf, kilitsiz):**
   1. `TripSchedule.Generate` (`src/BusTicket.Domain/Trips/TripSchedule.cs`):
      - tarih aralığı ≤ 90 gün
      - en az bir gün seçili
      - süre sınırları
      - seçilen haftanın günleri
      - `TurkeyTime.ToUtc` ile İstanbul → UTC
      - kalkış geçmişte değil

      Herhangi biri ihlal edilirse `DomainException` → 422 (`date_range_too_long`, `departure_in_past` + tarihler ...).
   2. `Trip.Schedule` ×N (`src/BusTicket.Domain/Trips/Trip.cs`): otobüs aktif mi, kendi firmasının mı, şehirler farklı mı, fiyat geçerli mi. Şablon koltukları `TripSeat` olarak kopyalanır (`Available`, `Version = 0`).
5. **Transaction:** `db.Database.BeginTransactionAsync()` → SQLite'ta `BEGIN IMMEDIATE`, yazma kilidi alınır.
   1. `EnsureNoConflictsAsync`: aynı otobüsün zaman penceresine giren `Scheduled` seferleri okunur. `TripSchedule.FindConflicts` hem bu seferlerle hem istekteki seferlerin birbiriyle çakışmasına bakar.
   2. Çakışma varsa `409 bus_schedule_conflict` + `conflictingDates` döner, transaction geri alınır ve hiçbir sefer oluşmaz.
6. **DB:** `INSERT Trips` + `INSERT TripSeats` (sefer başına şablon kadar satır), `COMMIT`.
7. **Cevap:** Oluşan seferler kalkışa göre sıralı okunur. `201 Created` + `BulkCreateTripsResultDto` (sayı + seferler, saatler UTC, durum `"Scheduled"`).

**Anonim taraf:**

1. `GET /api/trips` → `TripSearchService.SearchAsync`. `TurkeyTime.DayRangeUtc(date)` ile gün aralığı hesaplanır.
2. `BookableTrips`: `IgnoreQueryFilters([CompanyIsolation])` + `Scheduled` + kalkış gelecekte + firma aktif. Firma ve şehirlerle join yapılır, boş koltuk sayısı alt sorguyla hesaplanır.
3. Sıralama ve sayfalama SQL'de yapılır, sonra DTO'ya eşlenir.
4. Koltuk haritası aynı `BookableTrips` sorgusundan geçer. Bulunamayan sefer 404 döner.

## Kararlar ve nedenleri

- **Snapshot.** Sefer kendi koltuk envanterini taşır. Şablon düzenlemesinin eski seferlere yansımadığı hem birim hem entegrasyon testiyle kanıtlandı. Faz 4'teki "koltuk boş mu?" sorusu da tek satırlık bir güncellemeye iner.
- **Takvim kuralları saf bir fonksiyonda, saat dilimi parametre.** Türkiye'de yaz saati yok, bu yüzden dönüşümün doğruluğu İstanbul ile kanıtlanamaz. Aynı kod Europe/Berlin ile test edildi:
  - 2027-03-28'deki saat değişiminin iki yanında 10:00'ın UTC karşılığı farklı çıkıyor.
  - Saat değişiminde atlanan bir saat (02:30) reddediliyor.
- **Yarı açık aralık.** `[kalkış, varış)`: varan otobüs aynı dakikada yeniden kalkabilir. Plan yalnızca çakışan aralıkları yasaklıyor, arada bekleme süresi istemiyor.
- **Çakışma kontrolü yazma kilidi altında.**
  - Kontrol ile ekleme arasına başka bir istek girerse ikisi birden "çakışma yok" görebilir.
  - `BEGIN IMMEDIATE` kilidi en başta aldığı için istekler sırayla çalışıyor. Saf kurallar (tarih üretimi, domain kontrolleri) kilitten önce çalıştırılıyor ki kilit kısa tutulsun.
  - **Testin gerçekten başarısız olabildiği elle denendi:** Transaction geçici olarak kaldırıldı. 3 denemenin üçünde de 8 paralel isteğin hepsi 201 aldı, aynı otobüse 8 kat çakışan sefer yazıldı ve test kırmızıya döndü. Geri alındı, test yeniden 3/3 yeşil.
- **Düzenleme ve silme de yazma kilidi altında.** "Koltuk alınmamış" kontrolü ile koltukların değiştirilmesi arasına Faz 4'teki bir satın alma giremiyor.
- **Arama firma filtresini bilinçli olarak kapatıyor.** Anonim çağıranın firması olmadığı için filtre her şeyi gizlerdi. Kapatma sorguda tek bir yerde (`BookableTrips`) yapılıyor ve nedeni yanında yazıyor. Pasif firma kararının (Faz 2) arama tarafı burada uygulanıyor.
- **Kişisel veri yok, ödeme durumu da sızmıyor.** Koltuk haritasında `Pending` ve `Sold` aynı görünüyor (`Unavailable`). `bookingId` ve `version` gibi iç alanlar cevapta yok (testle doğrulandı).
- **Kültürden bağımsız doğrulama.** Bu fazda bulunan bir hata: `[Range(typeof(decimal), "0.01", ...)]` sınırları sunucunun kültürüyle okuyor. Türkçe Windows'ta ondalık ayırıcı virgül olduğu için her sefer isteği 500 dönüyordu.
  - Düzeltme: `ParseLimitsInInvariantCulture` ve `ConvertValueInInvariantCulture`.
  - Regresyon testi doğrulamayı tr-TR, en-US ve de-DE kültürlerinde çalıştırıyor. Düzeltme kaldırılınca tr-TR ve de-DE durumları kırmızıya dönüyor.
- **Enum'lar JSON'da ve DB'de ad olarak.** Blazor istemcisi ve Swagger için okunaklı. DB'de sıra değişikliğine karşı güvenli.

## Eklenen paketler

Yeni paket yok.

## Testler

| Proje | Test sınıfı | Kanıtladığı |
|---|---|---|
| UnitTests | `TripScheduleTests` (15) | Yalnızca seçili günler, aralık uçları dahil. İstanbul → UTC. Berlin'de yaz saati geçişi ve atlanan saatin reddi. Tam 90 gün serbest, 91 gün red. Ters aralık, boş gün listesi, eşleşmeyen gün. Süre sınırları. Geçmiş tarihlerin listelenmesi ("şimdi" de geçmiş sayılıyor). Mevcut seferle çakışma. Arka arkaya seferler serbest. İstek içi çakışma (25 saatlik günlük sefer) |
| UnitTests | `TripTests` (12), `TurkeyTimeTests` (3) | Şablon birebir ve `Available` kopyalanıyor. Şablon değişikliği eski seferi etkilemiyor. `Reschedule` yeni düzeni kopyalıyor. Pasif otobüs, aynı şehir, başka firmanın otobüsü ve fiyat sınırları. İstanbul gün aralığı ve yerel tarih |
| UnitTests | `ContractValidationTests` (5) | Fiyat sınırları tr-TR, en-US ve de-DE'de aynı çalışıyor |
| IntegrationTests | `CitiesTests` | 81 il anonim listeleniyor, plaka kodları doğru, Türkçe alfabe sırası (Bursa < Çanakkale, Isparta < İstanbul) |
| IntegrationTests | `CompanyTripTests` (23) | Tekli oluşturma: `Location`, UTC dönüşümü ve DB'de şablonla birebir koltuklar. Toplu oluşturma: gün sayısı ve sefer başına koltuk. Çakışmada hiç sefer oluşmuyor ve tarih bildiriliyor. İstek içi çakışma. Arka arkaya sefer. 422'ler (geçmiş, aynı şehir, fiyat). Toplu sınırlar. Bozuk istek → 400. Pasif otobüs. Satıştan önce düzenleme (yeni düzen kopyalanıyor). Satış varken düzenleme ve silme → 409. Düzenlemeyle çakışma. Silme. Şablon değişikliği eski seferi etkilemiyor. Seferi olan otobüs silinemiyor. Liste: tarih filtresi ve sayfalama. Başka firmaya 404. Yolcuya 403 |
| IntegrationTests | `TripConcurrencyTests` | 8 eşzamanlı aynı toplu istek: tam 1 tanesi 201, kalanlar 409, DB'de tek takvim (21 sefer) |
| IntegrationTests | `TripSearchTests` (9) | İstanbul gün sınırları (00:00 ve 23:30 dahil, ertesi gün ve önceki akşam hariç), sıralama, ters yön hariç. Firma, şehir, fiyat ve boş koltuk alanları. Sayfalama. Kalkmış sefer (sahte saatle 2 gün ileri) ne aramada ne koltuk haritasında. Pasif firmanın seferi gizli. Geçersiz sorgu → 400 |
| IntegrationTests | `SeatMapTests` | Düzen, durum ve yalnızca cinsiyet. Pending ve Sold aynı görünüyor. `bookingId` ve `version` yok. Bilinmeyen sefer → 404 |
| IntegrationTests | `PersistenceConventionsTests` (+1) | SQLite'ta metin olarak saklanan `DateTime` üzerinde aralık filtresi ve sıralama doğru (milisaniye dahil) |

**Elle doğrulama (smoke):** API geçici veritabanı, anahtar ve parolayla çalıştırıldı:
- 81 il listelendi.
- Toplu oluşturma 6 sefer üretti (İstanbul 09:30 = 06:30Z, her seferde 39 koltuk). Aynı istek tekrar edilince 6 tarihin hepsi listelenerek 409 döndü.
- Anonim arama doğru firma, şehir, fiyat ve 39/39 boş koltuk gösterdi. Koltuk haritası çalıştı.
- Aynı şehirle arama 400, seferi olan otobüsü silme `bus_has_trips` döndü.
- OpenAPI'de enum'lar ad olarak görünüyor.

## Varsayımlar

1. **Tekli sefer API'si:** Kalkış İstanbul tarihi (`departureDate`) ve saati (`localDepartureTime`, `HH:mm`), süre dakika olarak girilir. Varış = kalkış + süre. Tekli sefer, tek günlük toplu takvimle aynı kodu kullanır (§5.5).
2. **Sınırlar:** süre 10 dk – 48 sa. Fiyat 0,01–100.000 TL, en fazla iki ondalık. Toplu istekte haftanın günleri ad olarak gönderilir (`"Monday"`).
3. **Geçmiş tarih:** Toplu takvimde tek bir tarih bile geçmişteyse (bugünün saati geçmişse bugün de dahil) istek tamamen reddedilir ve geçmiş tarihler listelenir. Hepsi ya da hiçbiri kuralı geçerli.
4. **Çakışma:** Yalnızca aynı otobüsün `Scheduled` seferleri, yarı açık aralıkla. Otobüsün bir önceki seferi hangi şehirde bitirdiği kontrol edilmez (kapsam dışı).
5. **Pasif otobüs:** Yalnızca yeni sefere atanamaz. Mevcut seferleri satışta kalır.
6. **Düzenleme ve silme:** Kalkmış sefer düzenlenemez (`422 trip_departed`). İptal edilmiş sefer düzenlenemez ve silinemez (`409 trip_unavailable`, Faz 6). Koltuğu alınmış sefer düzenlenemez ve silinemez (`409 trip_has_sales`).
7. **Koltuk haritası cevabı:** Plandaki koltuk alanlarına ek olarak seferin özetini de (firma, şehirler, saatler, fiyat, boş koltuk) içerir. Böylece Blazor sayfası yenilendiğinde ayrı bir istek gerekmez.
8. **Listeler:** Arama sayfa boyutu en fazla 50 (varsayılan 20), firma listesi en fazla 100. Eşit kalkışlarda sefer kimliğine göre sıralanır.
9. **Şehir listesi:** SQLite Türkçe sıralama yapmadığı için 81 satır bellekte `tr-TR` kurallarıyla sıralanıyor. Cevap 1 gün önbelleğe alınabilir (`Cache-Control`).
10. **DB check constraint'leri:** `OriginCityId <> DestinationCityId` ve `ArrivalUtc > DepartureUtc`. Domain kurallarının DB'deki yedeği.

## Bilinen eksikler ve notlar

- **Faz 4'e bırakılanlar:**
  - `TripSeat` durum geçişleri (`Claim`, `Touch`, `MarkSold`, `Release`) ve `TripSeat.BookingId` yabancı anahtarı.
  - "Koltuk alınmış" kontrolü şu an yalnızca koltuk durumuna bakıyor. Faz 4'te başarısız (`Failed`) booking'ler de seferi referanslayacağı için silme kuralı "hiç booking yok" olarak genişletilmeli.
- **Faz 6:** Sefer iptali ve `Cancelled` durumu.
- **Test kısayolu:** Satış testlerinde koltuk, satın alma yerine doğrudan DB'de `Sold` yapılıyor (`TripTestHelpers.MarkSeatTakenAsync`). Faz 4'te gerçek satın alma akışıyla da test edilecek.
- **Dağıtım notu:** "Europe/Istanbul" saat dilimi işletim sisteminin ICU/tz verisinden okunuyor. Bu veri olmayan bir ortamda (ör. ICU'suz minimal Linux imajı) uygulama açılmaz. Windows ve standart .NET imajlarında sorun yok.
- **Ölçek:** En büyük toplu istek (91 sefer × 80 koltuk) tek transaction'da yaklaşık 7.300 koltuk satırı yazar. Ders projesi ölçeğinde sorun değil.
