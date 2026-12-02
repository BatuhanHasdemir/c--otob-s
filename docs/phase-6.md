# Faz 6 — İptal/iade

**Durum:** tamamlandı.

- `dotnet build`: 0 uyarı, 0 hata.
- `dotnet test`: 539/539 yeşil (200 birim, 230 entegrasyon, 109 Web). Faz 5'e göre +50 birim, +23 entegrasyon, +17 Web.

## Faz başında alınan kararlar

| Konu | Karar |
|---|---|
| PDF ve QR kütüphanesi (lisans kontrolüyle) | **QuestPDF + Net.Codecrete.QrCodeGenerator.** QuestPDF'in Community lisansı bu proje için ücretsiz. QR kodu bağımlılıksız, MIT lisanslı bir kütüphaneyle SVG olarak üretilip PDF'e çiziliyor. Elenen seçenekler ve nedenleri "Eklenen paketler" bölümünde. |

## Ne yapıldı

- **Domain:**
  - `RefundPolicy` (`src/BusTicket.Domain/Bookings/RefundPolicy.cs`): iade kademeleri ("kalkışa en az X saat → %Y"), `RateFor(departure, now)` ve `Amount(price, rate)` (kuruşa, `MidpointRounding.AwayFromZero`). Kurucu bozuk tabloyu reddeder: sıfır ya da negatif eşik, 0–100 dışı oran, aynı eşik iki kez, kısa sürede uzun süreden yüksek oran.
  - `Ticket.CancelByPassenger` / `CancelByCompany` (`Booking.cs`): yalnızca `Active` bilet iptal edilir, yoksa `ticket_not_active`. İptal zamanı `CancelledAtUtc`'ye yazılır.
  - `Refund.ForTicket` (`Payments.cs`): iptal edilmiş bir biletin, kendi rezervasyonunun başarılı ödemesinden iadesi. Tutar biletin fiyatından hesaplanır, oran 1–100 olmalı, sebep `Compensation` olamaz.
  - `TripSeat.Vacate`: satılmış koltuğu, yalnızca sahibi olan rezervasyon için boşaltır (`Version++`).
  - `Trip.Cancel`: zaten iptal edilmişse `trip_already_cancelled`, kalkmışsa `trip_departed`.
- **Contracts:**
  - Yeni: `RefundQuoteDto`, `TicketCancellationDto`, `TripCancellationDto` (`TicketContracts.cs`), `TicketRefundDto`, `RefundStatusDto`, `RefundReasonDto`.
  - `TicketDto`'ya `CancelledAtUtc` ve `Refund`, `BookingTripDto`'ya sefer `Status` eklendi. Yolcu iptal edilen biletin iadesini ve seferin iptal edildiğini rezervasyonunda görür.
  - Yeni hata kodları: `ticket_not_active`, `trip_already_cancelled`.
- **Application:**
  - `TicketService` (`Application/Tickets`): iade teklifi, bilet iptali, PDF.
  - `TripCancellationService` (`Application/Trips`): sefer iptali.
  - `RefundExecutor` (`Application/Bookings`): bekleyen iadeleri ödeme sağlayıcısına gönderip sonucu yazar. Faz 4'teki tazminat iadesi de artık bunu kullanıyor, iade kodu tek yerde.
  - `RefundPolicyOptions` + `RefundPolicyOptionsValidator`: `RefundPolicy` ayarı, açılışta doğrulanır.
  - `TicketDocument`, `ITicketPdfGenerator`, `TicketQrPayload`: PDF'e girecek veri ve QR içeriği.
- **Infrastructure:**
  - `QuestPdfTicketGenerator` (`Infrastructure/Tickets`): A5 yatay bilet ve QR kodu.
  - DI'da QuestPDF Community lisansı seçilir. İade ayarı doğrulayıcısıyla birlikte kaydedilir.
- **API:**
  - `TicketsController` (`api/tickets`, yalnızca `Passenger`, önbelleğe alınmaz):
    - `GET {id}/refund-quote`
    - `POST {id}/cancel`
    - `GET {id}/pdf`
  - `CompanyTripsController`: `POST api/company/trips/{id}/cancel`.
  - CORS politikası `Content-Disposition` başlığını açar, böylece Web PDF'in dosya adını okuyabilir.
  - `appsettings.json`: `RefundPolicy:Tiers`.
- **Web:**
  - `BookingDetail.razor`: her bilette **PDF** ve **İptal et**, "İade" sütunu ("₺325,00 (%50) · İade edildi"). Sefer iptal edildiyse uyarı gösterilir.
    - İptal penceresi tutarı sunucunun teklifinden gösterir.
    - Sonuç bildirim (snackbar) olarak gelir, sayfa tazelenir.
  - `MyBookings.razor`: "1 bilet iptal edildi", "İptal edildi", "Sefer iptal edildi" etiketleri.
  - `Tickets/TicketActions.cs`: hangi düğmenin görüneceği ve metinler.
  - `BusTicketApi`: `GetRefundQuoteAsync`, `CancelTicketAsync`, `GetTicketPdfAsync`.
  - Dosya kaydetme: `Ui/FileDownloader.cs` + `wwwroot/js/download.js` (blob adresi ve geçici `<a download>`).
  - `ErrorMessages` ve `Display` için Türkçe metinler eklendi.

## Uçtan uca iz: yolcu bileti iptal ediyor

1. **Teklif.** `BookingDetail.razor` **İptal et** → `CancelAsync(ticket)` → `BusTicketApi.GetRefundQuoteAsync` → `GET /api/tickets/{id}/refund-quote` → `TicketsController.RefundQuote` → `TicketService.QuoteRefundAsync`:
   - `FindOwnedAsync`: `Tickets` ⋈ `Bookings`, `booking.UserId == çağıran` ve `Confirmed`. Değilse 404, başkasının bileti de 404. Sefer, firma izolasyon filtresi bilinçli olarak kapatılarak okunur (yolcunun firması yoktur).
   - `EnsureCancellable`: bilet aktif değilse `409 ticket_not_active`, kalkış geçtiyse `422 trip_departed`.
   - `RefundPolicy.RateFor` ve `RefundPolicy.Amount` → `RefundQuoteDto` (fiyat, oran, tutar). Hiçbir şey yazılmaz.
2. **Onay.** `TicketActions.ConfirmationMessage` → `IDialogService.ShowMessageBoxAsync`: "… ₺650,00 tutarın %50 kadarı, yani ₺325,00 kartınıza iade edilecek. Bu işlem geri alınamaz."
3. **İptal.** `BusTicketApi.CancelTicketAsync` → `POST /api/tickets/{id}/cancel` → `TicketsController.Cancel` → `TicketService.CancelAsync`:
   1. `BeginTransactionAsync` = SQLite `BEGIN IMMEDIATE`: yazma kilidi baştan alınır.
   2. Kilidin içinde bilet yeniden okunur, kurallar yeniden denetlenir, oran sunucu saatiyle yeniden hesaplanır.
   3. `Ticket.CancelByPassenger` → `TripSeat.Vacate` (koltuk `Available`, `Version++`).
   4. Tutar > 0 ise rezervasyonun başarılı `Payment`'ı okunur, `Refund.ForTicket(…, PassengerCancellation)` → `Refund(Pending)`.
   5. `SaveChanges` + `Commit`. Bu noktadan sonra isteğin iptali dikkate alınmaz.
   6. Transaction dışında `RefundExecutor.CompleteAsync` → `IPaymentGateway.RefundAsync` (zaman aşımı `Payments:TimeoutSeconds`) → `Refund.MarkSucceeded` ya da `MarkFailed` → `SaveChanges`.
   7. `200` + `TicketCancellationDto` (durum, oran, tutar, iade durumu).
4. **Sonuç.** `TicketActions.CancelledMessage` → "Bilet iptal edildi. ₺325,00 kartınıza iade edildi."
   - Sayfa `GET /api/bookings/{pnr}` ile tazelenir. `BookingService.LoadDtosAsync` biletlerin iadelerini (`Refunds.TicketId`) ve seferin durumunu da getirir.
   - Koltuk haritada yeniden boş görünür ve satılabilir.

## Uçtan uca iz: firma seferi iptal ediyor

1. `POST /api/company/trips/{id}/cancel` → `CompanyTripsController.Cancel` (`CompanyAdmin` politikası) → `TripCancellationService.CancelAsync`.
2. `BEGIN IMMEDIATE`. Sefer `Id` ve çağıranın `CompanyId`'si ile aranır. Başka firmanın seferi de 404 döner. `Trip.Cancel` kuralları: zaten iptal edilmişse `409 trip_already_cancelled`, kalkmışsa `422 trip_departed`.
3. Seferin aktif biletleri (`Tickets` ⋈ `Bookings.TripId`) ve rezervasyonların başarılı ödemeleri okunur. Her bilet için `CancelByCompany` ve `Refund.ForTicket(…, 100, TripCancellation)`.
4. `SaveChanges` + `Commit`, sonra `RefundExecutor.CompleteAsync`.
5. `200` + `TripCancellationDto`: sefer (`Cancelled`), iptal edilen bilet sayısı, iade toplamı, başarısız iade sayısı.
6. Etkileri:
   - Sefer aramada çıkmaz, koltuk haritası 404 döner.
   - Yeni satın alma `409 trip_unavailable` alır.
   - O anda ödemesi süren bir satın alma, TX-2'de seferi satışta bulamaz. Ödeme tazminat olarak tamamen iade edilir (Faz 4, §6.1-f). Bu fazda entegrasyon testiyle kanıtlandı.

## Kararlar ve nedenleri

- **Oranı sunucu hesaplar, istemci yalnızca gösterir.** İade tablosu yapılandırmadan gelir (§5.3: "kodda sabit değil"). Arayüz eşikleri bilmez. Onaydan önce `refund-quote` ucunu çağırıp sunucunun hesapladığı tutarı gösterir. Kural iki yerde yazılsaydı ayar değişince arayüz yanlış tutar söylerdi.
- **İptal tek transaction'da, iade çağrısı dışarıda.** Faz 4'teki tazminatla aynı desen. Ödeme sağlayıcısını transaction içinde beklemek SQLite'ın tek yazıcısını kilitlerdi. Önce "iade borcu" (`Refund(Pending)`) bilet iptaliyle atomik yazılır, sonra sağlayıcı çağrılır.
- **`BEGIN IMMEDIATE` ile sıralama, unique index ile güvenlik ağı.** Aynı biletin eşzamanlı iki iptali ya da yolcu iptaliyle sefer iptalinin çakışması ardışık çalışır. İkinci işlem kilidi bekler, sonra bileti iptal edilmiş görür ve temiz bir `409 ticket_not_active` alır. Ek önlemler:
  - `Refunds.TicketId` üzerindeki unique index (Faz 4) bir bilete ikinci iadenin yazılmasını veritabanı düzeyinde engeller.
  - Koltuğun `Version` belirteci, kilit olmasa bile ikinci boşaltmayı engeller.
- **Bilet bazında iptal.** §5.3 bileti iptal ettirir, rezervasyonu değil. Aile rezervasyonundan tek kişi vazgeçebilir. Rezervasyonun kendisi `Confirmed` kalır, bilet durumları ayrı izlenir.
- **Yuvarlama domain'de.** `RefundPolicy.Amount` tutarı kuruşa yuvarlar. Örnek: 650,05 × %50 = 325,025 → 325,03. Para DB'ye kuruş (`long`) olarak yazıldığından sonradan yuvarlama farkı oluşmaz.
- **Sınırlar yüksek orana ait.** Kalkışa tam 12 saat kala %90, tam 2 saat kala %50 verilir. §5.3'teki "≥ 12 saat" ve "2 saat ≤ süre" ifadeleriyle aynı.
- **Ayar açılışta doğrulanır.** Bozuk bir `RefundPolicy` (boş liste, negatif ya da sonsuz saat, 0–100 dışı oran, artan oran) API'yi açılışta durdurur. Yanlış tutar iade etmektense hiç açılmamak daha güvenli.
- **PDF sunucuda üretilir.** Bilet verisinin (yolcu adı, PNR) tek kaynağı API. İstemcide PDF üretmek, WebAssembly'ye ağır bir kütüphane ve yazı tipi taşımak demekti. Dosya, token gerektiren bir uçtan `fetch` ile alınır ve blob adresiyle kaydedilir. Doğrudan bağlantı verilseydi token adres satırına konması gerekirdi.
- **QR'da kişisel veri yok.** İçerik `BUSTICKET;PNR=…;TICKET=…;SEAT=…`. Bilet doğrulama/QR tarama ucu kapsam dışı (§14), QR yalnızca bileti tanımlar.

## Eklenen paketler

| Paket | Sürüm | Lisans | Neden |
|---|---|---|---|
| `QuestPDF` | 2026.9.2 | QuestPDF Community License v3.0 | PDF bilet. Akıcı C# API'si, Türkçe karakterleri kapsayan gömülü yazı tipi (Lato), NuGet bağımlılığı yok. |
| `Net.Codecrete.QrCodeGenerator` | 3.2.1 | MIT | QR kodu SVG olarak üretir, QuestPDF `Svg()` ile çizer. Bağımlılığı yok. |

**Lisans ayrıntısı:**
- **QuestPDF Community lisansı** açık kaynak (OSI) değil, kaynağı açık bir lisanstır. Ücretsiz kullanım şunları kapsar:
  - bireyler ve eğitim/öğrenme amaçlı kullanım,
  - kâr amacı gütmeyen kuruluşlar,
  - yıllık brüt geliri 1 milyon ABD dolarının altındaki şirketler.

  Bu ders projesi bu kapsamda. Kullanım kodda `QuestPDF.Settings.License = LicenseType.Community` ile beyan edilir (`QuestPdfTicketGenerator.UseCommunityLicense`). Lisans kaynakları:
  - https://www.questpdf.com/license/community.html
  - https://www.questpdf.com/license/guide.html
  - https://www.nuget.org/packages/QuestPDF/2026.9.2/license

  Proje ileride ticari ve bu sınırın üstünde bir kuruluşta kullanılırsa ücretli lisans gerekir.
- **Elenen seçenekler:**
  - **PDFsharp 6.x:** lisansı AGPL-3.0'a geçmiş. Ağ üzerinden sunulan bir API'de kaynak kodu paylaşma yükümlülüğü getirir.
  - **QRCoder:** MIT lisanslı, ama `System.Drawing.Common`'a bağımlı. Bu paket Windows dışında desteklenmiyor.
- QuestPDF yerel bir çizim kütüphanesi (`questpdf_skia`) ve sıkıştırılmış Lato yazı tipini (`questpdf_fonts_lato.br`) çıktıya kopyalar. Sistem yazı tipleri kullanılmaz, PDF her makinede aynı görünür.

## Testler

| Proje | Test sınıfı | Kanıtladığı |
|---|---|---|
| UnitTests | `RefundPolicyTests` | §5.3 tablosu: 48 sa / **tam 12 sa** → %90, 12 sa − 1 dk / **tam 2 sa** → %50, 2 sa − 1 dk / 1 dk → %0. Sınırdan bir tick sonra alt oran. Kuruş yuvarlama: 650,05 × %50 = **325,03**, 0,01 × %50 = 0,01, 333,33 × %90 = 300,00. Kademeler sıralanıyor. Bozuk tablolar reddediliyor (sıfır/negatif eşik, oran > 100 ya da < 0, aynı eşik, artan oran). Boş tablo hiç iade etmiyor |
| UnitTests | `TicketCancellationTests` | Yolcu ve firma iptali durumu ve zamanı yazıyor. İptal edilmiş bilet ikinci kez iptal edilemiyor (`ticket_not_active`). İade biletin fiyatından hesaplanıyor (rezervasyon toplamından değil). İade yalnızca aynı rezervasyonun başarılı ödemesinden ve iptal edilmiş bilet için yapılıyor. Oran 1–100. Sebep tazminat olamıyor. İade bir kez tamamlanıyor |
| UnitTests | `SeatVacateAndTripCancelTests` | Satılmış koltuk boşalıyor ve `Version` artıyor. Bekleyen ya da başka rezervasyonun koltuğu boşaltılamıyor. Sefer kalkıştan bir tick öncesine kadar iptal edilebiliyor. İkinci iptal `trip_already_cancelled`, kalkmış sefer `trip_departed` |
| UnitTests | `RefundPolicyOptionsTests`, `TicketQrPayloadTests` | Dağıtılan ayar geçerli ve varsayılanla aynı. Küsuratlı saat geçerli. NaN, ±sonsuz, 0, negatif, 1 yıldan uzun saat, oran > 100, artan oran ve boş liste doğrulamada başarısız (istisna fırlatmadan). QR içeriği PNR, bilet ve koltuktan oluşuyor, yolcu adı yok |
| UnitTests | `ErrorCodeContractTests` (güncellendi) | `Ticket.NotActiveCode`, `Trip.AlreadyCancelledCode`, `Trip.DepartedCode` sözleşmedeki kodlarla aynı |
| IntegrationTests | `TicketCancellationTests` | Mutlu yol (%90): bilet iptal, koltuk `Available` ve yeniden satılabiliyor, iade `Succeeded`, ödeme sağlayıcısına tek iade çağrısı, rezervasyonda iade görünüyor, diğer bilet etkilenmiyor. Kalkışa 6 saat kala %50 (325,03), 1 saat kala %0 (iade satırı yok, sağlayıcı çağrılmıyor, koltuk yine boşalıyor). Teklif hiçbir şey değiştirmiyor ve iptalle aynı tutarı veriyor. İkinci iptal `409 ticket_not_active`. **6 eşzamanlı iptal: tam 1 başarı, diğerleri `409 ticket_not_active`, tek iade.** Veritabanı aynı bilete ikinci iadeyi reddediyor (unique index). Sağlayıcı iadeyi reddederse bilet iptal kalıyor, iade `Failed`. Başkasının bileti (iptal, teklif, PDF) 404. Anonim 401, firma ve platform yöneticisi 403. Kalkıştan sonra iptal ve teklif `422 trip_departed`, PDF yine alınabiliyor |
| IntegrationTests | `TicketPdfTests` | `200`, `application/pdf`, dosya adı `bilet-{PNR}-koltuk-{n}.pdf`, `Cache-Control: no-store`, içerik `%PDF-` ile başlıyor. İptal edilmiş bilet `409` |
| IntegrationTests | `TripCancellationTests` | Aktif biletlerin hepsi `CancelledByCompany` ve %100 iade. Önceden yolcunun iptal ettiği bilet tek (%90) iadesini koruyor. Toplamlar doğru. İptal edilen sefer aramada yok, haritası 404, satın alma `409 trip_unavailable`, firma seferi `Cancelled` olarak görüyor. İkinci iptal `409 trip_already_cancelled`. Kalkmış sefer `422`. Başka firma ve bilinmeyen sefer 404. Yolcu ve platform yöneticisi 403, anonim 401. İptal edilen seferin bileti yolcu tarafından iptal edilemiyor, PDF'i alınamıyor. Reddedilen iadeler sayılıyor. **Ödeme sürerken iptal edilen sefer: satın alma `409 trip_unavailable`, ödeme tazminatla tamamen iade.** **Yolcu iptaliyle sefer iptali aynı anda (4 tur): her bilete tam bir iade, kazanan hangisiyse durum ona uygun.** |
| IntegrationTests | `CorsTests` (+1) | Web kökeninden gelen cevapta `Access-Control-Expose-Headers: Content-Disposition` |
| Web.Tests | `TicketActionsTests` | İptal düğmesi yalnızca aktif bilet, planlı sefer ve kalkış öncesi. PDF yalnızca aktif bilet. İade metni ("₺405,00 (%90) · İade edildi", "İade yok", "-"). Onay metni teklifteki tutarı söylüyor, %0'da "iade edilmeyecek". Sonuç metni iade durumuna göre. Biletlerim etiketleri. `RefundStatus` ve `Percent` Türkçe |
| Web.Tests | `TicketApiTests` | İptal gövdesiz `POST` ile doğru adrese gidiyor ve sonucu okuyor. `409` cevabı `ApiException.Code` olarak geliyor. PDF dosya adı `Content-Disposition`'dan alınıyor, yoksa `bilet.pdf` |
| Web.Tests | `ErrorMessagesTests` (mevcut) | Yeni iki kodun Türkçe karşılığı var. Bu test, kodlar eklenip çeviri yapılmadan önce kırmızıydı |

**Testin gerçekten başarısız olabildiğinin kanıtı (§11 yöntemi):** `TicketService.CancelAsync` içindeki `BEGIN IMMEDIATE` transaction'ı geçici olarak kaldırıldı. "6 eşzamanlı iptal" testi 3 koşunun 3'ünde kırmızı oldu: kaybeden istekler `ticket_not_active` yerine `concurrency_conflict` aldı. Bu koşularda da çift iade olmadı, çünkü koltuğun `Version` belirteci ikinci kaydı reddetti. Kilit geri konunca test yeşile döndü.

**Tarayıcıda elle doğrulama.** API (5080) ve Web, Claude'un yerleşik tarayıcısında http profilleriyle ve Faz 5'teki demo veritabanıyla çalıştırıldı. Açık olan demo oturumunuza dokunmamak için Web ayrıca 5091 portunda, ayrı bir kökende açıldı ve yeni bir test yolcusu kullanıldı.
- Ertesi sabah 08:30 seferinde 2 bilet. Kalkışa yaklaşık 9 saat 45 dakika kala **İptal et**: pencerede "%50 kadarı, yani ₺325,00". Onaydan sonra "Bilet iptal edildi. ₺325,00 kartınıza iade edildi." Satırda "İptal edildi" ve "₺325,00 (%50) · İade edildi". İptal edilen biletin düğmeleri kayboldu.
- **PDF:** tarayıcıya `bilet-3K9JRC-koltuk-3.pdf` adıyla blob olarak verildi. API'den alınan dosyada (45 KB) Türkçe karakterler ("İstanbul", "Perşembe", "Çarşamba"), İstanbul saatleri, "650,00 TL" ve QR kodu doğru çizildi.
- **Firma iptali:** firma yöneticisi API ile ayrı bir test seferini iptal etti (1 bilet, 480 TL iade). Biletlerim'de "Sefer iptal edildi" etiketi çıktı. Ayrıntıda uyarı, "Firma iptal etti" ve "₺480,00 (%100) · İade edildi" görüldü.
- Konsolda uygulama hatası yok. CSP, blob indirmeyi engellemiyor. Engellenen tek istek, doğrulama sırasında benim elle denediğim `fetch(blob:)` çağrısıydı (`connect-src` gereği).
- OpenAPI'de PDF ucunun 200 cevabı `application/pdf` (`string`, `binary`), hatalar `application/problem+json`.

## Varsayımlar

1. **İade teklifi ucu (`GET /api/tickets/{id}/refund-quote`) planda yok, eklendi.** Arayüz, oranı kendisi hesaplamadan onay penceresinde tutarı gösterebilsin diye. Kalkış ile teklif arasında bir eşik geçilirse iptal, sunucu saatindeki oranla yapılır. Sonuç mesajı gerçek tutarı söyler.
2. **%0 iptalde iade satırı yok.** Bilet iptal edilir, koltuk boşalır. `Refund` yazılmaz ve sağlayıcı çağrılmaz. Cevapta `refundAmount: 0`, `refund: null`. §5.3'teki "iptal edilir, iade yok" böyle yorumlandı.
3. **Sefer iptalinde koltuk durumları değişmez.** Sefer satıştan çıktığı ve haritası 404 döndüğü için koltukları boşaltmak bir şey kazandırmaz. Satılmış koltuklar geçmiş kaydı olarak kalır. Yolcu iptalinde ise koltuk §5.3 gereği boşalır.
4. **PDF yalnızca aktif bilet için, kalkıştan sonra da alınabilir.** Yolculuk sırasında da gösterilebilsin diye. İptal edilmiş biletin PDF'i `409 ticket_not_active`.
5. **QR içeriği** `BUSTICKET;PNR=…;TICKET=<guid, tiresiz>;SEAT=<no>`. İmzasız, çünkü doğrulama ucu kapsam dışı (§14).
6. **Hata kodları:** sefer zaten iptal edilmişse yeni `409 trip_already_cancelled`. Kalkmış seferde mevcut `422 trip_departed`. Bilet hem iptal edilmiş hem kalkmışsa önce `ticket_not_active` söylenir.
7. **Sefer iptalini yalnızca seferin kendi firmasının yöneticisi yapar** (§5.4). PlatformAdmin 403 alır.
8. **Sefer iptali iadelerden biri başarısız olsa da 200 döner.** Sefer ve biletler iptal edilmiştir. Başarısız iadeler cevapta `failedRefundCount` ile, her bilette `refund.status: Failed` ile görünür.
9. **PDF biçimi:** A5 yatay, ana renk `#0B5CAD`, Türkiye saati. Para "650,00 TL" yazılır, ₺ işareti kullanılmaz (her yazı tipinde bulunmayabilir). Dosya adı `bilet-{PNR}-koltuk-{n}.pdf`.
10. **`RefundPolicy` ayar biçimi:** `RefundPolicy:Tiers` listesi, her öğe `HoursBeforeDeparture` (küsuratlı olabilir) ve `RatePercent`. En kısa kademenin altında iade yoktur.
11. **Arayüz:** iptal penceresi MudBlazor'un hazır onay kutusu. Bilet ayrıntısındaki bilgi metni eşikleri yazmaz, "iade tutarı onaydan önce gösterilir" der (eşikler ayardan geldiği için).
12. **Firmanın sefer iptali için arayüz yok.** Firma yönetim ekranları Faz 7'de (§12). Şimdilik Swagger ya da API ile yapılır.

## Bilinen eksikler ve notlar

- **Çöken süreçte bekleyen iade.** İptal kaydedildikten sonra ve sağlayıcı çağrılmadan önce süreç çökerse iade `Pending` kalır. Bunları tarayan bir iş yok. Tazminat iadesinde de durum aynı (Faz 4).
- **Başarısız iade yeniden denenmez.** §5.3 gereği manuel yeniden deneme kapsam dışı. Şimdilik yalnızca log'a yazılıyor. Audit kaydı Faz 7'de eklenecek. Simülatörde iade hep başarılıdır, `Failed` yalnızca testte zorlanarak görülür.
- **Sefer iptali ve bilet iptali için audit kaydı yok.** §5.4'teki "Audit'e düşer" maddesi audit altyapısıyla birlikte Faz 7'de.
- **Yolcuya bildirim yok.** Sefer iptalini yolcu Biletlerim'de görür. E-posta/SMS kapsam dışı (§14).
- **Bilet ayrıntısında dar ekran.** "İade" ve işlem sütunları eklenince tablo dar ekranda sarıyor. Faz 8 cilasında kart görünümüne geçilebilir.
- **Doğrulama betiklerindeki bozuk karakter.** Tarayıcı doğrulaması için kullandığım geçici PowerShell betikleri BOM'suz UTF-8'di. Windows PowerShell 5.1 bunları ANSI okuduğu için test yolcusunun adı "DoÄŸrulama" olarak kaydedildi. Bu bir uygulama hatası değil, depodaki `scripts/demo-data.ps1` etkilenmiyor.
