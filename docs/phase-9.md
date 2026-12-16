# Faz 9 — Görsel yenileme

Bu faz PLAN.md'de yoktu. Plandaki sekiz faz bittikten sonra istendi ve üç turda yapıldı. 3. tur Faz 10'dan sonra geldi, en sondaki "3. tur" bölümünde anlatılır. 3. turda renkler de değişti: aşağıdaki bölümlerdeki mavi ve turuncu yerine artık sabahta lagün mavisi ve pembe, gecede lila ve altın kullanılır.

- Yalnızca Web projesi (`src/BusTicket.Web`), Web testleri ve belgeler değişti. API, Domain, Application ve sözleşmeler (`Contracts`) aynı kaldı.
- İş kuralı eklenmedi, çıkarılmadı. İstemcideki kontroller hâlâ yalnızca kullanıcı kolaylığıdır, sunucu her isteği yine doğrular.
- PLAN.md'ye dokunulmadı.

## Turlar

**1. tur: "Gece yolculuğu"** (commit'ler `f1dec3a`…`2086175`)

- İstek: her ekranın "çarpıcı, hareketli ve animasyonlu" bir arayüzle yeniden düzenlenmesi.
- Seçilenler:
  - koyu lacivert gökyüzü, cam kartlar ve amber vurgular,
  - ana sayfada SVG şehir silüetinin önünde giden bir otobüs,
  - satın almadan sonra konfeti, basılan bilet ve "ONAYLANDI" damgası.

**2. tur: aydınlık, gerçek bir ürün gibi** (aşağıdaki bölümlerin anlattığı durum; hero'su 3. turda değişti)

- İstek: "Aydınlık modda olsun ve daha gerçekçi bir tasarım yaklaşımı ile düzenle." Ardından: "güzel bir hero ile karşılansın."
- Sorulan kararlar ve seçilenler:
  1. **Yön:** Gerçek ürün gibi. Bilet satış sitelerinin sade düzeni: beyaz yüzeyler, net hiyerarşi, tek bir ana eylem rengi.
  2. **Hareket:** Az ve işlevsel. Hareket yalnızca bir şeyi anlatıyorsa var: basılan düğme, açılan menü, seçilen koltuk, ödemenin alındığı.
  3. **Tema:** Aydınlık + karanlık seçici. Varsayılan aydınlık, üst çubuktaki düğmeyle karanlığa geçilir, seçim tarayıcıda saklanır.
  4. **Hero:** Gerçek fotoğraf. Önerilen üç fotoğraf arasından "Yeşil kırsal yol" seçildi (fotoğrafçı thecurlyone, Unsplash Lisansı).
  5. **Süreç:** Faz 9 güncellenir: bu rapor yeniden yazılır, `phase-9` etiketi yeni commit'e taşınır.
- Aynı istekteki ikinci madde, kalkış ve varıştan sonra seferi olan tarihlerin gösterilmesi, ayrı bir faz olarak ele alınır (Faz 10).

**1. turdan kalanlar:** `CompanyTag` ve `Ui/CompanyMark` (firma rozeti, adından türetilen harf ve renk), `RouteLine` (saatler, şehirler, süre ve ertesi gün varışta "+1"), `Ui/Display.DaysLater`, bilet sayfasının kâğıt bilet ve yolcu kartı düzeni, Biletlerim'deki küçük biletler, `AuthShell` (yeniden yazıldı), panel sekme çubuğu. Bunların testleri (`CompanyMarkTests`, `DaysLaterTests`) değişmeden geçiyor.

**1. turdan kaldırılanlar:**
- Bileşenler: `HeroScene` (silüet ve otobüs), `Confetti`.
- Betik: `wwwroot/js/fx.js` (imleci izleyen ışık, biletin eğilmesi).
- Efektler: gece gökyüzü ve aurora katmanları, cam yüzeyler, ışık halkası, sıra sıra beliren koltuklar, yolda ilerleyen otobüs, damga.

## Ne yapıldı

**Tema**

- `wwwroot/css/app.css` yeniden yazıldı.
  - Bütün renkler `:root` içindeki değişkenlerden okunur: yüzeyler (`--bg`, `--surface`…), yazı (`--ink`, `--ink-2`, `--ink-3`), çizgiler, marka (`--brand`…), turuncu vurgu, hero, durum renkleri (`--ok`, `--warn`, `--bad`), koltuk renkleri ve gölgeler.
  - Karanlık tema yalnızca bu değişkenleri `html[data-theme="dark"]` altında yeniden tanımlar. Kurallar iki temada aynıdır.
  - Bölümler: temel, açılış ekranı, üst çubuk, MudBlazor yüzeyleri, sayfa girişi, ortak parçalar, ana sayfa, arama sonuçları, sefer sayfası, biletler, giriş sayfaları, paneller, hover, dar ekran, "hareketi azalt".
- `Layout/MainLayout.razor`:
  - İki MudBlazor paleti: `PaletteLight` ve `PaletteDark`. Değerler CSS değişkenleriyle aynıdır.
  - Üst çubukta tema düğmesi. Simgesi güneş ya da ay, erişilebilir adı "Karanlık temaya geç" ya da "Aydınlık temaya geç".
  - Gece gökyüzü katmanları kaldırıldı. Üst çubuk beyaz, ince alt çizgili.
- `wwwroot/js/theme.js` (yeni): kayıtlı temayı okur, `html[data-theme]`, `color-scheme` ve `theme-color` değerlerini ilk boyamadan önce ayarlar. `window.busTicketTheme.get/set` ile Blazor'a açılır.
- `Ui/ThemePreference.cs` (yeni):
  - `ThemeMode` (Light, Dark),
  - `ThemeModes`: saklanan değeri okuma ve yazma, diğer tema, düğmenin adı,
  - `IThemeStore` ve tarayıcıdaki uygulaması `BrowserThemeStore`.
- `wwwroot/index.html`: varsayılan `color-scheme: light`, `theme-color: #ffffff`, `<head>` içinde `js/theme.js`. `fx.js` kaldırıldı.
- `Program.cs`: `IThemeStore` kaydı.

**Hero** (`Pages/Home.razor`)

- Tam genişlikte bir kart. Arka planda fotoğraf: yeşil tepeler arasında kıvrılan yolda bir otobüs.
- Solda başlık ("Otobüs biletinizi koltuğunu görerek alın") ve kısa açıklama, altta arama kutusu ve üç madde.
- Fotoğrafın üstünde soldan ve alttan koyulaşan iki degrade var. Beyaz yazı fotoğrafın açık yerlerine denk gelse de okunur.
- Fotoğraf iki boyutta yerel dosyadır: `wwwroot/img/hero-1200.jpg` (1200×675, ~265 KB) ve `hero-2400.jpg` (2400×1351, ~984 KB). Tarayıcı `srcset` ile ekrana uyanı seçer.
- Telefonda fotoğraf üstte 260 piksellik bir şerittir ve hero rengine doğru solar. Arama kutusu düz renk zeminde durur, otobüs görünür kalır.
- Sağ altta küçük bir kaynak notu: "Fotoğraf: thecurlyone / Unsplash".
- Altında "Nasıl çalışır?" bölümü: arama, koltuk seçimi, bilet. İkinci adımdaki koltuk sınırı `ContractLimits.MaxPassengersPerBooking` değerinden gelir.

**Sayfalar ve bileşenler**

- **Arama kutusu** (`SearchForm`): "Sefer ara" düğmesi turuncu.
- **Arama sonuçları** (`Search`):
  - Başlıkta "Kalkış → Varış" ve tarih.
  - Sefer kartında firma rozeti, `RouteLine`, doluluk çubuğu ve fiyat.
  - Boş koltuk metni `Display.SeatsLeft`'ten gelir: "12 boş koltuk", çeyrek ya da daha azı kaldıysa "Son 3 koltuk" (turuncu), hiç yoksa "Boş koltuk yok".
  - "Koltuk seç" turuncu.
- **Sefer** (`Trip`, `SeatMap`):
  - Otobüs planının üstünde direksiyon simidi ve "Ön" yönü (`BusFront`, yeni, SVG).
  - Koltuk renkleri Türkiye'deki bilet sitelerindeki alışkanlığa göre:
    - seçili koltuk yeşil,
    - dolu kadın koltuğu pembe, dolu erkek koltuğu mavi,
    - yalnızca kadına ya da yalnızca erkeğe açık boş koltuk kesikli çerçeveli.
  - "Satın al" turuncu.
- **Bilet** (`BookingDetail`):
  - Satın almadan gelince (`?yeni=1`) üstte yeşil bir şerit: "Ödemeniz alındı, biletiniz oluşturuldu." Onay simgesi bir kez belirir.
  - Kâğıt bilet ve yolcu kartları 1. turdaki gibi kaldı. Konfeti, basılma animasyonu, damga ve eğilme kaldırıldı.
- **Biletlerim** (`MyBookings`): başlık ve açıklama, küçük biletler. Boş listede turuncu "Sefer ara".
- **Giriş, kayıt, parola** (`AuthShell`):
  - Solda başlık ("Giriş yapın", "Üye olun"), açıklama ve form kartı.
  - Geniş ekranda sağda lacivert bir panel: slogan ve hesabın sağladığı üç şey (koltuk haritası, anında PNR, PDF bilet ve iptal).
  - Parola sayfasında yalnızca form var (`ShowBenefits="false"`).
- **404** (`NotFound`): konum simgesi, "Hata 404", "Bu durak haritada yok." ve ana sayfa düğmesi.
- **Paneller:** İşaretleme değişmedi. Sekme çubuğunda seçili sekme açık mavi zeminlidir. Sekme çubuğu kaydırınca üst çubuğun altında sabit kalır.
- `RouteLine`: yolda ilerleyen otobüs kaldırıldı, süre çizginin ortasında bir hap içinde.
- `Ui/Display`: `FewSeatsLeft` ve `SeatsLeft` eklendi.

**Tarayıcı doğrulaması sırasında düzeltilenler**

- **Derin bağlantıda düzen çöküyordu.** `index.html`'de `theme.js` etiketi `<base href="/">`'den önceydi. `/biletlerim/ABC123` gibi bir adres doğrudan açılınca betik `/biletlerim/js/theme.js` adresinden istendi ve 404 aldı. `MainLayout` temayı okurken `JSException` attı, sayfa "Beklenmeyen bir hata oluştu" ile kaldı.
  - Düzeltme: `<base>` etiketi `<head>`'in başına, betiğin önüne alındı.
  - Ayrıca `BrowserThemeStore`, betik yüklenmemişse hata atmak yerine aydınlık temayla devam eder. Tema yalnızca bir tercihtir, eksikliği uygulamayı durdurmamalıdır.
- **Telefonda otobüs görünmüyordu.** Fotoğraf hero'nun tamamını kaplayınca otobüs arama kutusunun arkasında kalıyordu. Telefonda fotoğraf üstte bir şerit oldu.
- **Panel sekme çubuğu.** Sabit sekme çubuğu ile üst çubuk arasındaki boşluktan kaydırılan içerik görünüyordu. Boşluk sayfa rengiyle kapatıldı (`.panel-nav::before`).
- **Koltuk açıklamasında hover.** Açıklamadaki örnek koltuklar da fareyle rengini değiştiriyordu. Hover kuralı yalnızca otobüs planındaki koltuklara uygulandı.
- **Düz düğmeler.** MudBlazor, gölgesiz düğmeye hover, odak ve basılı durumda yine gölge veriyordu. Bu üç durumda da gölge kaldırıldı.

**Belgeler**

- `README.md`: görünüm notu ve "Görseller" başlığı (fotoğrafın kaynağı ve lisansı).
- `docs/architecture.md`: Web istemcisindeki "Görünüm ve hareket" maddesi.
- `docs/demo.md`: seçili koltuğun rengi, satın alma sonrası bilet sayfası ve 19. bölüm ("Görünüm, tema ve hareket").
- `docs/known-issues.md`: 1. turun maddeleri güncellendi, hero fotoğrafının boyutu eklendi.

## Uçtan uca iz: tema seçimi

Tema tamamen tarayıcıda yaşar, sunucuya istek gitmez.

1. **Sayfa yüklenir:** `wwwroot/index.html` → `<head>` içinde `js/theme.js`.
   - `read()`, localStorage'daki `busticket.theme` değerini okur. "dark" değilse ya da localStorage kapalıysa sonuç "light"tır.
   - `apply()` ilk boyamadan önce `html[data-theme]`, `<meta name="color-scheme">` ve `<meta name="theme-color">` değerlerini ayarlar.
   - `app.css`'teki değişkenler `html[data-theme="dark"]` ile karanlık değerlere geçer. Açılış ekranı bile doğru renkte çizilir.
2. **Blazor açılır:** `Layout/MainLayout.razor` → `OnInitialized()` → `IThemeStore.Load()`.
   - `Ui/ThemePreference.cs` → `BrowserThemeStore.Load()` → `IJSInProcessRuntime.Invoke<string?>("busTicketTheme.get")`.
   - Çağrı eşzamanlıdır. İlk çizim zaten doğru temayı kullanır.
   - Sonuç `ThemeModes.Parse` ile `ThemeMode`'a çevrilir ve `_mode`'a yazılır.
   - `<MudThemeProvider IsDarkMode="@(_mode == ThemeMode.Dark)">` MudBlazor bileşenlerini (`PaletteDark`) aynı temaya getirir.
3. **Kullanıcı düğmeye basar:** `ToggleTheme()`.
   - `ThemeModes.Other(_mode)` diğer temayı verir.
   - `BrowserThemeStore.Save()` → `busTicketTheme.set("dark")`: değer localStorage'a yazılır, `apply()` sayfanın CSS değişkenlerini değiştirir.
   - `_mode` değiştiği için `MainLayout` yeniden çizilir. MudBlazor paleti değişir, düğmenin simgesi ve adı (`ThemeModes.SwitchLabel`) güncellenir.
4. **Sayfa yenilenir ya da başka adres doğrudan açılır:** 1. adım kayıtlı temayı yine ilk boyamadan önce uygular. Kullanıcı aydınlık bir ekranın karanlığa döndüğünü görmez.
5. **Betik yüklenemezse:** `Load` ve `Save` `JSException`'ı yakalar. Uygulama aydınlık temada çalışır, düğme yalnızca o ziyaret için MudBlazor paletini değiştirir.

Satın alma akışı (Faz 4–6) değişmedi. Satın almadan sonra `Trip.razor` yine `biletlerim/{pnr}?yeni=1` adresine gider, `BookingDetail` bu parametreyle başarı şeridini gösterir.

## Kararlar ve nedenleri

- **Varsayılan aydınlık, karanlık isteğe bağlı.** İstek açıkça "aydınlık mod"du. Karanlık tema geceleri ve OLED ekranlarda tercih edildiği için düğmeyle sunuldu.
- **Tema betiği `<head>`'de ve ayrı dosyada.**
  - Blazor açılmadan önce çalışır. Böylece karanlık temayı seçen kullanıcı her açılışta bir an beyaz ekran görmez.
  - CSP satır içi betiğe izin vermez (`script-src 'self'`), bu yüzden betik ayrı bir dosyadır. CSP gevşetilmedi.
- **Eşzamanlı JS çağrısı (`IJSInProcessRuntime`).** WebAssembly'de JS çağrısı aynı süreçte yapılabilir. Eşzamansız çağrıda ilk çizim aydınlık olur, cevap gelince karanlığa döner. Eşzamanlı çağrıda ilk çizim doğru temayla yapılır.
- **Renkler.**
  - Mavi (#1D4ED8) marka ve kontrol rengidir: bağlantılar, seçili sekme, ikincil düğmeler, odak halkası. Beyaz yazıyla kontrastı 6,70:1.
  - Turuncu (#CF4A0A) yalnızca yolcunun ana eylemlerinde: Sefer ara, Koltuk seç, Satın al. Her ekranda göz tek bir düğmeye gider. Beyaz yazıyla kontrastı 4,53:1 (WCAG AA, normal metin için 4,5).
  - Karanlık temada mavi açılır (#6F9BFF), üstündeki yazı koyu lacivert olur. Turuncu iki temada aynıdır.
  - Koltuk renkleri Türkiye'deki bilet sitelerinin alışkanlığını izler: pembe kadın, mavi erkek. Seçili koltuk yeşildir, böylece hem pembe hem mavi koltukların arasında ayırt edilir.
- **Hareket yalnızca işlevsel.**
  - Basılan düğme 0,97'ye küçülür (120 ms). Kullanıcı düğmenin basıldığını hisseder.
  - Açılır liste 150 ms'de 4 pikselden, pencere 200 ms'de 0,96 ölçekten gelir. Kavis güçlü bir `ease-out`: hareket hemen başlar.
  - Yolcu sayfaları bir kez 200 ms'de solarak ve 4 piksel yükselerek gelir. Panellerde içerik animasyonu yok, çünkü günde onlarca kez açılırlar.
  - Seçilen koltuk 200 ms'de 0,9 ölçekten yerine oturur. Başarı şeridi ve onay simgesi bir kez belirir. Yükleme iskeleti yavaşça nefes alır.
  - Yalnızca `transform` ve `opacity` canlandırılır. Bu ikisi yerleşimi yeniden hesaplatmaz.
  - Hover efektleri yalnızca fareli cihazlarda (`hover: hover` ve `pointer: fine`). Dokunmatik ekranda yapışık kalan hover görünümü olmaz.
  - "Hareketi azalt" açıksa kayma ve ölçek kalkar, yalnızca solma kalır.
- **Fotoğraf yerel dosya.**
  - CSP `img-src 'self' data:` kuralı başka siteden görsele izin vermez. Bu kural gevşetilmedi.
  - Fotoğraf yerelde olunca ziyaretçinin tarayıcısı Unsplash'e istek de göndermez.
  - Unsplash Lisansı ticari ve ticari olmayan kullanıma, kaynak belirtmeden izin verir. Kaynak yine de hero'da ve README'de belirtildi.
- **İki boyut ve `fetchpriority="high"`.** Hero fotoğrafı sayfanın en büyük öğesidir. Telefon ve dar ekran 1200 piksellik kopyayı (~265 KB) indirir. Tarayıcı fotoğrafı diğer kaynaklardan önce ister.
- **Fotoğrafın alt metni boş.** Fotoğraf süstür, bilgi taşımaz. Ekran okuyucu başlığı ve arama kutusunu okur.
- **Sistem fontları korundu.** CSP `font-src` web fontuna izin vermez. Başlıklarda Segoe UI Variable Display, PNR'de Cascadia Mono kullanılır.
- **Stil değerlerinde değişmez kültür.** Uygulamanın kültürü `tr-TR`. Stil özniteliklerindeki ondalıklar `CultureInfo.InvariantCulture` ile yazılır, ekrandaki metinler Türkçe biçimlenir.

## Eklenen paketler ve dosyalar

- **Paket:** yok.
- **Görseller (2. tur, 3. turda kaldırıldı):** `wwwroot/img/hero-1200.jpg` ve `wwwroot/img/hero-2400.jpg`.
  - Kaynak: Unsplash, fotoğrafçı thecurlyone (`images.unsplash.com/photo-1786545638116-1e78f52d1783`).
  - Lisans: Unsplash Lisansı.
  - İndirme kullanıcının onayıyla yapıldı.

## Testler

`tests/BusTicket.Web.Tests/ThemeAndSeatsTests.cs` (yeni, 17 test):

- `ThemeModesTests`:
  - "dark" dışındaki her değer aydınlıktır: `null`, boş, "Dark" (büyük harf), "blue", "light".
  - Yazılan değer okununca aynı temayı verir.
  - Diğer tema ve düğmenin adı.
- `SeatsLeftTests`:
  - Metin: 0 → "Boş koltuk yok", 10/40 → "Son 10 koltuk", 11/40 → "11 boş koltuk", 40/40 → "40 boş koltuk".
  - "Az kaldı" sınırı: çeyrek ya da daha azı, sıfır hariç.

Toplam: **723 test** (1. tur: 706), hepsi yeşil. Derleme uyarısız.

**Tarayıcıda doğrulama** (demo verisi, `http://localhost:5091`):

- **1440×900, aydınlık ve karanlık:**
  - Ana sayfa ve hero, arama sonuçları, sefer sayfası (koltuk seçimi, yolcu bilgisi, ödeme seçenekleri, toplam).
  - Başarılı test ödemesiyle satın alma, `?yeni=1` ile bilet sayfası, iptal penceresi (vazgeçildi), Biletlerim.
  - Giriş, kayıt ve 404 sayfaları.
  - Firma paneli: seferler, otobüs tipleri, koltuk düzeni editörü, işlem kayıtları.
  - Platform paneli: firmalar, firma ayrıntısı.
- **375×812 (telefon):** ana sayfa (sayfa genişliği 375 pikselde kalıyor, 1200 piksellik fotoğraf seçiliyor), bilet ayrıntısı.
- **Tema:** seçim sayfa yenilenince ve derin bağlantı doğrudan açılınca korunuyor.
- **Konsol:** derin bağlantı düzeltmesinden sonra hata yok.

## Varsayımlar

- **Sistem teması izlenmez.** İşletim sistemi karanlık olsa da ilk açılış aydınlıktır. İstek aydınlık moddu. Kullanıcı düğmeyle bir kez değiştirince seçimi saklanır.
- **Tema tarayıcıya özgüdür.** Tercih localStorage'da (`busticket.theme`) tutulur, hesaba bağlı değildir ve sunucuya gitmez. Böylece veri modeli değişmedi.
- **Sekmeler arası eşitleme yok.** Bir sekmede tema değişince açık olan diğer sekme yenilenene kadar eski temada kalır.
- **Metinler.** Hero başlığı ve açıklaması, "Nasıl çalışır?" adımları, giriş sayfası sloganları, 404 metni ve "Son 3 koltuk" uyarısı bu fazda yazıldı. İş kuralı ya da hata metni değişmedi.
- **"Az kaldı" sınırı çeyrektir.** 40 koltuklu otobüste 10 ve daha az boş koltuk turuncu uyarıyla gösterilir.
- **Fotoğraftaki otobüs.** Yan yüzündeki küçük firma yazısı hero boyutunda okunmaz. Fotoğraf gerçek bir firmanın reklamı gibi görünmez.

## Bilinen eksikler ve notlar

- **"Hareketi azalt" tarayıcıda denenmedi.** Doğrulama yapılan tarayıcı paneli bu ayarı taklit edemiyor. Kurallar `app.css`'in sonunda tek bir blokta. Elle denemek için `docs/demo.md` 19. bölüm.
- **Onay pencerelerinin düğme rengi.** Silme ve iptal onayları MudBlazor'un hazır mesaj kutusudur. Onay düğmesi tehlikeli işlemde de mavidir. Özel bir onay bileşeniyle kırmızı yapılabilir.
- **Başka sistemlerde font.** Segoe UI Variable olmayan sistemde benzer bir sans-serif font kullanılır.
- **Blazor bileşen testleri yok.** PLAN §11 gereği. Görsel davranış `docs/demo.md` ile elle denenir.

## 3. tur: tam ekran, videolu hero ve yeni renkler

**İstek (iki adımda geldi):**

1. "Hero'da aydınlık ve ferah bir görünüm istiyorum, animasyon kullan: hareketli otobüs veya hareketli rota çizgileri olabilir. Giriş yap ve hesap oluştur butonları bulunsun, üstte üye ol değil. Hero'da buton ile sefer arama alanına yönlendirilsin. Siteye girişte tüm ekranı kaplayan, animasyonla ekrana gelen kısa yazılardan oluşan bir hero olsun; firmanın adını öven ve güven veren kısa yazılar kullanılabilir." Aynı istekteki 3B Türkiye haritası ve haftalık rotalar Faz 11'dir.
2. İlk sürüm elle çizilmiş bir SVG sahneydi: gökyüzü, tepeler, yolda giden bir otobüs ve şehirler arasında akan rota çizgileri. Bunun üzerine: "Hero görünümü çok çizgisel duruyor. Profesyonel, gerçekçi, premium bir hero istiyorum. Gece görünümünde koyu mor, siyah ve sun gold kullan. Sabah görünümünde bir geçiş ekle; lagoon blue, white ve bubblegum pink olsun. Animasyondaki görseller gerçekçi olsun; gerekirse sen çizme, internetten video bulup kullan." SVG sahne kaldırıldı. Bu bölüm son durumu anlatır.

**Kararlar (soruldu):**

- Faz: "Hero Faz 9'a, harita Faz 11'e". Bu tur Faz 10'dan sonra yapıldı. `phase-9` etiketi bu turun son commit'ine taşındı, artık `phase-10`'dan sonraki bir commit'i gösterir.
- Videolar: Pexels'ten iki klip ("Altın otoyol + Kaputaş yolu").
- Sıkıştırma: ffmpeg geçici olarak indirildi. Kurulmadı, repoya girmedi.
- Renkler: yeni paletler bütün sitede ("Bütün site").

**Ne yapıldı**

- **Videolar** (`wwwroot/media/`):

  | Dosya | Boyut | İçerik |
  |---|---|---|
  | `hero-day.mp4` | 3,0 MB | Turkuaz deniz kıyısında kıvrılan bir yol, üstten drone çekimi (Kaputaş). |
  | `hero-night.mp4` | 2,4 MB | Gece, altın ışık izleriyle kıvrılan bir otoyol. Hızlandırılmış çekim. |
  | `hero-day.jpg` | 192 KB | Sabah videosunun ilk karesi, durağan kare olarak. |
  | `hero-night.jpg` | 112 KB | Gece videosunun ilk karesi, durağan kare olarak. |

  - Kaynaklar ve lisans README'nin "Görseller" bölümünde.
  - İkisi de 1280×720, 30 fps, H.264, sessiz ve 9 saniyedir. `faststart` ile kodlandı, yani oynatma dosyanın tamamı inmeden başlar.
  - Sonu, ilk saniyesine bir saniyelik yumuşak geçişle bağlandı, döngüde atlama görünmez.
  - Gece klibine renk ayarı işlendi: yeşiller soluk, gölgeler mor, ışıklar altın. Sabah klibi biraz serinletildi.
- **`Components/HeroScene.razor`:**
  - İki `<video>` (sabah ve gece) ve üstlerinde iki renk katmanı.
  - Sabah katmanı: solda yazının altında beyaz bir perde, sol altta lagün mavisi, sağ üstte pembe ışık.
  - Gece katmanı: solda siyah, yolun üstünde koyu mor, aşağıda altın bir parıltı.
  - En altta video sayfanın zemin rengine karışır.
- **`wwwroot/js/intro.js`:**
  - Yalnızca açık temanın videosunun `src`'sini verir ve oynatır.
  - Tema değişince (`html[data-theme]`'i izleyen `MutationObserver`) eskisini durdurur, yenisini başlatır.
  - Hero ekran dışındayken videoyu duraklatır.
  - "Hareketi azalt" ya da veri tasarrufu açıksa hiçbir video yüklemez.
  - Bileşen kapanınca gözlemcileri söker.
- **`Pages/Home.razor`:**
  - Yazılar ve rozetler aynı kaldı. Rozet, güven etiketleri, "Nasıl çalışır?" düğmesi ve aşağı ok cam görünümlü (`intro__glass`: yarı saydam zemin, bulanıklaştırma).
  - Başlığın ikinci satırı sabahta lagün mavisinden pembeye, gecede açık altından koyu altına geçer.
- **Renkler** (`wwwroot/css/app.css` değişkenleri, `Layout/MainLayout.razor` MudBlazor paletleri, `js/theme.js` tarayıcı çubuğu rengi):

  | | Sabah (aydınlık) | Gece (karanlık) |
  |---|---|---|
  | Zemin | `#F4F9FA` (beyaza yakın, hafif lagün) | `#0B0811` (morumsu siyah) |
  | Yüzey | `#FFFFFF` | `#151020` |
  | Kontroller (Primary) | lagün mavisi `#0A7C91`, beyaz yazı | lila `#B89CFF`, koyu mor yazı |
  | Ana eylemler (Secondary: Sefer ara, Koltuk seç, Satın al) | pembe `#FF7EB6`, koyu mürdüm yazı | altın `#F7B844`, koyu kahve yazı |
  | Yazı | `#0F1F2A` / `#46606B` | `#F6F2FB` / `#B9AFCB` |

  - Giriş ve kayıt sayfalarının yan paneli sabahta koyu lagün mavisi, gecede koyu mordur. Köşesindeki ışık temanın vurgu rengindedir.
  - Durum renkleri (başarı, uyarı, hata) ve koltuk renkleri (kadın, erkek, seçili) anlamlarını koruduğu için değişmedi.
- **Üst çubuk:** giriş yapmamış ziyaretçi için **Giriş yap** ve **Hesap oluştur**. Telefonda da ikisi yazılarıyla görünür. Önceden dar ekranda "Giriş yap"ın yazısı gizleniyordu.
- "Üye ol" her yerde "Hesap oluştur" oldu: kayıt sayfasının başlığı ve düğmesi, giriş sayfasındaki bağlantı, sefer sayfasındaki düğme.
- 2. turun hero fotoğrafları (`wwwroot/img/hero-1200.jpg`, `hero-2400.jpg`) silindi.

**Uçtan uca iz: ana sayfa açılır, tema değişir**

1. `index.html`'deki `js/theme.js` ilk boyamadan önce `html[data-theme]`'i yazar.
2. `Home.razor` hero'yu çizer. `.scene`'in CSS arka planı temanın durağan karesidir (`media/hero-day.jpg`), yalnızca o tema için indirilir. Yazılar `intro-in` animasyonuyla `150ms + --i × 110ms` arayla gelir.
3. `HeroScene.OnAfterRenderAsync(firstRender)` `./js/intro.js`'i yükler ve `start(scene)`'i çağırır. Geriye `dispose` taşıyan bir nesne döner.
4. `start` sabah videosuna `src` verir ve `play()` der. Tarayıcı dosyayı parça parça ister (HTTP 206). Video oynamaya başlayınca `is-ready` sınıfı eklenir, CSS videoyu 900 ms'de görünür yapar.
5. Kullanıcı üst çubuktaki ay düğmesine basar:
   - `MainLayout.ToggleTheme` → `BrowserThemeStore.Save` → `busTicketTheme.set('dark')`, `data-theme="dark"` olur.
   - MudBlazor paleti ve CSS değişkenleri hemen değişir.
   - `MutationObserver` sabah videosunu durdurur, gece videosunu indirip başlatır.
   - Renk katmanları ve videolar 900 ms'de birbirine geçer. Arada gecenin durağan karesi görünür.
6. Kullanıcı **Sefer ara**'ya basar. `<a href="#sefer-ara">` sayfayı yumuşakça arama bölümüne kaydırır. Hero ekrandan çıkınca `IntersectionObserver` videoyu duraklatır.
7. Sayfadan çıkılınca `HeroScene.DisposeAsync` `dispose`'u çağırır, gözlemciler sökülür.

**Kararlar ve nedenleri**

- **Çizim yerine gerçek video.** İstek gerçekçi görseldi ve gerekirse internetten video kullanmaya açıkça izin verdi. Elle çizilmiş bir sahne "premium" ve "gerçekçi" olamazdı.
- **Videolar sitede, yerel dosya.** CSP değişmedi (`media-src` yazılı değil, `default-src 'self'` geçerli). Ziyaretçinin tarayıcısı Pexels'e istek göndermez.
- **Yalnızca açık temanın videosu iner.** İki videoyu birden indirmek her ziyarette 5,4 MB demekti. Böylece ilk ziyarette 2,4–3,0 MB iner, diğeri yalnızca tema değişince gelir.
- **720p ve 30 fps.** Sabah klibinin Pexels'teki 720p/60 fps dosyası 24,9 MB'tı. Hero'nun sol yarısı yazı katmanının altında kaldığı için 720p ve daha güçlü sıkıştırma gözle fark edilmiyor. Sıkıştırma seviyeleri yan yana karelerle karşılaştırılarak seçildi: gece CRF 28, sabah CRF 30.
- **Renk ayarı videoya işlendi.** Gece klibindeki yeşil ağaçlar ve beyaz ışıklar mor-altın palete uymuyordu. Renkleri CSS'te `mix-blend-mode` ile her karede değiştirmek işlemciye yük olurdu. ffmpeg ile bir kez işlemek bedavadır.
- **Gecede lila kontroller, altın ana eylemler.** Sitenin kuralı korundu: marka rengi kontroller içindir, vurgu rengi yolcunun ana eylemleri içindir. Her şey altın olsaydı seçili koltuk, sekmeler ve bağlantılar birbirinden ayrılmazdı. Lila koyu morun açık hâlidir, siyah zeminde okunur.
- **Pembe düğmede koyu yazı.** Beyaz yazı pembe (`#FF7EB6`) üzerinde 2,4:1 kalıyordu. Koyu mürdüm (`#3A0820`) ile 7,2:1 oluyor ve "bubblegum" rengi korunuyor.
- **Kontrast kontrolü.** Ölçülen değerler:
  - Sabah: lagün düğmede beyaz yazı 4,9:1, zeminde ikincil yazı 6,3:1, üçüncül yazı 4,7:1.
  - Gece: zeminde lila 8,7:1, altın düğmede koyu yazı 10,3:1, yüzeyde üçüncül yazı 6,1:1.
- **ffmpeg geçici.** gyan.dev çok yavaş olduğu için arşivin kalanı aynı yayıncının GitHub yansısından (GyanD/codexffmpeg, aynı dosya adı ve boyutu) indirildi. Bütünlük GitHub'ın yayımladığı SHA-256 ile doğrulandı. Program oturumun geçici klasöründe kaldı, projeye eklenmedi.

**Testler:** Bu tur görünüm, metin ve renk değiştirdi, test edilecek yeni mantık yok. Mevcut 764 test yeşil, derleme uyarısız.

**Tarayıcıda doğrulama** (`http://localhost:5090`):

- **1440×900, sabah:**
  - Sabah videosu oynuyor (`paused=false`).
  - Gece videosunun `src`'si yok, hiç indirilmedi.
  - Başlık ve açıklama beyaz perdenin üstünde okunuyor. Sefer ara pembe.
- **Tema değişimi:**
  - Sabah videosu durdu, gece videosu indi ve oynadı.
  - Ağ kayıtlarında gece dosyaları yalnızca bu andan sonra var.
- **1440×900, gece:** siyah-mor zemin, altın ışık izleri, altın başlık ve düğme, lila "Hesap oluştur".
- **Arama sonuçları, sefer ve koltuk sayfası, giriş sayfası:** iki temada da yeni renkler. Gün şeridinde fiyatlar vurgu renginde.
- **375×812:**
  - Sabahta deniz ve kıyı görünüyor (video telefonda sola kaydırıldı). Gecede yolun kıvrımı görünüyor.
  - Sayfa 375 pikselde kalıyor, üst çubukta iki düğme de yazılarıyla.
- **Konsol:** hata yok.

**Varsayımlar**

- **"Geçiş" iki türlü uygulandı.** Sabah renklerinde lagün mavisinden beyaza ve pembeye bir renk geçişi var: başlık ve renk katmanı. Tema değişince de videolar ve renk katmanları yumuşakça birbirine geçer.
- **"Firmanın adı" sitenin adı olarak okundu.** BusTicket bir platformdur, otobüs firmaları onun içindedir. Yazılar BusTicket'ı över.
- **Yazılar sistemin gerçekten yaptığı şeyleri söyler.** Hero yazıları ve rozetleri bu turda yazıldı, abartılı vaat yok.
- **Videolarda otobüs yok.** Sabah klibinde kıyı yolunda bir otomobil, gece klibinde otoyol trafiği var. Pexels'teki otobüs çekimleri amatördü ya da gerçek firmaların adını taşıyordu. Bir firmanın reklamı gibi görünmemesi için yol ve yolculuk hissi veren klipler seçildi.
- **PDF bilet değişmedi.** Biletin kendi mavi başlığı var (`QuestPdfTicketGenerator`). İstek sitenin görünümüyle ilgiliydi.

**Bilinen eksikler**

- **Repo büyüdü.** Dört medya dosyası toplam yaklaşık 5,7 MB.
- **Geniş ekranda video yumuşak görünebilir.** 720p video 2K ve 4K ekranlarda biraz yumuşak görünür. Yazı tarafı perdenin altında kaldığı için fark çoğunlukla sağ yarıda görülür.
- **Otomatik oynatmayı kapatan tarayıcılar.** Bazı tarayıcılar sessiz videoyu da otomatik oynatmaz, örneğin pil tasarrufu modu. O zaman yalnızca durağan kare görünür.
- **"Hareketi azalt" elle denenmeli.** Tarayıcı paneli bu ayarı taklit edemiyor. Kodu: `intro.js` video yüklemez, CSS ok animasyonunu kapatır.
- **Arka plandaki sekmede kayma ve geçişler yavaş.** Doğrulama panelinde ekran kare çizmediğinde yumuşak kaydırma ve 900 ms'lik geçiş yarıda donmuş görünüyor. Gerçek bir tarayıcı penceresinde sorun yok.

## 4. tur: sakin gece videosu ve hero ile birleşen üst çubuk

İstek: "gece modunda herodaki video çok hızlı göz yoruyor ayrıca üstteki bölüm hero ile birleşik gözüksün aşağı kaydırınca yarı saydam olarak ekranda kalsın".

**Ne yapıldı**

- **Gece videosu 2,5 kat yavaş** (`wwwroot/media/hero-night.mp4`).
  - Aynı Pexels kaynağından (1080p, 30 fps) ve aynı döngü yöntemiyle yeniden kodlandı: ilk saniye atlanır, sonu başına yumuşak geçişle bağlanır.
  - Tek fark, `setpts=2.5*PTS` ile yavaşlatma ve `framerate` süzgeciyle ara karelerin komşu karelerin harmanıyla doldurulması. Görüntü 30 fps'te akmaya devam eder, ışık izleri kesik kesik ilerlemez.
  - Süre 9 saniyeden 22,5 saniyeye çıktı. Dosya crf 30 ile 2,56 MB, öncekinden yalnızca 0,1 MB büyük.
  - Durağan kare (`hero-night.jpg`) ve sabah videosu değişmedi.
- **Üst çubuk camdan** (`wwwroot/css/app.css`, "App bar").
  - Her sayfada yarı saydam ve bulanık: altından kayan içerik bulanık görünür. Çubuk zaten sabitti, yerinde kalmaya devam eder. Renkler iki tema için değişken: `--appbar-glass`, `--appbar-line`.
  - Ana sayfada, sayfa en üstteyken tamamen şeffaf. Hero'nun videosu çubuğun arkasından devam eder, ikisi tek parça görünür. Sayfa kaydırılınca 240 ms'de cama döner.
  - Hero artık pencerenin en üstünden başlar (`html:has(.intro) .mud-main-content { padding-top: 0 }`). Çubuğun yüksekliği kadar fazladan üst boşluk alır, yazılar çubuğun altında kalmaz.
  - Hero'nun en üstündeki hafif bir perde (`--appbar-scrim`) şeffaf çubuğun yazılarını videonun üstünde okunur tutar.
- **`wwwroot/js/appbar.js`** (yeni): sayfa en üstteyken `html`'e `data-at-top` yazar, kaydırılınca kaldırır.
  - `theme.js` gibi `<head>`'de sıradan bir betiktir ve ilk boyamadan önce çalışır. Böylece şeffaf çubuk bir an cam olarak görünmez.
  - Kaydırma dinleyicisi `passive`'dir ve kare başına en çok bir kez çalışır.
  - Betik yüklenemezse çubuk her yerde cam kalır. Yazılar hiçbir zaman çıplak içeriğin üstünde kalmaz.

**Kararlar ve nedenleri**

- **Oynatma hızı değil, yeni kodlama.** `playbackRate = 0.4` dosyayı değiştirmeden yavaşlatırdı. Ama 30 fps'lik bir time-lapse saniyede 12 kareye düşer ve ışıklar takılarak ilerlerdi. Harmanlanmış ara karelerle hareket akıcı kalır.
- **2,5 kat.** Trafik hâlâ hareket hâlinde görünür, ama göz bir ışığı başından sonuna izleyebilir.
- **Sabah videosu değişmedi.** İstek yalnızca geceyle ilgiliydi. Sabah klibi zaten yavaş bir drone çekimidir.
- **Ters varsayılan.** Varsayılan durum cam, şeffaflık betiğin eklediği bir istisna. Tersi olsaydı, betik yüklenmediğinde çubuk kaydırılmış sayfada çıplak kalırdı.
- **Çubuğun yüksekliği hesaplanmaz.** MudBlazor çubuğun yüksekliğini ekrana göre 48, 56 ya da 64 piksel yapar. Hero'yu çubuk kadar yukarı çekmek yerine ana sayfada içerik alanının üst boşluğu sıfırlandı. Hero her boyutta tam en üstten başlar.

**Tarayıcıda doğrulama** (1280×800):

- Sabahta ve gecede sayfanın en üstünde çubuk şeffaf, video çubuğun arkasından devam ediyor. Logo ve düğmeler okunuyor.
- Aşağı kaydırınca çubuk buzlu cama döndü, arkasında hero bulanık görünüyor.
- Gece videosunun süresi 22,5 saniye.
- **Not:** Önizleme bölmesi arka planda olduğu için geçişler ve kaydırma olayları ancak ekran görüntüsünden sonra işliyor. Hareket akıcılığı gerçek bir tarayıcı penceresinde değerlendirilmeli.

**Varsayımlar**

- **Cam çubuk her sayfada.** İstek ana sayfayı anlatıyordu. Diğer sayfalarda da kaydırınca aynı görünüm tutarlı olsun diye çubuk camdır. En üstte sayfa zemini üzerinde neredeyse düz görünür.
- **Hız 2,5 kat yavaş.** Daha sakin ya da daha canlı istenirse yalnızca kodlama yeniden yapılır.

**Testler:** C# kodu değişmedi, bütün testler yeşil kaldı. Değişiklik CSS, bir betik ve bir video dosyasıdır, tarayıcıda denendi.


## 5. tur: sakin, yeni gece videosu

İstekler: önce "gece görünümünde herodaki video çok hızlı yavaşlasın veya farklı bir video", sonra "hala hızlı farklı bir video bul sakin olsun".

**Ne yapıldı**

- **İlk deneme: aynı klip 5 kat yavaş.** Time-lapse 2,5 kat yerine 5 kat yavaşlatıldı (45 saniye, 3,9 MB). Kullanıcı yine hızlı buldu: hızlandırılmış bir çekimde araçlar ne kadar yavaşlatılsa da ışık izi olarak akıyor.
- **Yeni klip** (`wwwroot/media/hero-night.mp4`, `hero-night.jpg`): Pexels'ten "Drone Shot of the Highway at Night" (çeken K, Pexels Lisansı).
  - Gerçek zamanlı bir drone çekimi. Kamera turuncu lambalı bir köprünün üstünden yavaşça yükselir, altındaki otoyolda birkaç araç geçer, arkada şehrin ışıkları görünür.
  - 1080p/24 fps kaynaktan 1280×720, 24 fps, sessiz, crf 26 ile kodlandı. Hafif kontrast ve doygunluk (`eq=contrast=1.06:saturation=1.08`).
  - Döngü önceki yöntemle: ilk 1,5 saniye atlanır, son 1,5 saniye başa yumuşak geçişle bağlanır. Süre 13,1 saniye, dosya 1,6 MB (öncekinin yarısından az).
  - Durağan kare videonun ilk karesinden çıkarıldı. Video yüklenmeden ya da "Hareketi azalt" açıkken aynı görüntü görünür.
  - Kod değişmedi, yalnızca `HeroScene.razor`'daki açıklama yorumu.

**Kararlar ve nedenleri**

- **Time-lapse yerine gerçek zamanlı çekim.** İstek "sakin". Gerçek hızdaki bir drone çekiminde araçlar tek tek seçilir, kamera ağır ilerler. Yavaşlatma ya da ara kare gerekmez, görüntü harmanlanmış karelerle bulanıklaşmaz.
- **Bu klip.** Sodyum lambaların turuncusu gece temasının altın rengine, siyah gökyüzü zemine uyar. Daha ağır renk ayarı gerekmedi.
- **24 fps korundu.** Kaynağın kare hızı. 30'a çevirmek kare tekrarlatır ve hareketi takılarak gösterirdi.
- **1080p kopya indirildi** (8 MB). 4K kaynak gereksizdi, 720p'ye küçültülecekti. İndirme kullanıcının onayıyla yapıldı, dosya oturumun geçici klasöründe kaldı.

**Tarayıcıda doğrulama:** gece temasında hero `hero-night.mp4`'ü oynatıyor (1280 piksel, 13,1 saniye). Başlık ve düğmeler videonun üstünde okunuyor.

**Varsayımlar**

- **Döngü geçişi.** Kamera hareket ettiği için sondan başa dönüş 1,5 saniyelik bir çapraz geçiştir. Hareketsiz bir kesme görünmez, ama dikkatli bakan yumuşak bir sahne değişimi görür.

**Testler:** C# kodu değişmedi. Değişiklik bir video, bir durağan kare, bir yorum ve belgelerdir.

## 6. tur: her temada üç video

İstek: "birden fazla video olsun 3 tane olabilir geçiş yapsın aralarında", ardından "ikisi için de 2 video olsun" (her temaya mevcut klibe ek olarak iki yeni klip).

**Ne yapıldı**

- **Dört yeni Pexels klibi** (`wwwroot/media/hero-day-2.mp4`, `hero-day-3.mp4`, `hero-night-2.mp4`, `hero-night-3.mp4`). Hepsi mevcut kliplerin çekildiği aynı çekimlerden (sabah Kenan Turguç, Kaş ve Kaputaş; gece K, aynı otoyol), renk ve hız tutarlı. Başta 0,5 sn, sonda 0,3 sn kırpıldı; 720p, sabah 30 fps, gece 24 fps; boyutlar 0,8–2,5 MB.
- **`HeroScene.razor`**: her tema için sıralı bir klip listesi (`Reels`), her klip için bir `<video>`; `loop` kaldırıldı.
- **`js/intro.js`**: her temanın bir "makarası" var. O anki klip bitmeden 1,2 sn önce sıradaki, üstünde 900 ms'de belirir; giden klip altta opak kalıp 1 sn sonra durur. Sıradaki klip hazır değilse mevcut klip baştan oynar. Oynayan klip sürerken yalnızca sıradaki indirilir. Tek klipli makara döngüde kalır.
- **CSS**: görünürlük `is-current`/`is-leaving` sınıflarına bağlandı; gelen klip `z-index: 1`, renk katmanı ve perde `z-index: 2`.

**Kararlar ve nedenleri**

- **Geçişte durağan kare görünmez.** İki klip aynı anda yarı saydam olsaydı arada arka plan parlardı; gelen klip opak olan gidenin üstünde belirir.
- **Bir klip önden indirme.** Üç klibi birden indirmek ilk ziyaretteki yükü üçe katlardı.

**Tarayıcıda doğrulama:** sabahta ilk klip sona yaklaşınca ikinciye geçti, ilk klip durdu ve başa sarıldı, üçüncü klip önden yüklendi; gece makarası hiç indirilmedi. Önizleme bölmesi arka planda olduğu için CSS geçişi yalnızca ekran görüntüsünde ilerledi.

**Varsayımlar**

- Durağan kareler değişmedi: her makaranın ilk klibiyle eşleşir.

## 7. tur: dolu koltuklar yolcunun renginde

İstek: "dolu koltuklar gözükmüyor ekranımda test ettim birkaç kullanıcıya ait birkaç bilet oluştur ve başka hesaplardan koltuklar dolu gözüküyor mu test et dolu koltuklar cinsiyetinin renginde görsel olarak gözüksün".

**Neden görünmüyordu**

- Veri doğruydu. Kullanıcının kendi veritabanında 15 satılmış koltuk vardı, hepsi cinsiyetiyle kayıtlıydı; aynı günkü üç aktarmalı satın alma da bunların arasındaydı. `GET /api/trips/{id}/seats` bu koltukları kim sorarsa sorsun `Unavailable` ve `occupantGender` ile döndürüyordu. İstemci de onlara `seat--taken-female` ya da `seat--taken-male` sınıfını veriyordu.
- Sorun renklerdeydi. 2. turdan beri dolu koltuk, cinsiyet renginin çok açık bir tonuydu: sabahta pembe `#fce7f3` ve mavi `#dbeafe`, gecede yüzde 18–20 saydam pembe ve mavi. Boş koltuğun yanında kontrast sabahta 1,18:1 ve 1,22:1'di. İnce renkli çerçeveye rağmen koltuk göz ucuyla boş görünüyordu.

**Ne yapıldı** (`wwwroot/css/app.css`)

| Koltuk | Sabah: zemin / numara | Gece: zemin / numara |
| --- | --- | --- |
| Dolu, kadın (`--seat-female`) | `#db2777` / beyaz | `#f472b6` / `#500724` |
| Dolu, erkek (`--seat-male`) | `#2563eb` / beyaz | `#60a5fa` / `#172554` |
| Dolu, cinsiyeti bilinmeyen (`--seat-taken`) | `#5a7480` / beyaz | `#9a8fae` / `#1b1528` |

- Dolu koltuk artık tamamen yolcunun renginde. Çerçevesi zeminiyle aynı renk, numarası okunur.
- Sırtlık, yani koltuğun altındaki koyu şerit, seçili koltuktaki gibi geri geldi. Yatay dönen haritada şerit de döner.
- Cinsiyeti bilinmeyen dolu koltuk gri. Bu durum pratikte olmaz, çünkü dolu koltuğun cinsiyeti her zaman kayıtlıdır; yine de aynı düzeni izler.
- "Yalnızca kadın" ve "yalnızca erkek" boş koltuklar değişmedi: boş koltuğun zemini ve o rengin kesikli çerçevesi. Her temada kesikli çerçeve, dolu koltuğun zeminiyle aynı renktir. Açıklama satırı da aynı sınıfları kullandığı için kendiliğinden güncellendi.
- C# kodu değişmedi. Sınıf adları ve `SeatSelection.Describe` aynı kaldı.

**Uçtan uca iz: Deniz, Mehmet'in koltuğunu görüyor**

1. Mehmet `POST /api/bookings` ile 5, 6 ve 8 numaralı koltukları alır. `BookingService` koltukları önce `Pending`, ödemeden sonra `Sold` yapar. `TripSeat.OccupantGender` `Male` olur.
2. Hiç bileti olmayan Deniz `/sefer/{id}` sayfasını açar. `Pages/Trip.razor`, `BusTicketApi.GetSeatMapAsync` ile `GET /api/trips/{id}/seats` ister.
3. `TripsController.Seats` isteği `TripSearchService.GetSeatMapAsync`'e verir. Servis `TripSeats` tablosunu okur ve 5 numarayı `SeatMapSeatDto(Status: Unavailable, OccupantGender: Male)` olarak döndürür. Cevapta kişisel veri yoktur. Uç anonimdir, kim sorarsa sorsun aynı cevabı alır.
4. `SeatSelection.Describe` dolu ve erkek koltuğa `seat--taken-male` sınıfını verir. `SeatMap.razor` düğmeyi devre dışı çizer, tıklamak bir şey seçmez.
5. `.seat--taken-male` kuralı `--seat-male`'i okur: sabahta `#2563eb` zemin ve beyaz "5", gecede `#60a5fa` zemin ve lacivert "5".

**Çok hesaplı deneme**

- Ayrı bir test API'si (port 5081) boş bir veritabanıyla açıldı, demo verisi yüklendi. Kullanıcının veritabanına dokunulmadı.
- Dört yolcu hesabı API'den kaydoldu ve bilet aldı. Hepsi 17 Aralık 2026, İstanbul → Ankara 16:00, Anadolu Ekspres seferinde:
  - Ayşe: 2 ve 3 numaralı koltuklar, iki kadın yolcu.
  - Mehmet: 5, 6 ve 8 numaralı koltuklar, üç erkek yolcu.
  - Zeynep: 11 numaralı koltuk, bir kadın yolcu.
- Mehmet ayrıca aktarmalı bir yolculuk aldı: İstanbul → Ankara → Kırşehir, iki ayakta ikişer koltuk. Kendisi erkek, yanındaki Fatma kadın yolcu.
- Kontrol: Can (bileti olmayan bir yolcu), oturum açmamış bir ziyaretçi ve Ayşe aynı haritaları istedi.
  - Satılan her koltuk `Unavailable` ve doğru cinsiyetle geldi.
  - Yanındaki boş koltuk doğru kısıtla geldi: 9 ve 15 yalnızca erkek, 12 ve 18 yalnızca kadın.
  - Aktarmalı yolculuğun iki ayağında da sonuç aynıydı.
- Tarayıcıda kayıt formundan beşinci bir hesap açıldı (Deniz).
  - Sefer sayfasında dolu koltuklar sabahta da gecede de yolcunun renginde. Seçilen koltuk yeşil, dolu koltuğa tıklamak bir şey seçmiyor.
  - Aktarmalı satın alma sayfasının iki haritasında da aynı.
- Kullanıcının kendi sunucusunda (`https://localhost:7090`) sayfa yenilenince, kendi aktarmalı alımındaki 6 numaralı koltuk `#db2777` zemin ve beyaz numarayla çizildi.

**Kararlar ve nedenleri**

- **Açık ton yerine dolu renk.** Türkiye'deki bilet sitelerinde dolu koltuk yolcunun renginde dolu çizilir. Açık ton boş koltukla karışıyordu. Yeni zeminler, WCAG'nin bir kontrolün durumunu gösteren parçalar için istediği 3:1'i her temada aşar: sabahta 4,60:1 ve 5,17:1, gecede 6,69:1 ve 6,97:1.
- **Sabahta koyu zemin ve beyaz numara, gecede açık zemin ve koyu numara.** Sitenin gece kuralıyla aynı: gecede ana eylem düğmesi altın zemin ve koyu yazıdır. Her temada zemin, o temadaki "yalnızca" çerçevesinin rengiyle aynıdır, böylece bir renk tek bir anlam taşır. Gecede sabahın koyu pembesi koyu boş koltukların yanında 3,86:1'de kalırdı. Açık pembe 6,69:1'e çıkar.
- **Numaranın okunurluğu.** Koltuk numarası normal boyutlu yazıdır, 4,5:1 gerekir. Değerler sabahta 4,60:1 (pembe) ve 5,17:1 (mavi), gecede 5,68:1 ve 5,78:1.
- **Simge eklenmedi.** Numara koltuğu tanımak için gerekli. Renk ve açıklama satırı yeterli. Ekran okuyucu için etiket zaten "dolu (kadın yolcu)" diyor.
- **Seçili koltuk yeşil kaldı.** 2. turdan beri pembe ile mavinin arasında ayrı bir renk olarak öyle.

**Testler**

- Yeni `SeatColourTests` (`tests/BusTicket.Web.Tests`, 12 durum). Her temada üç dolu koltuk rengi için iki kontrol yapar:
  - zemin ile boş koltuk arasında en az 3:1,
  - numara ile zemin arasında en az 4,5:1.
- Testler renk değişmeden önce yazıldı. Eski renklerle 12 durumun 9'u kırmızıydı:
  - sabahta zemin kontrastı 1,18:1, 1,22:1 ve 1,11:1;
  - gecede pembe ve mavi saydam olduğu için `#rrggbb` değildi;
  - sabahın gri numarası 4,46:1'di.
  Yeni renklerle hepsi yeşil.
- `TripColourTests`'in renk okuma ve kontrast kodu ortak bir yardımcıya (`Stylesheet`) taşındı, testleri değişmedi.
- Derleme uyarısız. Toplam 1228 test, hepsi yeşil (önceki 1216 + 12): 288 birim, 410 entegrasyon, 530 web testi.

**Varsayımlar**

- **Faz 9'un 7. turu.** Koltuk renkleri bu fazda belirlendi ve değişiklik yeni bir faz kadar büyük değil. `phase-9` etiketi bu turun son commit'ine taşındı.
- **Test ortamı.** Web istemcisinin `index.html`'indeki içerik güvenlik politikası yalnızca 7080 ve 5080 portlarındaki API'ye izin veriyor. Kaynak dosyalara dokunmamak için istemci oturumun geçici klasörüne yayınlandı. API adresi ve bu izin yalnızca o kopyada 5081'e çevrildi.
- **Test hesapları** yalnızca test veritabanında. Parolaları oturumun geçici klasöründe duruyor, belgelere yazılmadı.

**Bilinen eksikler ve notlar**

- Kadın ve erkek koltuğu yalnızca renk tonuyla ayrılır. Pembe ile mavinin parlaklığı yakındır (1,12:1). Renkleri ayırt edemeyen biri açıklama satırına ya da koltuğun etiketine bakmalı.
- Kullanıcının çalışan web sunucusu stil dosyasını kaynak klasöründen veriyor. Açık sekmede sayfayı yenilemek yeterli, yeniden başlatma gerekmez.
