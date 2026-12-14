# Faz 19 — Aktarmalı yolculuk görünümü

Bu faz PLAN.md'de yoktu, sonradan istendi. İstek:

> "Arkadaşın eklediği aktarmalı yolculuk arayüzünü sitenin geri kalanıyla aynı görsel dile getir. İş mantığı, API ve sözleşmeler değişmez; yalnızca görünüm."

Kapsam:

- **Değişen sayfalar:** aktarmalı arama, aktarmalı satın alma, aktarmalı işlem sayfası, Biletlerim'in aktarmalı bölümü ve aktarmalı bir ayağın bilet sayfasındaki not.
- **Eklenenler:** bir bileşen (`JourneyLine`), bir görünüm yardımcısı (`JourneyView`) ve yardımcıyı denetleyen testler.
- **Değişmeyenler:**
  - Sunucu, API, sözleşmeler ve veri modeli.
  - Satın alma akışının mantığı: deneme anahtarı, oturumda saklanan deneme, haritaların yenilenmesi, ödeme, sonucun sorgulanması ve yeniden deneme. Bu dosyalarda yalnızca işaretleme ve sınıf adları değişti.
  - Migration yok, yeni paket yok.
- PLAN.md'ye dokunulmadı.

İş, arkadaşın aktarmalı yolculuk özelliğinin üzerine yapıldı: PR #4 (`80c3bec`), yerelde birleştirmesi `c188feb`.

## Tasarım okuması

Aktarmalı sayfalar sitenin geri kalanından ayrı görünüyordu. Faz 13, 17 ve 18'in diliyle karşılaştırınca fark şuydu:

| Konu | Sitenin geri kalanı | Aktarmalı sayfalar |
| --- | --- | --- |
| Bloklar | Kart yok; bölümler kalın bir çizgiyle açılır, satırları ince çizgiler ayırır (Faz 17). | İki kapsamlı CSS dosyası (`ConnectingTrips.razor.css`, `ConnectingCheckout.razor.css`) her formu ve her yolculuğu çerçeveli, köşeleri yuvarlak bir kutuya koyuyordu. İşlem sayfasında `MudPaper`, bilet sayfasında `MudAlert` vardı. |
| Rota | Bir sefer, kalkıştan varışa duraklı bir çizgidir (Faz 17), çizgi firmanın rengindedir (Faz 18, 2. tur). | İki ayak yan yana iki yazı bloğuydu, aktarma aralarında bir satır yazıydı. |
| Satın alma | Geniş ekranda iki sütun (Faz 13); başlıklarda renkli hatlar (Faz 18). | Her genişlikte tek sütun. |
| Hareket | Sayfa ve satır girişleri (Faz 13). | Yok. |

Çözüm, aktarmalı yolculuğu tek seferin diliyle çizmek:

- **Tek çizgi, üç durak:** kalkış, aktarma ve varış aynı çizginin duraklarıdır. İlk ayak ilk firmanın, ikinci ayak ikinci firmanın rengindedir.
- **Aktarma durağı:** metro haritalarındaki aktarma istasyonu gibi kalın, mürekkep renginde bir halka. Altında beklenecek süre yazar.
- **Ortak parçalar:** bu çizgi arama satırlarında, satın alma şeridinde, işlem sayfasında ve Biletlerim'de aynı bileşenle çizilir.
- **Kalanı eski fazlardan:** çizgili bloklar, başlık hatları, iki sütunlu satın alma ve giriş hareketleri. Bunlar için yeni bir kural uydurulmadı, mevcut sınıflar ve değişkenler kullanıldı.

## Ne yapıldı

### Ortak parçalar

- **`Ui/JourneyView.cs` (yeni):**
  - `JourneyLeg` kaydı, çizginin bir ayağıdır: firma, kalkış ve varış şehri, kalkış ve varış saati. Arama sonucundan (`ConnectingTripLegDto`) ya da satın alma sayfasındaki koltuk haritasının seferinden (`TripSummaryDto`) kurulur.
  - `JourneyView.ToneStyle(ilk, ikinci)` satıra, şeride ya da bloğa iki rengini veren satır içi stili üretir: `--tone:var(--hue-violet);--tone-2:var(--hue-coral)`. Renkleri `CompanyMark.Colour` seçer (Faz 18, 2. tur), böylece bir firma her sayfada aynı renktedir.
  - `JourneyView.DaysAfterStart` bir saatin ilk kalkıştan kaç takvim günü sonra olduğunu Türkiye saatine göre sayar. Çizgi o saatin yanına "+1" yazar.
  - `JourneyView.StateTone` aktarmalı bir satın almanın durumunu renge çevirir:
    - `ok` (yeşil): iki rezervasyon da onaylı.
    - `bad` (kırmızı): satın alma biletsiz bitti.
    - `warn` (sarı): satın alma açık ya da durumu henüz bilinmiyor.
    Durum cümlesi yine arkadaşın `JourneyDisplay.Status`'undan gelir; bu yalnızca onu renklendirir.
- **`Components/JourneyLine.razor` (yeni):** rota çizgisidir: beş öğeli bir `<ol>`, sırasıyla kalkış, 1. ayak, aktarma, 2. ayak ve varış.
  - Duraklarda saat çizginin üstünde, şehir altındadır.
  - Ayakların süresi çizginin üstünde küçük bir hap içinde yazar.
  - Aktarma durağında varış ve kalkış saati bir tireyle yan yana durur, şehrin altında bekleme süresi yazar ("2 sa aktarma").
  - Ekran okuyucu için görünmeyen önekler var: "Kalkış: ", "Ege Yıldızı Turizm, ", "Aktarma: " ve "Varış: ".
  - Çizginin kabı (`.journey-box`) 36rem'den darsa çizgi yandan aşağı inen bir raya döner (container query `journey`). Bu telefonda ve dar sütunlarda olur.
- **`Components/ConnectingLeg.razor`:** arama satırının solundaki ayak bilgisidir: firma rozeti, firma adı, güzergâh, ayağın fiyatı ve boş koltuk sayısı. İki ayağın rozetlerini firmaların renginde ince bir çizgi bağlar. Boş koltuğu kalmayan ayakta bu bilgi vurgu renginde yazar.

### Arama (`Pages/ConnectingTrips.razor`)

- **Arama kutusu:** kart olarak kaldı (Faz 17'de de arama kutusu kart kaldı).
  - Dört alan geniş ekranda tek satırdadır, telefonda iki sütuna iner.
  - Alanlar arkadaşın formundaki gibi tarayıcının kendi `select` ve `input type="date"` öğeleri. MudBlazor'un çerçeveli alanlarına benzetildi: aynı yükseklik, kalın çizgi, odakta marka renginde halka.
  - "Sefer ara" ana sayfadaki gibi vurgu rengindedir ve alanlar kadar yüksektir.
- **Sonuçlar:** Faz 17'deki arama satırları gibi ince çizgilerle ayrılmış satırlar (`.trip-list`, `.trip-card--journey`). Bir satırın üç bölümü var:
  - Solda iki ayağın firması.
  - Ortada rota çizgisi.
  - Sağda kişi başı fiyat, yolculuğun toplam süresi ve "Koltuk seç".

  Fare satırın üstüne gelince satır ilk firmanın renginde hafifçe boyanır (Faz 18).
- **Satışta olmayan yolculuk:** satırın çizgisi ve renkleri griye döner, düğme "Satışta değil" diye pasif kalır, altında arkadaşın cümlesi yazar.
- **Diğer durumlar:**
  - Yüklenirken satır biçiminde iskeletler görünür.
  - Arama yapılmamışsa ya da sonuç yoksa simgeli boş durum görünür.
  - Sonuç sayfaları tek seferli aramadaki gibi `MudPagination` ile gezilir.
- **Dar ekranlar:**
  - 1200 pikselden dar ekranda firmalar ve fiyat üstte, çizgi altta kendi satırındadır.
  - 600 pikselden dar ekranda bölümler alt alta gelir. Fiyat solda, düğme sağdadır.

### Satın alma (`Pages/ConnectingCheckout.razor`)

- **Şerit:** sayfa başlığının altında yolculuğun şeridi var (`trip-hero journey-hero`):
  - Solda "İzmir → Trabzon", aktarma yeri ve bekleme, tarih.
  - Ortada rota çizgisi.
  - Sağda kişi başı fiyat.

  Şeridin üst çizgisi ilk firmanın renginden ikincinin rengine geçer. 1200 pikselden dar ekranda çizgi şeridin altında kendi satırına iner.
- **Koltuk ve yolcu adımı:**
  - **Geniş ekran (≥ 960 piksel):** iki sütun. Solda iki koltuk haritası, sağda yolcular, altında ödeme özeti. Sütunları dikey bir çizgi ayırır (Faz 17).
  - **Haritalar:** yer varsa otobüs yatay döner (Faz 13). Sütun dar ama iki harita sığacak kadar genişse iki dikey harita yan yana durur.
  - **Telefon:** sıra yolcular → haritalar → ödemedir.
  - **Başlık hatları:** sütun başlıklarında Faz 18'in başlık hattı var; Yolcular menekşe, Koltuk seçin lagün, Ödeme yaprak rengindedir. Her haritanın başlığı ("1. ayak · Ege Yıldızı Turizm") kendi firmasının rengindedir.
  - **Yolcu satırları:** etkin yolcunun satırı hafifçe boyanır, solunda marka renginde bir çizgi olur. Her ayağın seçilen koltuğu yeşil bir çipte yazar.
  - **Ödeme özeti:** her ayak için firma, güzergâh, fiyat, kalkış ve varış saati, sonra genel toplam. Toplam değişince Faz 13'teki gibi yerine kayar. Altında tek bir "Özeti incele" düğmesi var.
- **Özet adımı:**
  - Solda "Yolcular ve koltuklar" (her yolcu bir satır, koltuklar yeşil çiplerde) ve iptal koşulları.
  - Sağda ödeme özeti, test kartı, "Düzenle" ve "₺… öde ve iki ayağı satın al".
- **Sonuç, bildirim ve uyarılar:** kart değil. Solunda durumun renginde ince bir çizgi, zemininde o rengin hafif bir tonu var: yeşil onay, sarı bekleyen, kırmızı biletsiz biten.
- **Giriş:** şerit, sütunlar ve haritalar Faz 13'teki gibi sırayla gelir.

### Aktarmalı işlem sayfası (`Pages/ConnectingPurchaseDetail.razor`)

- **Üst blok:**
  - Bloğun üst çizgisi iki firmanın renginde.
  - Satın alma zamanı ve toplam.
  - Durum cümlesi; önünde durumun renginde bir nokta.
  - Rota çizgisi, işlem numarası, iptal koşulları ve "Durumu güncelle".
- **Ayaklar:** her ayak firmasının renginde hatlı bir başlıkla ("1. ayak · Ege Yıldızı Turizm") açılır, başlığın sağında "PNR …" bağlantısı var. Altında o ayağın bileti durur, bilet henüz yoksa planı.
- Biletlerim'deki aktarmalı işlemler de aynı bileşenle çizilir.

### Biletlerim ve bilet sayfası

- **`Pages/MyBookings.razor`:**
  - "Aktarmalı işlemler" başlığının önünde küçük bir aktarmalı hat işareti var: iki parça çizgi ve ortada bir halka.
  - Aktarmalı işlemler varken "Doğrudan seferler" başlığı lagün renginde bir hatla açılır, böylece iki bölüm ayrılır.
- **`Pages/BookingDetail.razor`:**
  - **Not:** aktarmalı bir ayağın biletinde üstteki `MudAlert` yerine ince çizgili bir not var. Notta "Aktarmalı bilet" yazar; önündeki hat iki firmanın rengindedir. Altında iptal koşulu, sağında "İki ayağı göster".
  - **Kontrol satırı:** biletin aktarmalı bir işleme ait olup olmadığı, dolayısıyla iptal koşulları henüz bilinmezken görünen satır ("İptal koşulları kontrol ediliyor…") aynı dile getirildi (`booking-check`). Altındaki düğme ("Diğer işlemleri kontrol et" ya da "İptal koşullarını tekrar dene") marka renginde ve yenile simgeli.

### CSS

Bütün kurallar `src/BusTicket.Web/wwwroot/css/app.css` dosyasının sonundaki yeni "Connecting journeys (phase 19)" bölümünde. Ayrıca:

- **Dosyanın başı:** açıklamaya bir paragraf eklendi.
- **Başlık hatları:** Faz 18'in başlık hattı kuralına aktarmalı sütunların, haritaların ve ayakların başlıkları eklendi.
- **Silinenler:** `Pages/ConnectingTrips.razor.css` ve `Pages/ConnectingCheckout.razor.css` silindi.
- **`index.html`:** `BusTicket.Web.styles.css` bağlantısı kaldırıldı. Projede kapsamlı CSS kalmayınca Blazor bu dosyayı üretmiyor ve bağlantı 404 veriyordu.

Genişliğe göre düzen:

| Genişlik | Değişen |
| --- | --- |
| Çizginin kabı < 36rem | Rota çizgisi dikey bir raya döner. |
| Pencere < 1200 piksel | Arama satırında ve satın alma şeridinde çizgi kendi satırına iner; arama kutusu üç sütuna iner. |
| Pencere ≥ 960 piksel | Satın almanın iki sütunu. |
| Harita sütunu 37–44rem | İki dikey harita yan yana. |
| Harita kutusu ≥ 44rem | Otobüs yatay döner (Faz 13). |
| Pencere < 600 piksel | Arama kutusu iki sütun, arama satırının bölümleri alt alta, koltuklar ekrana sığacak kadar küçülür. |

## Uçtan uca iz: İzmir → Trabzon, yarın

1. **Arama:** yolcu `/aktarmali-seferler`'de Nereden İzmir, Nereye Trabzon ve 16.12.2026'yı seçip "Sefer ara"ya basar.
2. **İstek:** `Pages/ConnectingTrips.razor`, `BusTicketApi.SearchConnectingTripsAsync`'i çağırır (`Api/BusTicketApi.ConnectingTrips.cs`). Giden istek: `GET api/connecting-trips?originCityId=35&destinationCityId=61&date=2026-12-16&page=1&size=20`.
3. **Sunucu (bu fazda değişmedi):**
   - `ConnectingTripsController.Search`, isteği `IConnectingTripSearchService.SearchAsync`'e verir (`Application/Trips/ConnectingTripSearchService.cs`).
   - Servis iki ayaklı yolculukları veritabanından bulur.
   - Cevap `PagedResult<ConnectingJourneyDto>`. Demo verisinde iki yolculuk döner: Ankara aktarmalı (Ege Yıldızı Turizm + Karadeniz Hatları, ₺1.530) ve İstanbul aktarmalı (₺1.870).
4. **Satır:** her yolculuk bir `<article class="trip-card trip-card--journey">` olur.
   - Satırın `style`'ı `JourneyView.ToneStyle("Ege Yıldızı Turizm", "Karadeniz Hatları")` ile `--tone:var(--hue-violet);--tone-2:var(--hue-coral)` olur.
   - Solda iki `ConnectingLeg` var; rozetlerin rengi `CompanyMark`'tan gelir.
5. **Çizgi:** ortada `JourneyLine`, ayaklarını `JourneyLeg.From(ConnectingTripLegDto)` ile alır. `JourneyView.DaysAfterStart` varışın ertesi gün olduğunu bulur ve çizgi "09:00 +1" yazar.
6. **CSS:**
   - `.journey` beş sütunlu bir ızgaradır. Her `<li>`'nin `::before` öğesi çizginin kendi parçasını çizer:
     - 1. ayak `--leg-1` rengindedir: menekşenin `--line-strong` ile yarı yarıya karışımı.
     - Aktarmanın parçası yarı menekşe, yarı mercandır.
     - 2. ayak ve varış `--leg-2` rengindedir (mercan).
   - `::after` öğeleri durakları çizer: kalkış dolu menekşe nokta, varış mercan halka, aktarma mürekkep renginde kalın halka.
7. **Telefon:** 390 piksel genişlikte `.journey-box` 36rem'den dardır. `@container journey` kuralı çizgiyi solda aşağı inen bir raya çevirir; saatler ve şehirler rayın sağında alt alta durur.
8. **Satın alma:** "Koltuk seç", `/aktarmali-satin-al/{ilk sefer}/{ikinci sefer}` adresine götürür. `ConnectingCheckout.razor` iki koltuk haritasını yükler. Şerit aynı `JourneyLine`'ı bu kez `JourneyLeg.From(TripSummaryDto)` ile çizer.

## Kararlar ve nedenleri

- **Aktarma tek bir çizginin ortasındaki duraktır.**
  - Faz 17'den beri bir sefer kalkıştan varışa duraklı bir çizgi; aktarmalı yolculuk bu çizginin iki parçası.
  - Yolcu tek bakışta nerede binip nerede aktarma yapacağını ve ne kadar bekleyeceğini görür.
  - Eskiden aktarma iki yazı bloğunun arasında bir satırdı ve kolay gözden kaçıyordu.
- **Ayaklar firmalarının rengindedir.**
  - Faz 18'in 2. turu firma rengini tek seferin rota çizgisine vermişti; aynı kural burada iki kez uygulanır.
  - Çizgi rengin yarısıdır, satırlar bağırmasın diye; duraklar tam renktir.
  - İki firma aynı rengi alırsa aktarma halkası ayakları yine ayırır.
- **Renk ve "+1" hesabı C#'ta yapılır (`JourneyView`).** Böylece web testleriyle denetlenebilir. Razor'da yalnızca işaretleme var; bu sayfalarda iş kuralı yok, hepsi görünüm.
- **Satın almada haritalar solda.**
  - Bu kullanıcının seçimiydi. Koltuk seçmek sayfanın asıl işi ve iki harita en çok yeri ister.
  - Yolcular ve ödeme sağda tek sütundur, tek seferli ödeme sayfasındaki gibi (Faz 13).
  - Telefonda sıra yolcular → haritalar → ödemedir, çünkü sayfa önce yolcuyu seçmeyi, sonra koltuk seçmeyi ister.
- **Kapsamlı CSS kaldırıldı.**
  - İstek bunu söylüyordu.
  - Sitenin geri kalanı tek bir `app.css` kullanır. Kapsamlı dosyalar Faz 13, 17 ve 18'in sınıflarına ancak `::deep` ile ulaşabiliyordu.
  - Kapsamlı dosya kalmayınca `BusTicket.Web.styles.css` üretilmiyor, bağlantısı da kaldırıldı.
- **Tarayıcı betiklerinin dayandığı adlar korundu.** `tests/BusTicket.Web.Tests/b4-browser.cjs` ve `b4-logout-browser.cjs` şu adlara dayanır; hepsi aynı kaldı:
  - Sınıflar ve öğeler: `.checkout`, `.person`, `.bus[role=group]`, `section[aria-label="Aktarmalı satın alma"]`.
  - Alan etiketleri: "1. yolcu ad soyad", "Test kartı", "Yolcu sayısı".
  - Düğme adları: "Özeti incele", "Koltukları yenile", "öde ve iki ayağı satın al".
  - Özet satırının tek satırlık metni: "Ad · Cinsiyet · 1. ayak koltuk 15 · 2. ayak koltuk 16".

  "Koltukları yenile" artık simgeli bir düğme ama erişilebilir adı aynı.
- **Durumlar kartla değil, sol çizgi ve hafif zeminle gösterilir.** Faz 17'nin kartsız düzenine uyar. Renk yalnızca durumu söyler. Yazılar, bağlantılar ve düğmeler sitenin geri kalanıyla aynıdır.
- **Hareket için yeni bir şey eklenmedi.**
  - Şerit, sütunlar, haritalar ve işlem sayfasının blokları Faz 13'ün `page-in` hareketiyle gelir.
  - "Hareketi azalt" ayarı açıksa mevcut blok `page-in`'i bir solmaya çevirir. Bu, yeni kullanımlar için de geçerli.

## Testler

`tests/BusTicket.Web.Tests/JourneyViewTests.cs` yeni. İçinde 10 test var, `InlineData` satırlarıyla 20 durum. Denetledikleri:

- **Renkler:**
  - İlk ayak ilk firmanın, ikinci ayak ikinci firmanın rengini alır.
  - Bir firma aktarmalı yolculukta da kendi seferlerindeki renktedir (`CompanyMark.Colour` ile aynı).
  - Aynı firmanın iki ayağı aynı rengi paylaşır.
- **"+1":** kalkış günündeki bir saate "+" yazılmaz, günler Türkiye saatine göre sayılır.
- **Ayaklar:** arama sonucundan ve koltuk haritasının seferinden kurulan ayak firmayı, şehirleri ve saatleri korur.
- **Durum renkleri:**
  - İki rezervasyonu onaylı satın alma yeşildir.
  - Durumu onaylı görünse de iki bileti olmayan satın alma hâlâ açıktır (sarı).
  - Açık satın almalar sarı, biletsiz bitenler kırmızıdır.

Sonuç:

- `dotnet build BusTicket.slnx` uyarısız.
- `dotnet test --solution BusTicket.slnx` yeşil: 1176 test, bunların 511'i web testi.

Tarayıcı kontrolleri:

- **Ortam:** Debug derlemesi, her açılışta yeniden kurulan geçici demo veritabanıyla. Genişlikler 1366, 1024, 390 ve 360 piksel; sabah ve gece teması.
- **Arama:** İzmir → Trabzon, 16 Aralık 2026 (yarın). İki yolculuk listelendi.
- **Satın alma:** geçici veritabanında açılan bir yolcu hesabıyla, "Başarılı ödeme" test kartıyla bir aktarmalı satın alma yapıldı.
- **Bakılan sayfalar:**
  - aramanın satırları,
  - satın almanın iki adımı,
  - oturumda saklanan sonucun gösterildiği satın alma sayfası,
  - işlem sayfası,
  - Biletlerim,
  - ayaklardan birinin bilet sayfası.
- **Taşma:** sayfanın kaydırılabilir genişliği pencereninkine eşit (390'a 390, 360'a 360). İki otobüs de kutusuna sığıyor.
- **Konsol:** bu sayfalardan hata gelmedi.
- **Bulunan ve düzeltilen hata:** çizginin parçalarını çizen ortak kural (`.journey > li::before`) ayağa ve uç duraklara özel kurallardan daha seçiciydi. Bu yüzden:
  - ikinci ayak da menekşe kalıyordu;
  - telefonda çizgi uç durakların dışına taşıyordu.

  Özel kurallar listeyi de adlandıracak biçimde yazıldı (`.journey > .journey__leg--second::before`), sorun giderildi.

## Varsayımlar

- **Arama satırındaki düğme "Koltuk seç" oldu.** Eskisi "İki ayağı birlikte satın al" idi. Düğme satın almıyor, koltuk seçimine götürüyor. Tek seferli arama satırları da "Koltuk seç" der.
- **Satışta olmayan yolculukta pasif bir "Satışta değil" düğmesi var.** Arkadaşın cümlesi altında kaldı. Satırların hizası bozulmasın diye düğmenin yeri boş bırakılmadı.
- **Tek bir "Özeti incele" düğmesi kaldı.** Eskiden haritaların üstünde ve altında iki tane vardı. Şimdi ödeme özetinin altında bir tane var; telefonda haritalardan sonra gelir.
- **"Koltukları yenile" haritaların başlığında bir simge düğme oldu.** Erişilebilir adı aynı.
- **Sonuç sayfaları için `MudPagination` kullanıldı.** Eskiden elle yazılmış "Önceki" ve "Sonraki" düğmeleri vardı. Tek seferli arama da aynı denetimi kullanıyor; davranış aynı.
- **Özet adımının düzeni benim seçimim.** Yolcular ve iptal koşulları solda, ödeme sağda.
- **İşlem sayfasında bloğun üst çizgisi firmaların rengindedir.** Durum yalnızca cümlenin önündeki noktayla renklenir. Çizgi hem firmayı hem durumu söylemeye kalkmasın diye.
- **Biletlerim'deki "Aktarmalı işlemler" işareti lagünden güle geçer.** Başlık tek bir işleme ait değil, iki firma rengi yok. "Doğrudan seferler" başlığına da lagün hattı verildi.
- **Yeni arayüz metinleri:**
  - Aramada: "Koltuk seç", "Satışta değil", "kişi başı", "N yolculuk · son varış saatine göre sıralı", "Kalkış ve varış ilini, ilk kalkış tarihini seçip Sefer ara'ya basın."
  - Satın almada: "Yolcular", "Koltuk seçin", "Ödeme", "Yolcular ve koltuklar", "· 1. ayak koltuk …".
  - Bilet sayfasında: "Aktarmalı bilet".
  - Sayfa altyazıları: "Tek ödeme · İki ayrı PNR · Saatler Türkiye saatidir." ve "İki ayrı PNR, tek ödeme · Saatler Türkiye saatidir."
  - Değişen cümle: "Ödeme sonucu doğrulanamadı. Aynı işlem üzerinden devam edin." uyarısı bir başlık ve bir açıklama satırına bölündü.

## Bilinen eksikler ve notlar

- **Telefonda satın alma sayfası uzun.** İki harita alt alta duruyor; haritalar arasında sekme gibi bir geçiş yok.
- **Arama sayfası adres çubuğundaki sorguyu okumuyor.** `?originCityId=…` ile açılınca kutu boş geliyor. Bu bir davranış değişikliği olacağından bu fazda dokunulmadı.
- **İki firma aynı rengi alabilir.** Firma renkleri altı renkten seçiliyor (Faz 18, 2. tur). O zaman iki ayak aynı renkte görünür; aktarma halkası onları yine ayırır.
- **Firma ve yönetim panellerine dokunulmadı.** İstek yolcunun gördüğü aktarmalı sayfalarla sınırlıydı.
- **Çalıştırma ayarları:** tarayıcı kontrolleri `.claude/launch.json`'daki mevcut `api-seed` ve `web-http` ayarlarıyla yapıldı. Bu oturum o dosyaya yeni ayar ekleyemedi.
