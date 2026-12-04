# Faz 9 — Görsel yenileme

Bu faz PLAN.md'de yoktu. Plandaki sekiz faz bittikten sonra istendi: her ekranın "çarpıcı, hareketli ve animasyonlu" bir arayüzle yeniden düzenlenmesi.

- Yalnızca Web projesi (`src/BusTicket.Web`) değişti. API, Domain, Application ve sözleşmeler (`Contracts`) aynı kaldı.
- İş kuralı eklenmedi, çıkarılmadı. İstemcideki kontroller hâlâ yalnızca kullanıcı kolaylığıdır, sunucu her isteği yine doğrular.
- PLAN.md'ye dokunulmadı.

## Faz başında alınan kararlar

Üç karar soruldu:

1. **Görünüm?** Seçilen: **Gece yolculuğu.**
   - Koyu lacivert gökyüzü, yavaşça kayan amber ve mor ışık (aurora), cam görünümlü kartlar, amber vurgular.
   - Ana sayfada şehir silüetinin önünde yolda giden bir otobüs.
   - Satın almadan sonra kenarı delikli, koçanlı bir bilet.
2. **Ne kadar hareket?** Seçilen: **Sahnede şov, panelde hız.**
   - Gösteri, kullanıcının nadiren ve heyecanla gördüğü ekranlarda: ana sayfa, arama sonuçları, koltuk haritası, giriş ve satın alma sonrası bilet.
   - Firma ve platform panelleri günde onlarca kez açılır. Orada girişler 260 ms'yi geçmez, düğmeler yalnızca basılınca hafifçe küçülür.
   - Neden: Bir animasyon ne kadar sık görülüyorsa o kadar kısa olmalıdır. Sık kullanılan ekranda uzun animasyon kullanıcıyı bekletir.
3. **Süreç?** Seçilen: **Faz 9 olarak.** Rapor bu dosya, CLAUDE.md'deki faz listesine eklendi, sonunda `phase-9` etiketi.

## Ne yapıldı

**Tema ve temel**

- `Layout/MainLayout.razor`:
  - Koyu MudBlazor paleti (`PaletteDark`): amber birincil renk (#FFB547), turkuaz ikincil, mor üçüncül, lacivert arka plan.
  - Başlıklar için ayrı yazı tipi ailesi, düğmelerde büyük harf yok, varsayılan köşe yarıçapı 12 px.
  - Sayfanın arkasında sabit bir "gece gökyüzü": iki aurora katmanı ve iki yıldız katmanı.
  - Cam üst çubuk ve otobüs simgeli marka.
  - Panel adresleri (`/firma/...`, `/yonetim/...`) `page-shell--panel` sınıfını alır, kısa girişi bu sınıf seçer.
- `wwwroot/css/app.css` baştan yazıldı. Bölümler:
  - renk, kavis ve süre değişkenleri (`--ease-out`, `--ease-in-out`, `--ease-spring`),
  - MudBlazor yüzeylerinin cam görünümü (kart, açılır liste, pencere, tablo, giriş alanı, düğme),
  - sayfa girişleri,
  - ortak parçalar (durum etiketi, firma rozeti, güzergâh çizgisi, doluluk çubuğu, iskelet yükleme),
  - sayfaların kendi stilleri,
  - hover kuralları, dar ekran kuralları, "hareketi azalt" kuralları.
- `wwwroot/index.html`: `color-scheme: dark`, `theme-color` ve `js/fx.js`.
- `wwwroot/js/fx.js` (yeni, 78 satır):
  - `data-spotlight` taşıyan kartlarda imleci izleyen ışık.
  - `data-tilt` taşıyan bilette, fareye doğru en çok 4 derece eğilme. Eğilme bir yay hesabıyla yumuşatılır, imlece anında yapışmaz.
  - Yalnızca fareli cihazlarda çalışır. "Hareketi azalt" açıksa eğilme hiç yapılmaz.

**Yeni bileşenler** (`Components/`)

- `HeroScene`: ana sayfa sahnesi, tamamı satır içi SVG.
  - Uzak ve yakın iki şehir silüeti farklı hızlarda akar. Binalar ve yanan pencereler sabit tohumlu rastgele sayılarla üretilir, her çizimde aynıdır.
  - Sokak lambaları, kesik şeritli yol.
  - Farı yanan, tekerlekleri dönen özgün bir otobüs çizimi.
- `RouteLine`: kalkış ve varış saati ile şehirleri. Aralarında kesik çizgili bir yol ve yol boyunca ilerleyen küçük bir otobüs, altında süre. Ertesi gün varan seferde varış saatine "+1" eklenir.
- `CompanyTag`: firma rozeti (iki harf, firmaya özgü renk) ve altında bir satır bilgi.
- `Confetti`: satın almadan sonra düşen 42 parça. Konumlar sabit tohumla üretilir.
- `AuthShell`: giriş, kayıt ve parola sayfalarının ortak çerçevesi. Solda uçuşan bilet çizimleri ve bir slogan, sağda form kartı.
- `Ui/CompanyMark`: rozet harfleri (`Initials`) ve rengi (`Hue`).
  - Değerler firma adından türetilir. Hiçbir şey saklanmaz, veri modeli değişmez.
  - Renk FNV-1a özetinden gelir. `string.GetHashCode()` her süreçte farklı sonuç verdiği için kullanılmadı.
- `Ui/Display.DaysLater`: kalkış ve varış arasındaki takvim günü farkı, Türkiye saatine göre. Önceden arama sayfasında, bu fazda `RouteLine` içindeydi. Test edilebilmesi için `Display`'e taşındı.

**Sayfalar**

- **Ana sayfa** (`Home`):
  - Kelime kelime beliren başlık, doğan ay, `HeroScene`.
  - Arama kutusunun çevresinde dönen ışık halkası.
  - Üç özellik kartı.
- **Arama sonuçları** (`Search`):
  - Başlıkta kendini çizen bir okla güzergâh.
  - Sırayla yükselen sefer kartları. Her kartta firma rozeti, `RouteLine`, dolarak gelen boş koltuk çubuğu ve fiyat.
  - Yükleme sırasında iskelet kartlar.
- **Sefer** (`Trip`, `SeatMap`):
  - Üstte büyük güzergâh ve fiyat.
  - Koltuklar sıra sıra belirir. Seçilen koltuk amber parlar ve kısa bir sıçrama yapar.
  - Yolcu kartları aşağıdan gelir. Ödeme seçenekleri tam genişlikte kutulardır.
  - Toplam tutar her değişimde yeniden görünür.
- **Bilet** (`BookingDetail`):
  - Tablo yerine kâğıt bilet: kenarı delikli, sağında PNR'li koçan.
  - Altında yolcu kartları ("pass"): koltuk, ad, cinsiyet, fiyat, durum, iade metni, PDF ve İptal et düğmeleri.
  - Satın almadan gelince (`?yeni=1`) konfeti düşer, bilet basılır gibi açılır, koçana "ONAYLANDI" damgası vurulur. Ayrıntılı zamanlama aşağıdaki izde.
- **Biletlerim** (`MyBookings`): her rezervasyon küçük bir bilettir. Tamamlanmayan işlemler tablosu yerinde kaldı.
- **Giriş, kayıt, parola**: `AuthShell` içinde. Hata uyarısı kısa bir sarsıntıyla gelir.
- **404** (`NotFound`): yolda yönünü arayan bir otobüs ve "Bu durak haritada yok." metni.
- **Paneller**:
  - `PanelNav` cam bir sekme çubuğu oldu. Seçili sekmenin arkasında ışıklı bir hap vardır.
  - Panel sayfalarının işaretlemesi değişmedi. Görünüm ortak CSS'ten gelir: cam tablolar, satırların hızlı girişi, pencere ve açılır liste animasyonları.

**Tarayıcı doğrulaması sırasında düzeltilenler**

- Damga durum etiketinin üstüne biniyordu. Koçanın içine, satın alma tarihinin altına taşındı.
- Alt bilgi satırı, bilet basılmadan görünüyordu. Artık bilet basıldıktan sonra yükselir.
- Ekranın altında yeşilimsi bir şerit görünüyordu. Kaynağı turkuaz aurora katmanının kenarıydı, katman kaldırıldı.
  - Kalan iki aurora katmanının ışığı kenara doğru kademeli azalır. Doğrusal geçişte kenar koyu zeminde çizgi gibi görünüyordu.
- Tablo satırları yükselirken tabloda bir anlık dikey kaydırma çubuğu beliriyordu. Tablo kabında dikey taşma gizlendi, yatay kaydırma sürüyor.
- Telefonda ay, ana sayfa etiketinin üstüne biniyordu. Etiket artık aydan önce alt satıra geçer.
- Biletlerim'de koçan, telefonda uzun koltuk listesiyle taşabilirdi. Artık alt satıra geçer.
- Uzun firma adları "…" ile kesiliyordu ("Karadeniz Hatl…"). Artık alt satıra geçer.

**Belgeler**

- `README.md`: faz listesi, arayüz sayfaları altında görünüm notu.
- `docs/architecture.md`: Web istemcisi bölümüne "Görünüm ve hareket" maddesi.
- `docs/demo.md`:
  - Tablodan karta geçen bilet sayfasına göre adımlar güncellendi ("satırında" → "kartında", "İade sütunu" → "İade: …").
  - Seçili koltuğun rengi güncellendi.
  - Yeni "19. Görünüm ve hareket" bölümü eklendi.
- `docs/known-issues.md`: üç yeni madde (aşağıda).

## Uçtan uca iz: satın almadan basılan bilete

1. **Satın al:** `Pages/Trip.razor` → `BuyAsync`.
   - `SeatSelection.Problems()` eksikleri denetler.
   - `PurchaseAttempt.KeyFor` Idempotency-Key üretir.
   - `BusTicketApi.PurchaseAsync` → `POST api/bookings` (`Idempotency-Key` başlığıyla).
2. **Sunucu:** Faz 4'ten beri aynıdır. `BookingsController` → `BookingService` → domain (`Booking`, `Trip` koltuk kuralları) → SQLite → `201` ve `BookingDto`.
3. **Yönlendirme:** `Navigation.NavigateTo("biletlerim/{pnr}?yeni=1")`. Bu parametre Faz 5'ten beri başarı mesajını gösteriyordu. Bu fazda kutlamayı da tetikler.
4. **Bilet sayfası:** `Pages/BookingDetail.razor` → `OnParametersSetAsync` → `LoadAsync`.
   - `BusTicketApi.GetBookingAsync` → `GET api/bookings/{pnr}`.
   - Başkasının PNR'si sunucudan `404` döner.
5. **Çizim:** `IsNew` (`yeni=1`) doğruysa şunlar çizilir:
   - `<Confetti />` ve `.success-banner` (`role="status"`, ekran okuyucu başarıyı duyurur),
   - `article.ticket.ticket--new` (`data-tilt`),
   - koçanda `.stamp` (`aria-hidden`).
6. **Zaman çizelgesi** (`app.css`, sayfa açıldığı andan itibaren):
   - 0 ms: başarı şeridi yükselir (`rise`, 600 ms). 200 ms'de onay simgesi yaylanarak belirir (`pop`).
   - 0 ms: konfeti parçaları kendi gecikmeleriyle düşer (`confetti`, 1700 ms).
   - 150 ms: bilet basılır (`print`, 1200 ms, `ease-in-out`). `clip-path: inset(0 0 100% 0)` yukarıdan aşağı açılır, bilet 28 px yukarıdan yerine iner.
   - 300 ms: yolcu kartları 60 ms arayla gelir (`card-in`).
   - 1100 ms: alt bilgi yükselir (`rise`).
   - 1250 ms: damga iki buçuk kat büyükten yerine vurulur (`stamp`, 520 ms, yaylı kavis).
   - Sonra: fare biletin üzerindeyken `js/fx.js` bileti imlece doğru eğer.
7. **Hareketi azalt:** Konfeti çizilmez, damga animasyonsuz görünür. Bilet ve kartlar yalnızca solarak gelir, eğilme yapılmaz.

Hiçbir adım veri ya da kural değiştirmez. Animasyon tamamen CSS'tedir, sayfa mantığı Faz 6'daki ile aynıdır.

## Kararlar ve nedenleri

- **Yalnızca `transform` ve `opacity` canlandırılır.** Bu ikisi yerleşimi yeniden hesaplatmaz ve tarayıcının birleştirici katmanında akar. Genişlik, yükseklik ya da kenar boşluğu canlandırılmadı. Tek istisna biletin basılması: `clip-path` da birleştirici katmanda çalışır.
- **Kavisler.**
  - Girişler güçlü bir `ease-out` kullanır: hareket hemen başlar, arayüz kullanıcıyı "duymuş" görünür.
  - Ekranda yer değiştiren şeyler `ease-in-out`, sürekli akanlar (yol, silüet) `linear` kullanır.
  - Arayüzde `ease-in` hiç yok, çünkü yavaş başlar ve gecikmiş hissettirir.
- **Süreler.** Düğme basma 160 ms, açılır liste 160 ms, pencere 240 ms, panel girişi 260 ms. Gösteri ekranlarındaki uzun hareketler yalnızca bir kez oynar ya da arka planda akar, kullanıcının işini bekletmez.
- **Girişler `backwards` dolgu kipiyle.** Animasyon bitince öğe kendi stiline döner. Böylece hover ve basma efektlerinin `transform`'u girişle çakışmaz.
- **Hover yalnızca fareli cihazlarda.** `@media (hover: hover) and (pointer: fine)` içinde. Dokunmatik ekranda yapışık kalan hover görünümü olmaz.
- **Kartlarda `backdrop-filter` yok.** Arka plan sürekli hareket ettiği için her kartta bulanıklık her karede yeniden hesaplanırdı. Cam görünümü kartlarda yarı saydam degrade ve ince kenarla verildi. Bulanıklık yalnızca az sayıdaki üst katmanda var: üst çubuk, panel sekmeleri, açılır liste, pencere, bildirim.
- **CSP gevşetilmedi.**
  - `font-src` web fontuna izin vermediği için sistem fontları kullanıldı (Segoe UI Variable Display/Text).
  - Satır içi betik yok. Efektler ayrı bir dosyada (`js/fx.js`), `script-src 'self'` kuralına uyar.
  - SVG çizimleri satır içi işaretlemedir, sokak lambası deseni `data:` adresidir (`img-src data:` zaten açıktı).
- **Stil değerlerinde değişmez kültür.** Uygulamanın kültürü `tr-TR`. `0.5` gibi bir sayı stil özniteliğine "0,5" olarak yazılır ve tarayıcı kuralı yok sayar. Konfetideki ve doluluk çubuğundaki ondalıklar `CultureInfo.InvariantCulture` ile yazılır. SVG koordinatları tamsayıdır.
- **Sabit tohumlu rastgelelik.** Silüet ve konfeti her yeniden çizimde aynı çıkar. Blazor bileşeni yeniden çizdiğinde binalar yer değiştirmez.
- **Süslemeler ekran okuyucudan gizli.** Çizimler, damga ve konfeti `aria-hidden`. Bilgi taşıyan her şey (başarı mesajı, durum, PNR, düğme adları) metin olarak kalır. Bilet sayfasının başlığı PNR'dir (`h1`), yolcu kartlarının üstünde gizli bir "Biletler" başlığı vardır.
- **Hareketi azalt.** İşletim sistemi ayarı açıksa sonsuz süren süs animasyonları durur (gökyüzü, sahne, ay, ışık halkası, yol üzerindeki otobüs, damga), konfeti hiç çizilmez. Giriş animasyonları aynı adla yalnızca solma olarak yeniden tanımlanır. Böylece her bileşen için ayrı kural yazmak gerekmez.

## Eklenen paketler

Yok. Animasyon kütüphanesi, ikon paketi ya da web fontu eklenmedi.

## Testler

Blazor bileşenleri için otomatik test kapsam dışıdır (PLAN §11). Bileşenlerden çıkarılan mantık için `tests/BusTicket.Web.Tests/CompanyMarkTests.cs` eklendi (17 test):

- `CompanyMarkTests`:
  - İki kelimeli ve üç kelimeli adlar, fazla boşluklar, tek kelime, tek harf, boş ad ("?").
  - Türkçe büyük harf: "ilk kervan" → "İK", "ışık" → "IŞ".
  - Renk açısı 0–359 aralığında ve kararlı.
  - FNV-1a'nın bilinen değerleri: boş ad 61, "a" 340.
  - Demo firmalarından ikisinin rengi farklı.
- `DaysLaterTests`:
  - Aynı gün varan sefer 0.
  - Gece sefer 1 (23:00 → 04:30).
  - Gün Türkiye saatine göre sayılır, UTC'ye göre değil. Aynı UTC gününde ama Türkiye'de ertesi gün → 1. Farklı UTC günlerinde ama Türkiye'de aynı gün → 0.

Toplam: **706 test** (Faz 8: 689), hepsi yeşil. Derleme uyarısız.

**Tarayıcıda doğrulama** (`http` profili, demo verisi):

- **1440×900:**
  - Ana sayfa, arama sonuçları, sefer ve koltuk seçimi.
  - Giriş (yanlış parolada hata uyarısı), satın alma ve basılan bilet (konfeti, damga, yolcu kartları), Biletlerim.
  - Firma paneli: seferler, yeni sefer, toplu sefer, açılır liste, sefer iptal penceresi (vazgeçildi), otobüsler, otobüs tipleri ve koltuk düzeni editörü, işlem kayıtları.
  - Platform paneli: firmalar, firma ayrıntısı.
  - 404 sayfası.
- **375×812 (telefon):** Aynı sayfaların hepsinde sayfa genişliği 375 pikselde kaldı (`document.documentElement.scrollWidth`), yana kayma yok. Biletlerim, bilet ayrıntısı, arama sonuçları, sefer sayfası ve kart görünümlü tablolar ayrıca görsel olarak kontrol edildi.
- **Konsol:** Uygulamadan hata yok. Görülen `401` ve `409`, testteki yanlış parola ve önceki denemelerden.

## Varsayımlar

- **Yalnızca koyu tema.** Açık tema ya da tema düğmesi yok. "Gece yolculuğu" seçimi bütün uygulamanın görünümü olarak yorumlandı.
- **Sistem fontları.** CSP değiştirilmeden web fontu kullanılamadığı için Windows 11'in Segoe UI Variable ailesi seçildi.
- **Metinler.** Ana sayfa etiketi ("81 il · canlı koltuk haritası · PDF bilet"), özellik kartları, giriş sayfası sloganları ve 404 metni bu fazda yazıldı. İş kuralı ya da hata metni değişmedi.
- **Çizimler özgündür ve süs amaçlıdır.** Otobüs, silüet ve bilet çizimleri bu proje için yazılmış SVG ve CSS'tir. Dışarıdan görsel alınmadı.
- **Panel adresi.** Kısa giriş, adresin `firma` ya da `yonetim` ile başlamasına göre seçilir. Yeni bir panel adresi eklenirse `MainLayout.ShellClass` güncellenmelidir.
- **Firma rengi addan türetilir.** Firma adı değişirse rozetin rengi de değişir. Kalıcı bir renk istenirse veri modeline alan eklemek gerekir, bu faz veri modeline dokunmadı.
- **Kutlama yalnızca bir kez.** Konfeti ve damga, mevcut `?yeni=1` parametresine bağlandı. Sayfa yenilenirse yeniden oynar, Biletlerim'den açılınca oynamaz.

## Bilinen eksikler ve notlar

- **"Hareketi azalt" tarayıcıda denenmedi.** Doğrulama yapılan tarayıcı paneli bu ayarı taklit edemiyor. Kurallar kodda tek bir blokta (`app.css` sonu). Elle denemek için `docs/demo.md` 19. bölüm.
- **Onay pencerelerinin düğme rengi.** Silme ve iptal onayları MudBlazor'un hazır mesaj kutusudur. Onay düğmesi tehlikeli işlemde de amber renktedir. Özel bir onay bileşeniyle kırmızı yapılabilir.
- **Başka sistemlerde font.** Segoe UI Variable olmayan sistemde benzer bir sans-serif font kullanılır, başlıkların görünümü biraz değişir.
- **Sürekli animasyon.** Ana sayfadaki sahne ve gökyüzü sayfa açıkken akmaya devam eder. Yalnızca `transform` kullandıkları için yükleri düşüktür, ama çok zayıf cihazlarda pil tüketir. "Hareketi azalt" bunları durdurur.
- **Blazor bileşen testleri yok.** PLAN §11 gereği. Görsel davranış `docs/demo.md` ile elle denenir.
