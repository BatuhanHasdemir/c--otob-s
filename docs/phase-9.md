# Faz 9 — Görsel yenileme

Bu faz PLAN.md'de yoktu. Plandaki sekiz faz bittikten sonra istendi ve iki turda yapıldı.

- Yalnızca Web projesi (`src/BusTicket.Web`), Web testleri ve belgeler değişti. API, Domain, Application ve sözleşmeler (`Contracts`) aynı kaldı.
- İş kuralı eklenmedi, çıkarılmadı. İstemcideki kontroller hâlâ yalnızca kullanıcı kolaylığıdır, sunucu her isteği yine doğrular.
- PLAN.md'ye dokunulmadı.

## İki tur

**1. tur: "Gece yolculuğu"** (commit'ler `f1dec3a`…`2086175`)

- İstek: her ekranın "çarpıcı, hareketli ve animasyonlu" bir arayüzle yeniden düzenlenmesi.
- Seçilenler:
  - koyu lacivert gökyüzü, cam kartlar ve amber vurgular,
  - ana sayfada SVG şehir silüetinin önünde giden bir otobüs,
  - satın almadan sonra konfeti, basılan bilet ve "ONAYLANDI" damgası.

**2. tur: aydınlık, gerçek bir ürün gibi** (bu raporun anlattığı son durum)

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
- **Görseller:** `wwwroot/img/hero-1200.jpg` ve `wwwroot/img/hero-2400.jpg`.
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
- **Hero fotoğrafının boyutu.** Geniş ekranda ~1 MB'lık JPEG indirilir. WebP ya da AVIF kopyası daha küçük olurdu, ama dönüştürmek için ek bir araç gerekir.
- **Onay pencerelerinin düğme rengi.** Silme ve iptal onayları MudBlazor'un hazır mesaj kutusudur. Onay düğmesi tehlikeli işlemde de mavidir. Özel bir onay bileşeniyle kırmızı yapılabilir.
- **Başka sistemlerde font.** Segoe UI Variable olmayan sistemde benzer bir sans-serif font kullanılır.
- **Blazor bileşen testleri yok.** PLAN §11 gereği. Görsel davranış `docs/demo.md` ile elle denenir.
