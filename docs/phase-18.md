# Faz 18 — Renk çeşitliliği

Bu faz PLAN.md'de yoktu, sonradan istendi. İstek:

> "sayfa genel olarak ya sadece beyaz ya sadece mor biraz renk çeşitliliği ekle"

Kapsam:

- İlk turda yalnızca Blazor istemcisinin görünümü (CSS) değişti, bir de onu denetleyen test eklendi.
- 2. turda renkler arama sonuçlarına ve sefer sayfasına taşındı. Bunun için birkaç Razor satırı ve istemcinin iki küçük sınıfı (`CompanyMark`, `TripDateCard`) değişti. Ayrıntılar "2. tur" bölümünde.
- Sunucu, sözleşmeler ve veri modeli değişmedi. Migration yok, yeni paket yok, iş kuralı değişmedi.
- PLAN.md'ye dokunulmadı.

## Tasarım okuması

Sabah teması lagün mavisi, beyaz ve pembe; gece teması siyah, koyu mor ve altın sarısıdır (Faz 9). Bu iki renk ikilisi kontrolleri ve ana eylemleri iyi işaretliyordu, ama ana sayfanın alt bölümlerinde başka renk yoktu. Faz 17'den beri bölümler kartsız, çizgilerle duruyor. Bu yüzden on bölüm üst üste aynı görünüyordu: sabahta beyaz zemin üstünde mavi simgeler, gecede mor zemin üstünde mor simgeler.

Çözüm, düğmelerin rengine dokunmadan bölümleri birbirinden ayırmak:

- **Altı yolculuk rengi:** lagün, yaprak yeşili, güneş sarısı, mercan, gül pembesi ve menekşe. Her temada ayrı değerleri var. Gecenin renkleri ışıklı ve çoğu mor değil, böylece gece de "yalnızca mor" olmaktan çıkıyor.
- **Görevler değişmedi:** marka rengi (lagün ya da lila) yine kontrollerin, vurgu rengi (pembe ya da altın) yine ana eylemlerin (Sefer ara, Hesap oluştur, satın al) rengi. Yolculuk renkleri yalnızca süsler ve bölümleri birbirinden ayırır. Bir düğme yolculuk rengi almaz.
- **Her bölümün bir tonu var** (`--tone`). Ton bölümün başlığının üstünde kısa bir hat olarak görünür: Faz 17'deki duraklı hatların küçük bir parçası, ucunda bir durak. Bölümü açan kalın çizgi de tondan biraz renk alır.
- **Liste öğeleri sırayla renk alır:** neden BusTicket'ın dört simgesi, "Nasıl çalışır?"ın üç adımı, en sık kalkılan iller, fırsat kuponları ve rota önerileri. Böylece bir satırda yan yana birkaç renk görünür ama hiçbiri tek başına bağırmaz.
- **İki bölüm zemine oturur:** neden BusTicket sıcak kum renginde, sıkça sorulan sorular serin lila renginde bir bantta durur. Gecede bunlar altın ve turkuaz rengi hafif ışıltılardır. Bantlar, Faz 17'deki canlı sayılar bandı gibi pencerenin bir kenarından öbürüne uzanır. Kart değildirler.
- **Yumuşak tonlar karıştırılır:** her renk için temada tek bir değer var. Açık zemin, ince çizgi ve renkli yazı tonu `color-mix` ile o değerden ve temanın kendi yüzey, çizgi ve yazı renginden üretilir. Bu yüzden aynı kural iki temada da doğru tonu verir.

## Ne yapıldı

Bütün değişiklik `src/BusTicket.Web/wwwroot/css/app.css` içinde:

- **Renk değerleri:** `:root` ve `html[data-theme="dark"]` bloklarına eklendi.
- **Kurallar:** dosyanın sonundaki yeni "Colour (phase 18)" bölümünde.
- **Açıklama:** dosyanın başındaki açıklamaya bir cümle eklendi.

### Renk değerleri

| Değer | Sabah | Gece |
| --- | --- | --- |
| `--hue-lagoon` | `#0a8aa0` | `#4fd1d9` |
| `--hue-leaf` | `#23924f` | `#5fd39a` |
| `--hue-sun` | `#bf7c00` | `#f7b844` |
| `--hue-coral` | `#dd5527` | `#ff8f70` |
| `--hue-rose` | `#d6408c` | `#ff7eb6` |
| `--hue-violet` | `#7b61e8` | `#b89cff` |

Bunlara ek olarak:

- **Bantlar:** `--band-warm` ve `--band-cool` iki bandın zeminidir. Sabahta açık kum ve açık lila, gecede yüzde 5–8 saydamlıkta altın ve turkuaz ışıltıdır.
- **Canlı sayılar:** `--stats-bg` bandın zeminidir. Sabahta lagünden çivit mavisine, gecede koyu turkuazdan gecenin morunu geçer. `--stats-hue-1` … `--stats-hue-4` bandın dört sayısının açık renkleridir: altın, nane, şeftali ve pembe.

### Bölümlerin tonları

| Bölüm | Ton | Ayrıca |
| --- | --- | --- |
| BusTicket'a özel fırsatlar | gül pembesi | Her kuponun üst kenarında kendi renginde 3 piksellik bir şerit var, "Otobüs" etiketi de aynı renkte. Yer tutucu gri kartlar renk almaz. |
| Otobüs yolculuğunuz için BusTicket | güneş sarısı | Sıcak kum bandında durur, bandın içindeki ince çizgiler de sarıya çalar. Dört simge sırayla lagün, yaprak, mercan ve menekşe rengindedir. |
| Seferleri satışta olan firmalar | menekşe | Firma rozetleri zaten firmanın kendi rengindeydi (Faz 9). |
| Popüler otobüs seferleri | lagün | Fare satırın üstüne gelince ok bu renge döner. |
| BusTicket'ta şu an | — | Bant iki renk arasında geçiş yapar. Her sayı ve onu ayıran dikey çizgi kendi açık rengindedir. |
| Seferlerin en sık kalktığı iller | mercan | Her il sırayla altı renkten birinin çok açık zemininde durur, sefer sayısı o rengin koyusuyla yazılır. Fare üstüne gelince renk koyulaşır. |
| Nasıl çalışır? | yaprak yeşili | Adımlar mercan, lagün ve yaprak rengindedir. Bir adımdan ötekine giden kesikli yol, çıktığı adımın renginde başlar. |
| Biletleriniz tek yerde | — | Üstteki ve alttaki çizgi menekşeden pembeye, oradan sarıya geçer. Zemin menekşeden pembeye açılır, simgenin kutusu da menekşeden pembeye geçer. |
| Sıkça sorulan sorular | menekşe | Serin lila bandında durur. Açık sorunun alt çizgisi ve oku menekşe rengindedir. |
| Rota önerileri | güneş sarısı | Fotoğraftaki yer etiketinde sırayla bir renk noktası var, en uygun fiyat da o renkle yazılır. |

### Alt bilgi

Alt bilgi bütün yolcu sayfalarında görünür:

- **Renk şeridi:** üst kenarındaki ince gri çizginin yerini altı rengin soldan sağa geçtiği 3 piksellik bir şerit aldı.
- **Sütun başlıkları:** dört sütunun başlıkları sırayla lagün, mercan, menekşe ve yaprak rengindedir.

Paneller alt bilgi göstermediği için değişmedi.

## Uçtan uca iz: gece temasında "Nasıl çalışır?"ın ikinci adımı

Bu fazda sunucuya giden bir istek yok. İz, bir rengin tarayıcıda nereden geldiğini gösterir:

1. **Tema:** Yolcu üst çubuktaki tema düğmesine basar. `js/theme.js`, `<html>` öğesine `data-theme="dark"` yazar. Seçim localStorage'da saklanır.
2. **Renk değerleri:** `app.css` içindeki `html[data-theme="dark"]` bloğu gecenin değerlerini verir. Bunlardan biri `--hue-lagoon: #4fd1d9`.
3. **Bölüm:** `Pages/Home.razor` adımları `<section class="steps home-section">` içinde çizer. Yeni kural `.home-section.steps` bölümün tonunu yaprak yeşili yapar. `.home-section__title::before` "Nasıl çalışır?" başlığının üstüne bu renkte kısa bir hat ve bir durak çizer.
4. **Adım:** İkinci `<li class="step">`, `.step:nth-child(3n + 2)` kuralıyla kendi tonunu (`--tone: var(--hue-lagoon)`) alır. Bu değer bölümün tonunun yerine geçer.
5. **Simge:** `.step__icon` simgenin rengini, iki piksellik halkasını ve tonun yüzde 14'üyle karışmış yüzey zeminini bu tondan alır: `color-mix(in srgb, var(--tone) 14%, var(--surface))`.
6. **Kesikli yol:** Adımın `::after` öğesi bir sonraki adıma giden kesikli yolu çizer. Rengi tonun yarı saydam hâlidir.
7. **Sabah teması:** Yolcu temayı yeniden değiştirince yalnızca 2. adımdaki değerler değişir (`#0a8aa0`, beyaz yüzey). 3–6. adımlardaki kurallar aynı kalır.

## Kararlar ve nedenleri

- **Renkler düğmelere değil bölümlere verildi.** Yolcu Sefer ara'yı ve Hesap oluştur'u renginden tanıyor (Faz 9). Bu renkleri çoğaltmak bu ipucunu bozardı. Yolculuk renkleri yalnızca süsler: başlık hattı, simgeler, çipler, kupon şeritleri, bantlar.
- **Gece renkleri ayrı seçildi.** Sabahın koyu tonları siyah zeminde kaybolur, gecenin ışıklı tonları da beyaz zeminde okunmaz. Her rengin iki temada ayrı değeri var. Gecede renklerin çoğu (turkuaz, yeşil, mercan, pembe) mor değil, çünkü istek "yalnızca mor"dan şikâyet ediyordu.
- **Yumuşak tonlar `color-mix` ile üretildi.** Her renk için ayrı açık zemin, çizgi ve yazı değerleri tutmak 6 renk × 3 ton × 2 tema = 36 değer demekti. Karıştırma ile 12 değer yetiyor ve iki tema kendiliğinden tutarlı kalıyor. Uygulama `color-mix`'i Faz 9'dan beri zaten kullanıyor.
- **Liste öğeleri renklerini sıralarından alır (`nth-child`).** Razor'a dokunmadan çalışır ve bir öğenin rengi bir anlam taşımaz. Firma rozetleri ise firmanın kendi rengini korur, çünkü orada renk firmayı tanıtır (Faz 9).
- **Bantlar `border-image` ile çizildi.** Faz 17'deki canlı sayılar bandı genişliği `margin-inline: calc(50% - 50vw)` ile açar. Burada bölümün kendisini genişletmek, içindeki ızgarayı ve çizgileri de genişletirdi. `border-image: … fill 0 / 0 / 0 100vw` yalnızca zemini kenardan kenara boyar. CSS'e göre bu "mürekkep taşmasıdır": sayfanın genişliğini değiştirmez, yana kaydırma çubuğu açmaz.
- **Hareket eklenmedi.** Renkler duruyor. Fare üstüne gelince değişen renkler, Faz 15'teki geçişleri kullanır. "Hareketi azalt" ayarının kuralları değişmedi.
- **Okunurluk ölçüldü.** Sabahın altı rengi beyaz zeminde en az 3:1 kontrast verir. WCAG simgeler ve işaretler için bunu ister. Yazıda kullanılan ton (il çiplerindeki sefer sayısı, kupon etiketi, alt bilgi başlıkları, rota fiyatı) rengin yüzde 60'ı ile temanın yazı renginin karışımıdır. Açık zeminde en zayıfı (güneş sarısı) bile yaklaşık 5,6:1 verir, normal yazı için gereken 4,5:1'in üstündedir. Gecenin renkleri koyu yüzeyde 7:1'in üstündedir. Canlı sayılar bandındaki büyük rakamlar bandın en açık yerinde bile 3:1'in üstündedir.

## Testler

`tests/BusTicket.Web.Tests/TripColourTests.cs` (yeni, 5 test). Paketlenen `app.css`, haritanın `turkey.json`'ı gibi testlerin yanına kopyalanır (proje dosyasında bir `None` satırı):

- **İki tema da altı rengi tanımlar.** Bir temada eksik kalan renk, o temanın işaretlerini, simgelerini ve çiplerini renksiz bırakır.
- **Her renk kendi temasının yüzeyinde en az 3:1 kontrast verir.** Temanın `--surface` değerine karşı WCAG formülüyle ölçülür.
- **İki tema aynı renk değerini paylaşmaz.**

Testin gerçekten başarısız olabildiği denendi. Derlenmiş kopyada sabahın güneş sarısı gecenin değerine (`#f7b844`) çekildiğinde iki test düştü. Mesajı "`--hue-sun #f7b844 on #ffffff in the light theme: 1,77:1`" oldu. Sonra dosya geri alındı.

Sonuç: Release derlemesi uyarısız. Bütün testler yeşil (1027, bunların 446'sı web testi).

Tarayıcıda Release derlemesiyle (kendi geçici portlarımda), 1280, 1024 ve 390 piksel genişlikte, iki temada bakıldı:

- Her bölümün tonu, iki bant, canlı sayılar, kuponlar, il çipleri, adımlar, hesap bandı ve alt bilginin şeridi beklenen renkte.
- Sayfanın kaydırılabilir genişliği pencereninkine eşit (1270'e 1270, 390'a 390). Bantlar yana taşmıyor.

## Varsayımlar

- **İlk turun kapsamı ana sayfa ve alt bilgiydi.** İstek "sayfa genel olarak" diyordu ve şikâyet edilen tek düzelik ana sayfanın alt bölümlerindeydi. Alt bilgi bütün yolcu sayfalarında olduğu için renk şeridi oralarda da görünür. Arama sonuçları ve sefer sayfası 2. turda, istek üzerine renk aldı. Bilet sayfaları ve paneller değişmedi; oralarda renk durumlardan (iade, iptal, doluluk) ve firma rozetlerinden geliyor.
- **Renklerin adları ve değerleri benim seçimim.** Altı renk, bir otobüs yolculuğunun manzaralarından seçildi: deniz, orman, güneş, gün batımı, çiçek ve alacakaranlık. Değerler kontrast ölçülerek ayarlandı. İlk seçilen sarı (`#e39b0b`) ve mercan (`#ee6a3f`) beyazda 3:1'in altında kaldığı için koyulaştırıldı.
- **Hangi bölümün hangi rengi aldığı süs içindir.** Yalnızca yan yana iki bölümün aynı renkte olmaması gözetildi. Altı renk sekiz başlıklı bölüme yetmediği için menekşe (firmalar ve sorular) ile güneş sarısı (neden BusTicket ve rota önerileri) iki kez kullanıldı. Aynı renkteki bölümler birbirinden uzakta.
- **Fırsat kuponlarının rengi sırayla gelir.** Bir kalkış şehri seçilince (çip) kuponların sırası, dolayısıyla renkleri değişebilir. Renk bir anlam taşımadığı için bu kabul edildi.

## Bilinen eksikler ve notlar

- **Bilet sayfaları ve paneller renk almadı.** Yalnızca firma rozetleri oralarda da yeni renklerdedir (2. tur). İstenirse bilet listesinde her biletin rota çizgisi de firmanın rengini alabilir.
- **Gece bantlarının ışıltısı küçük ve parlak olmayan ekranlarda zor seçilebilir.** Gecede bantları asıl ayıran, içlerindeki çizgilerin rengi ve başlık hattıdır.
- **`color-mix` gerekir.** Uygulamanın geri kalanı da ona dayanıyor. Desteklemeyen eski bir tarayıcıda karıştırılmış zeminler ve yazı tonları görünmez: simge kutuları zeminsiz kalır, sayılar yazı renginde yazılır. Sayfa bozulmaz.

## 2. tur: arama sonuçları ve sefer sayfası

İstek: ilk turun sonunda sorduğum "Aynı renkleri arama sonuçlarına ve sefer sayfasına da uygulayayım mı?" sorusuna "Evet, uygula".

### Tasarım okuması

Bu iki sayfa firmalar üzerine kurulu: her satır bir firmanın seferi, sefer sayfası bir firmanın otobüsü. Bu yüzden buradaki renk, bölümden değil firmadan gelmeli. Firma rozetleri zaten firmanın adından bir renk alıyordu (Faz 9). Ama bu renk 360 derecelik bir çemberden seçiliyordu ve üç demo firmanın üçü de mavi-mor aralığına düşüyordu (Anadolu Ekspres 244°, Karadeniz Hatları 183°, Ege Yıldızı Turizm 263°). Satırları bu renklerle boyamak, şikâyet edilen "yalnızca mavi, yalnızca mor" görünümü tekrarlardı.

Çözüm: bir firmanın rengi artık altı yolculuk renginden biri. Aynı çemberdeki açı altıya bölünerek seçiliyor, yani bir firma her sayfada ve her oturumda yine aynı rengi alıyor. Üç demo firması üç ayrı renk aldı: Anadolu Ekspres gül pembesi, Karadeniz Hatları mercan, Ege Yıldızı Turizm menekşe. Renkler, ilk turdaki gibi her temanın kendi değeriyle çizilir.

Koltukların renkleri değişmedi. Orada renk bir anlam taşır: boş, seçili, kadın yolcunun, erkek yolcunun ve yalnızca bir cinsiyete açık koltuk. Düğmeler de renklerini korudu.

### Ne yapıldı

- **Firma rengi** (`Ui/CompanyMark.cs`):
  - `TripColours`: stil dosyasındaki altı rengin adları (`lagoon` … `violet`).
  - `Colour(name)`: firmanın rengi, `TripColours[Hue(name) % 6]`. 360 altının katı olduğundan bu, adın FNV-1a özetinin altıya göre kalanıdır. `Hue` değişmedi.
  - `ToneStyle(name)`: `--tone:var(--hue-coral)` gibi satır içi stil.
- **Firma rozeti** (`Components/CompanyTag.razor`, `Components/Home/HomeCompanies.razor`, `.company__badge`):
  - Rozet `ToneStyle` ile rengini alır. Zemini, çerçevesi ve harfleri bu renkten `color-mix` ile karıştırılır.
  - Gece teması için ayrı kural gerekmedi; renk temanın yüzeyi ve yazı rengiyle karıştığı için kendiliğinden uyar.
  - Rozet her yerde değişti: ana sayfadaki firmalar, arama sonuçları, haritanın altındaki fiyat listesi, sefer sayfası, Biletlerim ve bilet ayrıntısı.
- **Arama sonuçları** (`Pages/Search.razor`):
  - Her satır (`.trip-card`) firmanın rengini `--tone` olarak alır.
  - Satırın rota çizgisi bu renkte: kalkışta dolu, varışta halka bir durak, aralarında rengin yarı tonunda bir çizgi.
  - Fareyle üstüne gelinen satırın zemini bu rengin çok açık bir tonuna döner.
  - Dolu seferin çizgisi gri kalır.
  - Başlıktaki iki şehir arasındaki ok mercan rengindedir.
- **Seferi olan günler** (`Components/TripDateStrip.razor`, `Ui/TripDateCard.cs`):
  - Hafta sonu günlerinin gün adı ("Cmt", "Paz") takvimlerdeki gibi mercan rengindedir.
  - `TripDateCard`'a `IsWeekend` ve kartın sınıflarını veren `ClassName` eklendi. Ekrandaki gün marka rengini korur.
- **Sefer sayfası** (`Pages/Trip.razor`):
  - Üstteki şerit (`.trip-hero`) firmanın rengini alır. Üst çizgisi 2 piksel kalınlığında ve bu renkte; rota çizgisi ve rozet de aynı renkte.
  - Üç başlığın solunda ana sayfadaki gibi kısa, duraklı bir hat var: "Koltuk seçin" lagün, "Yolcu bilgileri" menekşe, "Ödeme" yaprak yeşili.
  - Hat başlığın üstünde değil yanında, böylece Koltuk seçin'in yanındaki yenile düğmesi başlıkla aynı hizada kalır.

### Uçtan uca iz: Karadeniz Hatları'nın bir seferi

1. **Arama:** Yolcu Ankara → İstanbul, 12 Aralık için arar. `Pages/Search.razor` `GET api/trips` ile seferleri alır (sunucu tarafı değişmedi).
2. **Firmanın rengi:** Her satır için `CompanyMark.ToneStyle("Karadeniz Hatları")` çağrılır. Adın FNV-1a özeti 183°'yi verir. 183 mod 6 = 3, yani `TripColours[3]` = `coral`. Satır `style="--tone:var(--hue-coral)"` ile çizilir.
3. **Rozet:** Satırdaki `CompanyTag` aynı stili kendi rozetine verir. `.company__badge` harfleri rengin yüzde 62'si ile yazı rengini karıştırarak yazar, zemini rengin yüzde 14'ü ile yüzeyi karıştırarak boyar.
4. **Rota çizgisi:** `RouteLine` her zamanki gibi çizilir. `.trip-card .route__line` kuralları çizgiyi, dolu durağı ve halkayı `--tone`'dan boyar. Gece temasında `--hue-coral` `#ff8f70`, sabahta `#dd5527` olur.
5. **Sefer sayfası:** Yolcu Koltuk seç'e basar. `Pages/Trip.razor` aynı stili `.trip-hero`'ya verir. Şeridin üst çizgisi, rozet ve rota çizgisi mercan rengindedir.
6. **Başlıklar:** Altında `.trip-columns` lagün, `.checkout__people` menekşe, `.checkout__pay` yaprak tonunu tanımlar. `.panel-card__head h2::before` her başlığın solunda kendi tonunda bir hat çizer.

### Kararlar ve nedenleri

- **Firmanın rengi altı renkten seçiliyor, çemberden değil.**
  - Altı rengin her temada kontrastı ölçülmüş değerleri var (ilk tur). Çemberden seçilen bir ton, sarı ya da açık yeşile düşünce beyaz zeminde okunmayabilirdi.
  - Sayfanın bütün renkleri tek bir takımdan geliyor.
  - Bedeli: altı renk olduğu için iki firma aynı rengi alabilir. Rozetin harfleri ve firmanın adı onları yine ayırır. Çemberde de birbirine çok yakın tonlar zaten çıkıyordu (Anadolu Ekspres 244°, Ege Yıldızı 263°).
- **Seçim yine addan yapılıyor.** Hiçbir şey saklanmıyor, veri modeli değişmiyor. Firma adı değişirse rengi de değişir; bu Faz 9'dan beri böyle.
- **Koltuklar ve düğmeler renk almadı.** Koltuk haritasında renk kimin nereye oturabileceğini söyler. Ana eylem düğmeleri (Koltuk seç, satın al) vurgu renginde kalır.
- **Rota çizgisinin rengi yalnızca arama satırında ve sefer şeridinde değişti.** `RouteLine` bilet sayfalarında da kullanılıyor; oradaki çizgi istenmeyen bir değişiklik olmasın diye kurallar `.trip-card` ve `.trip-hero` ile sınırlı.
- **Hafta sonu bir anlam taşıyor.** Takvimlerde hafta sonu kırmızıyla yazılır. Bu yüzden renk sırayla değil günün kendisine göre veriliyor.

### Testler

Yeni ve değişen testler (10 yeni test):

- `CompanyMarkTests`:
  - `Colour` her zaman `Hue`'nun işaret ettiği renktir (iki örnekle, `""` → yaprak, `"a"` → gül pembesi).
  - Üç demo firması üç ayrı renk alır.
  - `ToneStyle` rengin değerini adıyla verir.
- `TripDateCardTests`:
  - Cumartesi ve pazar `date-card--weekend` alır, pazartesi ve cuma almaz.
  - Dolu bir hafta sonu günü her iki sınıfı da alır.
- `TripColourTests`: altı renk artık `CompanyMark.TripColours`'tan okunuyor. Böylece bir firmaya verilebilecek her rengin iki temada da stil dosyasında tanımlı olduğu denetleniyor.

Sonuç: Release derlemesi uyarısız. Bütün testler yeşil (1037, bunların 456'sı web testi).

Tarayıcıda Release derlemesiyle (kendi geçici portlarımda), iki temada bakıldı:

- **Arama sonuçları:** Ankara → İstanbul, 12 Aralık. Anadolu Ekspres'in satırları gül pembesi, Karadeniz Hatları'nınki mercan. Cumartesi ve pazar mercan, ekrandaki gün marka renginde. Başlıktaki ok mercan.
- **Sefer sayfası:** Karadeniz Hatları seferinde şeridin üst çizgisi, rozet ve rota mercan. Yolcu ve ödeme başlıklarını görmek için yerel, geçici veritabanında bir deneme yolcu hesabı açıldı; başlıklar sırayla lagün, menekşe ve yaprak renkli hatlarla göründü.
- **Taşma:** 1280 ve 390 piksel genişlikte sayfa yana taşmıyor.

### Varsayımlar

- **Renklerin sırası ilk turdaki sıra:** lagün, yaprak, güneş, mercan, gül, menekşe. Bu sıra hangi firmanın hangi rengi alacağını belirler. Demo firmalarına göre ayarlanmadı; yalnızca üçünün ayrı renk aldığı bir testle denetlendi.
- **Hafta sonu rengi mercan.** Takvimlerin kırmızısına en yakın yolculuk rengi.
- **Sefer sayfasındaki başlık renkleri süs içindir.** Koltuk için lagün (marka rengine yakın), yolcu için menekşe, ödeme için yaprak (onay) seçildi.
