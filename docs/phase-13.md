# Faz 13 — Akıcı arayüz, animasyonlar ve premium giriş

Bu faz PLAN.md'de yoktu, sonradan istendi. İki istek vardı:

- "sayfaları düzenle sayfalar akıcı ve kullanışlı hissettirsin ayrıca daha fazla animasyon ekle ve özellikle hesap oluştur ve login bölümleri daha preminum hissettirsin"
- "bir de koltuk seçiminde webde otobüs 90 derece dönsün şu anda gereğinden fazla yer kaplıyor"

Kapsam:

- Yalnızca Blazor istemcisi, testler ve belgeler değişti.
- Sunucu, sözleşmeler ve veri modeli değişmedi; migration yok. Yeni paket yok.
- PLAN.md'ye dokunulmadı. İş kuralları değişmedi: koltuk, satın alma ve parola kuralları eskisi gibi sunucuda doğrulanır.

## Tasarım okuması

Faz şöyle ele alındı: bir yolcu sitesinin yenilenmesi. Marka korunur, his akıcı, sakin ve "premium" olur.

**Korunanlar:**

- Sabah teması: lagün mavisi, beyaz, pembe.
- Gece teması: siyah, mor, altın.
- Ana sayfanın filmleri.

**Hareket kuralları** (`wwwroot/css/app.css` başındaki açıklamadaki kurallar sürer):

- Yalnızca `transform` ve `opacity` hareket eder.
- Girişler güçlü bir ease-out eğrisi kullanır (`--ease-out`).
- Hover etkileri yalnızca fareli cihazlarda çalışır.
- `prefers-reduced-motion` açıksa kayma, ölçek ve sallanma yoktur; yalnızca solmalar kalır.
- Firma ve yönetim panelleri günde defalarca kullanılır. Onlar bilerek sakin bırakıldı.

## Ne yapıldı

### Giriş ve kayıt

Eskiden form bir kartın içindeydi. Yanında düz renkli bir kutuda hesabın faydaları yazıyordu.

Şimdi sayfa ikiye ayrılıyor:

- **Solda form.** Kart yok. Başlık, açıklama, form ve alt satır sırayla (70 ms arayla) yukarı kayarak gelir.
- **Sağda film.** Ana sayfanın filmi yuvarlak köşeli bir çerçevede oynar (sabahları sahil yolu, geceleri şehir).
  - Üstünde kısa bir slogan durur: girişte "Koltuğunuz sizi bekliyor.", kayıtta "Bir hesap, bütün biletleriniz.".
  - Altında üç fayda buzlu cam kartlarda sırayla belirir.

Dosyalar:

- **`Layout/AuthLayout.razor` (yeni):**
  - Giriş ve kayıt sayfalarının düzeni; MainLayout'un içinde durur.
  - Düzen olduğu için `/giris` ile `/kayit` arasında geçerken çerçeve ve film yeniden yüklenmez. Yalnızca form tarafı değişir, slogan yeniden belirir.
  - Dar ekranda (960 pikselin altı) çerçeve formun üstünde 9,5 rem'lik bir şerittir. Orada film yüklenmez, durağan kare görünür.
- **`Components/AuthShell.razor`:** Yeniden yazıldı. Yalnızca form tarafını çizer: başlık, açıklama, içerik, alt satır. `ShowBenefits` ve `Tagline` parametreleri kalktı.
- **`Components/PasswordField.razor` (yeni):**
  - Göz düğmeli parola alanı. Düğme yazılanı gösterir ya da gizler.
  - Düğmenin ekran okuyucu adı "Parolayı göster" ya da "Parolayı gizle" olur.
  - `autocomplete` girişte `current-password`, yeni parolada `new-password` olur; parola yöneticileri alanı doğru tanır.
- **`Components/PasswordChecklist.razor` (yeni):** Yeni parolanın altındaki liste: "En az 10 karakter" ve "İki parola aynı". Yazdıkça karşılanan madde yeşil tik alır.
  - Kurallar `Ui/PasswordRules.cs` içindedir ve birim testlidir.
  - Kurallar sunucudakiyle aynıdır: yalnızca uzunluk (PLAN §7).
  - Ekran okuyucu her maddenin sonunda "(tamam)" ya da "(eksik)" duyar.
- **Yazarken susan hata:**
  - Liste anlık değerle çalışır (`Immediate`). Bu yüzden MudBlazor'un "Parola 10-128 karakter olmalı." hatası ilk harfte kırmızı çıkıyordu.
  - Alan odaktayken hata metni artık gizlenir, çerçeve ve etiket marka renginde kalır.
  - Hata, alandan çıkınca ya da gönderince görünür.
  - Bunu CSS yapar: `.pw-field--live:focus-within`.
- **`Pages/Login.razor`, `Pages/Register.razor`:**
  - Başlıklar "Tekrar hoş geldiniz" ve "Hesap oluşturun" oldu.
  - E-posta alanı `autocomplete="username"`, ad alanı `name` aldı.
  - Gönderme düğmesi beklerken dönen simge ve "Giriş yapılıyor…" ya da "Hesap oluşturuluyor…" gösterir.
  - Hatalı girişte uyarı kısa bir sallanmayla gelir. `@key="_attempts"` her denemede yeniden oynatır.
  - Alt satırdaki bağlantı ("Hesap oluşturun →", "Giriş yapın →") fareyle okunu öne iter.
  - Kayıt sayfasının "Hesabınız var mı?Giriş yapın" boşluk hatası da düzeldi.
- **`Pages/ChangePassword.razor`:** Aynı form tarafını tek başına, bir kartın içinde gösterir (`.auth-single`). Üç `PasswordField` ve parola listesi kullanır.
- **`wwwroot/js/intro.js`:**
  - Film yalnızca çerçeve ekrandaysa oynar. Dar ekranda gizlenen çerçevenin filmi yüklenmez.
  - Pencere genişliği 960 pikseli geçince yeniden bakılır.

### Koltuk haritası: yatay otobüs

Geniş ekranda otobüs bir çeyrek sola döner:

- Ön taraf solda, şoför tarafı altta durur. Koridor ortada yatay bir boşluktur.
- Ön camın çizgisi, şoförün arkasındaki kesikli çizgi ve her koltuğun koyu arkalığı otobüsle birlikte döner.
- 11 sıralık demo otobüsü eskiden yaklaşık 620 piksel yüksekliğindeydi; şimdi 270 piksel.

Dosyalar:

- **`Purchase/SeatMapShape.cs` (yeni):**
  - Haritanın sıra ve sütun sayısını verir.
  - `CanTurn`: otobüsün dönüp dönemeyeceğine karar verir. En çok `MaxTurnedRows` = 14 sıra.
  - `TurnedLine`: dönmüş otobüste bir sütunun hangi satıra düştüğünü verir. 1. sütun, yani şoför tarafı, en alta gelir.
- **`Components/SeatMap.razor`:**
  - Konumları artık CSS değişkenleriyle verir: haritada `--rows`, `--cols`; her koltukta `--r`, `--c` ve dönmüş satır `--cr`.
  - Dönebilen otobüse `seat-map--turns` sınıfı eklenir.
  - Lejant otobüsle aynı kutudadır.
- **Container query (`wwwroot/css/app.css`):** Kararı pencerenin değil, haritanın kutusunun (`.seat-stage`) genişliği verir.
  - **44 rem'den geniş:** Otobüs döner, koltuklar 2,3 rem olur. 14 sıralık bir otobüs bu genişliğe sığar.
  - **48 rem'den geniş:** Koltuklar tam boyuttadır (2,6 rem).
  - **60 rem'den geniş:** Lejant otobüsün yanına geçer.
  - **Telefonda:** Otobüs dikey kalır, ön taraf üsttedir.
- **`Pages/Trip.razor`:**
  - **Dönen otobüs:** Koltuk kartı tam genişlikte üstte durur. Yolcu ve ödeme kartı altında, tam genişliktedir.
    - 960 pikselden geniş ekranda kart ikiye bölünür: solda yolcular, sağda ödeme, toplam ve **Satın al**.
    - Giriş yapmamış ziyaretçinin kilit kartı tek satırdır: simge, metin, düğmeler.
  - **14 sıradan uzun otobüs:** Dikey kalır. Sayfa eski iki sütunlu düzenini korur.
  - **Yer tutucular:** Yükleme sırasındaki yer tutucu kutular yeni düzene göre değişti.
  - **Toplam tutar:** Değer değişince yukarıdan düşer (`@key`).
- **Yönetici düzenleyicisi (`SeatLayoutGrid`) dikey kaldı.** Otobüs tipi orada satır ve sütunlarıyla düzenlenir; dönmüş bir ızgara kafa karıştırırdı.

### Sayfa geçişleri ve kaydırma animasyonları

- **Sayfa girişi:**
  - Yolcu sayfalarının blokları 380 ms'de, 10 piksel aşağıdan gelir.
  - Bloklar 60 ms arayla sırayla gelir. Eskiden hepsi birlikte, 200 ms'de ve 4 pikselden geliyordu.
  - Ana sayfanın filmi ve giriş sayfaları kendi girişlerini yapar.
- **Kart listeleri:** Sefer kartları, Biletlerim kartları ve haritanın altındaki firma fiyatları sırayla belirir.
  - İlk sekiz kart 45 ms arayla gelir.
  - Sonradan eklenen kart tek başına gelir; `@key` diğerlerini yerinde tutar.
- **Ana sayfada kaydırmaya bağlı hareket** (`animation-timeline`, yalnızca destekleyen tarayıcıda ve hareket azaltma kapalıyken):
  - Sayfa aşağı kaydıkça hero'daki yazılar yukarı kayıp solar, film yavaşça yaklaşır.
  - "Nereye gidiyorsunuz?" başlığı ve "Nasıl çalışır?" kartları pencereye girerken yükselir. Kartlar kademeli gelir.
  - Hareketin zamanı kaydırmanın kendisidir. Kendi kendine oynamaz, geri kaydırınca tersine döner.
  - Her aralık öğe pencereye tamamen girince biter. Böylece en alttaki kartlar sayfanın sonunda da yarı saydam kalmaz.

### Mikro etkileşimler ve tema geçişi

- **Hover:**
  - Bir yere götüren kartlar (sefer, rota, firma fiyatı, bilet) fareyle 2 piksel yükselir.
  - Basılınca yerine oturur.
- **Düğme okları:** Gittikleri yöne kayar. **Koltuk seç** okunu sağa, ana sayfadaki **Sefer ara** okunu aşağı iter.
- **Tema geçişi:** Yeni tema, tema düğmesinden çember hâlinde açılarak yayılır (View Transitions API).
  - **`wwwroot/js/theme.js`:**
    - `beginSwitch` sayfanın o anki resmini alır, alınınca .NET'e döner.
    - `endSwitch` çemberi açar.
    - Tarayıcı desteklemiyorsa ya da hareket azaltma açıksa tema hemen değişir.
    - Bir şey takılırsa 0,4 ve 0,8 saniyelik güvenlik süreleri işi bitirir.
  - **`Ui/ThemePreference.cs`:** `IThemeStore`'a `BeginSwitchAsync` ve `EndSwitch` eklendi. JS hatası temayı bozmaz.
  - **`Layout/MainLayout.razor`:** `ToggleTheme` önce resmi bekler, sonra temayı değiştirir. Yeni tema çizilince (`OnAfterRender`) `EndSwitch` çağrılır. Geçiş sürerken gelen ikinci tıklama yok sayılır.

### Hareket azaltma

`prefers-reduced-motion` açıkken:

- Yeni animasyonlar ya yalnızca solmaya iner (`auth-*`, `total-tick`, `page-in`) ya da hiç oynamaz.
  - Hiç oynamayanlar: kaydırmaya bağlı hareketler, tema çemberi, hover yükselmesi, ok kayması.
- Giriş çerçevesinin filmi yüklenmez, durağan kare kalır.

## Uçtan uca iz: tema düğmesine basmak

1. **Tıklama:** Kullanıcı üst çubuktaki ay simgesine basar (`MudIconButton`, `Layout/MainLayout.razor`). Blazor `ToggleTheme`'i çağırır.
2. **Kilit:** `ToggleTheme` `_switchingTheme`'i işaretler. Geçiş bitene kadar ikinci tıklama yok sayılır.
3. **Eski resim:** `IThemeStore.BeginSwitchAsync` → `BrowserThemeStore` → `busTicketTheme.beginSwitch()` (JS).
   - JS, düğmenin ortasını ve en uzak köşeye olan uzaklığı ölçer.
   - Sonra `document.startViewTransition` çağrılır. Tarayıcı sayfanın o anki resmini alır, ardından güncelleme fonksiyonunu çalıştırır.
   - Güncelleme fonksiyonu `ready()` ile .NET'teki `await`'i bırakır. Kendisi `endSwitch` gelene kadar açık kalır.
4. **Yeni tema:** .NET `_mode`'u değiştirir. `Themes.Save` temayı localStorage'a yazar ve `html[data-theme]`'i değiştirir; sayfanın kendi renkleri böyle döner.
5. **Çizim:** Olay bittiği için MainLayout yeniden çizilir. `MudThemeProvider` MudBlazor'un paletini gece renklerine çevirir.
6. **Çember:**
   - `OnAfterRender` `_themeSwitched`'i görür ve `Themes.EndSwitch()` çağırır.
   - JS güncelleme fonksiyonunu bitirir. Tarayıcı yeni resmi alır.
   - `transition.ready` sonrasında yeni resmin `clip-path`'i düğmeden başlayan bir çemberden bütün ekrana 560 ms'de açılır.
   - CSS (`::view-transition-new(root)`) varsayılan çapraz solmayı kapatır.
7. **Sonraki ziyaret:** Sunucuya istek gitmez. Tema yalnızca bu tarayıcıda saklanır ve sonraki ziyarette `theme.js` ilk boyamadan önce uygular (Faz 9).

## Kararlar ve nedenleri

- **Film ana sayfadan:** Kullanıcı gerçek görüntü istiyor, çizim değil (Faz 9'daki tercih). Giriş çerçevesi ana sayfanın filmlerini ve durağan karelerini yeniden kullanır. Yeni medya indirilmedi, tema geçişi film değişimini de kapsar.
- **Düzen, bileşen değil:** Film her sayfaya ayrı konsaydı `/giris` ile `/kayit` arasında her geçişte yeniden yüklenip baştan başlardı. `AuthLayout` sayesinde yalnızca form değişir.
- **Kartsız form:** Filmle yan yana duran ikinci bir kart sayfayı kutulara bölüyordu. Formu sade bırakmak çerçeveyi tek odak yapar. Parola değiştirme sayfasında film yok, orada form yine kartta.
- **Parola listesi, kural değil:** Liste yalnızca yol gösterir; asıl karar formun doğrulaması ve sunucudur. Sunucu yalnızca uzunluk istediği için listede büyük harf ya da rakam maddesi yok.
- **Hatanın yazarken gizlenmesi:** Liste neyin eksik olduğunu zaten söylüyor. Aynı şeyi ilk harfte kırmızı yazmak kullanıcıyı daha yazmayı bitirmeden suçluyordu.
- **Pencere değil kutu genişliği:** Koltuk kartı sayfa düzenine göre daralıp genişleyebilir. Container query haritanın gerçekten sığıp sığmadığına bakar.
- **14 sıra sınırı:** En uzun izinli otobüs 30 sıra. Yan yatırılınca hiçbir ekrana sığmaz, yatay kaydırma da koltuk seçmeyi zorlaştırır.
  - 14 sıra, 2,3 rem'lik koltuklarla 44 rem'e sığan en uzun otobüstür.
  - Demo otobüsleri en çok 13 sıra.
- **Sola dönüş:** Otobüs sola dönünce şoför (Türkiye'de solda oturur) alta gelir. Kapı tarafı ve tekli koltuk düzeni gerçekteki gibi kalır. Ön taraf okuma yönünün başındadır.
- **Kaydırmaya bağlı CSS, JS değil:** `animation-timeline` ana iş parçacığında kod çalıştırmaz, kaydırmayı dinleyen bir betik gerekmez. Desteklemeyen tarayıcıda her şey yerindedir; içerik hiçbir zaman gizli kalmaz.
- **Tema geçişi için View Transitions:** Bütün sayfanın resmini tek parça olarak açmak, binlerce öğenin rengini tek tek geçirmekten hem ucuz hem tutarlıdır. MudBlazor'un ve sayfanın renkleri aynı anda değişir.
- **Tema düğmesinin simgesi dönmüyor:** Simgeyi yeniden oynatmak için düğmeyi yeniden yaratmak gerekirdi. Bu, klavyeyle basan kullanıcının odağını kaybettirirdi. Çember zaten simgeyi de açıyor.
- **Paneller sakin:** Firma ve yönetim sayfalarında yeni giriş animasyonu yok (Faz 9 kuralı).

## Eklenen paketler

Yok. Animasyonlar yalnızca CSS ve tarayıcının kendi API'leriyle yapıldı: container query, `animation-timeline`, View Transitions, Web Animations.

## Testler

Toplam 936 test, hepsi yeşil (önceki 917 + 19). Derleme uyarısız.

- **Web birim (`Web.Tests/FluidUiTests.cs`, 19 test):**
  - `SeatMapShape`:
    - 2+2 otobüste koridor bir sütundur (11 sıra, 5 sütun).
    - 1, 13 ve 14 sıra döner, 15 ve 30 sıra dönmez.
    - Koltuksuz harita dikey kalır ve 1×1 biçimini korur.
    - Dönünce 1. sütun en alt satıra, kapı tarafı en üste gelir, koridor ortada kalır. 2+1 düzende tekli koltuk şoför tarafındadır.
  - `PasswordRules`:
    - Uzunluk kuralı sözleşmedeki en kısa uzunluktur (10).
    - Tekrar alanı, yalnızca bir şey yazılınca ve harfi harfine aynıysa eşleşir; büyük-küçük harf önemlidir.
- **Tarayıcıda (seed verisiyle, http profili):**
  - **Giriş ve kayıt:**
    - 1440×900'de çerçeve, film ve cam kartlar denetlendi.
    - Girişten kayda geçince aynı `<video>` öğesi oynamayı sürdürdü (öğe yeniden yaratılmadı).
    - `autocomplete`, `spellcheck` ve `autocapitalize` gerçek `<input>`'a ulaştı.
    - Göz düğmesi alanı metne çevirdi, adı "Parolayı gizle" oldu.
    - Kısa parola yazarken hata gizliydi, çerçeve marka renginde kaldı. Alandan çıkınca "Parola 10-128 karakter olmalı." göründü.
    - Gece temasında ve 375 piksel genişlikte yerleşim denetlendi. Telefonda film yüklenmedi.
  - **Koltuk haritası:**
    - 1440 piksel genişlikte otobüs yatay durdu, lejant yanında. 1 ve 2 numaralı koltuklar sol altta, direksiyon sol altta.
    - Yaklaşık 800 piksel genişlikte (kutu 708 piksel) otobüs küçük koltuklarla yatay durdu. 14 sıralık bir ızgara 704 piksele sığdı (698 piksel).
    - 375 piksel genişlikte otobüs dikey kaldı.
    - Demo yolcuyla iki koltuk seçildi (satın alma yapılmadı). Yolcu ve ödeme kartı iki sütun oldu, toplam ₺1.080,00.
  - **Animasyonlar:**
    - Tema düğmesinde görünüm geçişi başladı, hazırlandı ve bitti. Ara karede çemberin köşede açılmakta olduğu görüldü.
    - Ana sayfada 380 piksel kaydırınca hero yazısı yaklaşık %47 saydamlıktaydı, film 1,03 kat büyümüştü.
    - Sayfanın en altında üç adım kartı tam görünürdü.
    - Sonuç sayfasında sefer kartları 0, 45 ve 90 ms gecikmeyle geldi.
    - Hover'da kart 2 piksel yükseldi, ok 3 piksel kaydı.
    - Konsolda hata yoktu.

## Varsayımlar

- **Faz numarası:** Bu iş "Faz 13" olarak numaralandı, `phase-13` etiketiyle.
- **Başlık:** Giriş sayfasının başlığı "Tekrar hoş geldiniz" oldu (eskisi "Giriş yapın"). Kayıt açıklamasında "oluşturun" yerine "açın" yazıldı, çünkü başlıkta "oluşturun" zaten geçiyor.
- **Dönme sınırları:** 44, 48 ve 60 rem; 14 sıra.
- **Uzun otobüsün sayfası:** Dikey kalan otobüs eski iki sütunlu sefer sayfasını kullanır.
- **Süreler:** Sayfa girişi 380 ms, kart listesi 420 ms (45 ms arayla), tema çemberi 560 ms. Hover'da 2 piksel yükselme, okta 3 piksel kayma.
- **Paneller:** Yeni animasyonlar yalnızca yolcu sayfalarında. Panellerde kart listesi yok, sayfa girişi zaten kapalı.

## Bilinen eksikler ve notlar

- **Tarayıcı desteği:**
  - Kaydırmaya bağlı animasyonlar `animation-timeline` destekleyen tarayıcılarda çalışır (Chrome, Edge, Safari 26). Diğerlerinde içerik hareketsiz ve yerindedir.
  - Tema çemberi View Transitions ister. Desteklemeyen tarayıcıda tema hemen değişir.
- **Geçiş sırasında film:** Tema geçişinin 0,6 saniyesinde sayfa bir resimdir; hero filmi bu sürede durur.
- **MudBlazor sınıf adlarına bağlılık:** Hatanın yazarken gizlenmesi `mud-input-error`, `mud-input-helper-text` ve `mud-input-outlined-border` sınıflarına ve MudBlazor'un `!important` kurallarına dayanır. Bir MudBlazor güncellemesinde gözden geçirilmeli.
- **Sekmeyle geçiş:** Boş parola tekrarı alanından sekmeyle geçmek "Parolayı tekrar girin" uyarısını gösterir. Bu MudBlazor'un odak kaybında doğrulama davranışıdır, değiştirilmedi.
- **Küçük koltuklar:** Tablet genişliğinde dönmüş otobüsün koltukları 2,3 rem'dir (yaklaşık 37 piksel). Telefondaki dikey haritayla aynı büyüklüktedir.
