# Faz 14 — Firma özeti

Bu faz PLAN.md'de yoktu, sonradan istendi. İstek:

> "frima yöneticisi panelinin herosunda tepedeki yazı kaymaya sebep oluyor ve frima yöneticisinin kullanıcıların gördüğü ekrana ihtiyacı yok bu sebeple bir frima yöneticisinin görmeyi isteyeceği şeyleri karşısında çıkar geri kalan gereksiz şeyleri arka plana at ve ne yapabilceğimiz ile ilgili fikirlerini sor bana bu alan ile ilgili"

Fikirler soruldu. Verilen cevaplar:

- **İlk ekran:** yeni bir firma özeti (`/firma`). Giriş, ana sayfa ve logo buraya götürür. Panelin ilk sekmesidir.
- **Yolcu içeriği:** özetin altında katlanmış bir "Yolcu görünümü" (arama ve harita).
- **Özetin içeriği:** dört bölümün hepsi.
  - Bugün ve yarın kalkacak seferler.
  - Haftanın sayıları.
  - Dikkat isteyenler.
  - Hızlı işlemler ve son kayıtlar.
- **Hesaplama:** sunucuda yeni bir özet ucu, `GET api/company/summary`. Satış, iade ve doluluk sunucuda hesaplanır.

Kapsam:

- Yeni bir uç, Application'da bir servis ve Domain'de küçük bir yardımcı eklendi.
- Veri modeli değişmedi; migration yok. Yeni paket yok.
- PLAN.md'ye dokunulmadı. Mevcut iş kuralları değişmedi.

## Kaymanın nedeni

Ana sayfanın en üstünde, hero'dan önce role göre bir uyarı çiziliyordu: "Firma yöneticisi olarak oturum açtınız…" (platform yöneticisine de benzeri).

- Uyarı oturum bilgisi gelince ekleniyordu.
- O anda hero artık sayfanın ilk çocuğu olmuyordu. `.page-shell > .intro:first-child` kuralı bu yüzden uygulanmıyordu.
- Sonuç: bütün sayfa aşağı itiliyordu. Ölçülen CLS 0,265 idi; "iyi" sınırı 0,1'dir.

Düzeltme:

- İki uyarı da kaldırıldı.
- Firma yöneticisi ana sayfayı artık hiç görmüyor; `/firma`'ya yönlendiriliyor.

İlk açılışta, oturum geri yüklenirken üç küçük kayma kaynağı daha bulundu ve giderildi:

- **Logo.** Rolüne göre bağlantı vermek için logo bir `AuthorizeView` içine alınmıştı. Oturum çözülene kadar logo hiç çizilmiyordu. Artık bu arada da (`Authorizing`) çiziliyor.
- **Tema düğmesi.** Önceden tema düğmesi hemen çiziliyordu. Hesap düğmeleri sonradan gelince düğme sola sıçrıyordu. Artık hesap düğmeleriyle birlikte, tek parça geliyor.
- **Kaydırma çubuğu.** Oturum çözülürken sayfada yalnızca ince bir yükleme çubuğu vardı. Sayfa uzayınca kaydırma çubuğu beliriyor ve bütün içerik yana kayıyordu. `html { scrollbar-gutter: stable; }` ile çubuğun yeri baştan ayrılıyor.

## Ne yapıldı

### Sunucu: `GET api/company/summary`

Yalnızca `CompanyAdmin` erişir. Firma token'dan alınır (`ICurrentUser.RequireCompanyId()`). Cevap önbelleğe alınmaz (`NoStore`).

Bütün günler İstanbul günüdür. "Bugün" `IClock`'tan hesaplanır.

| Bölüm | İçerik |
|---|---|
| `UpcomingWeek` | Bugün ile altı gün sonrası arası (yedi gün). Planlanmış sefer sayısı, koltuk toplamı, dolu koltuk, doluluk yüzdesi. İptal edilen seferler ayrıca sayılır |
| `LastSevenDays` | Bugün dahil son yedi gün. Onaylanmış satın almaların biletleri ve tutarı. Başarılı bilet iadeleri ve tutarı. Net (satış eksi iade). Başarısız iade sayısı |
| `Departures` | Henüz kalkmamış, bugün ve yarın kalkacak seferler, en yakını önce. En fazla 20; `DepartureCount` hepsini sayar. İptal edilenler durumlarıyla listede kalır |
| `Attention` | 48 saat içinde kalkacak ve doluluğu %30'un altındaki planlanmış seferler. Kalkmamış iptal seferler. Pasif otobüsler (aktif otobüs sayısıyla). Her biri en fazla 5 ve toplam sayı. Eşikler (`LowOccupancyPercent`, `DepartingSoonHours`) cevapta da döner; arayüz metni buradan yazar |

Dosyalar:

- **`Domain/Trips/Occupancy.cs`:** doluluk yüzdesi.
  - Yarımlar yukarı yuvarlanır.
  - Tamamen dolmamış sefer %100 görünmez, %99 görünür.
  - Negatif sayıda ya da koltuk sayısından fazla dolu koltukta hata verir.
- **`Application/Companies/CompanySummaryService.cs`:**
  - `CompanySummaryRules.NeedsSales`: dikkat kuralı, birim testli.
  - `CompanySummaryService`: dört bölümü sorgular.
- **`Application/Trips/CompanyTripRows.cs`:** sefer satırı projeksiyonu. `TripService`'ten çıkarıldı; özet ve sefer listesi aynı satırı (`CompanyTripDto`) kullanır.
- **`Contracts/Companies/CompanySummaryContracts.cs`:** `CompanySummaryDto` ve alt kayıtları.
- **`Api/Controllers/CompanySummaryController.cs`**

### İstemci: `/firma`

`Pages/CompanyPanel/Overview.razor`:

- **Başlık:** "Özet", firma adı ve bugünün tarihi.
- **Hızlı işlemler:** **Yeni sefer**, **Toplu sefer**, **Otobüs ekle** ve yenile düğmesi.
- **Sayılar,** iki grupta:
  - "Önümüzdeki 7 gün": sefer sayısı; doluluk, çubuk ve "3 / 12 koltuk dolu" ile.
  - "Son 7 gün": satış, iade, net. Yapılamayan iade varsa "N iade yapılamadı" yazar. Bu yazı iade kayıtlarına bağlantıdır.
- **Bugün ve yarın kalkacaklar:**
  - Güne göre gruplanır: "Bugün", "Yarın".
  - Her satırda saat, rota, plaka, süre, doluluk çubuğu ve durum bulunur.
  - Satır seferin sayfasını açar.
  - Liste kesildiyse altında "N sefer daha" bağlantısı vardır.
- **Dikkat isteyenler:**
  - "Yakında kalkacak, az dolu": turuncu; satır seferi açar.
  - "İptal edilen seferler": kırmızı; satır seferin kayıt geçmişini açar.
  - "Pasif otobüsler": plakalar otobüs sayfasına götürür.
  - Hiçbiri yoksa "Şu an dikkat isteyen bir şey yok." yazar.
- **Son işlemler:** firmanın son beş işlem kaydı, renkli bir noktayla.
  - Kayıtlar yüklenemezse yalnızca bu kart hata gösterir.
  - Özet ve kayıtlar aynı anda istenir.
- **Yolcu görünümü:**
  - En altta katlanmış durur.
  - Açılınca arama kutusu ve Türkiye haritası gelir.
  - Kapalıyken hiç çizilmez ve istek göndermez.
- **Yükleniyor ve hata durumları:** yüklenirken iskelet kartlar görünür. Hata olursa "Tekrar dene" düğmesi çıkar.

Diğer dosyalar:

- **`Management/CompanyOverview.cs`:** sayfanın saf yardımcıları.
  - Gün etiketi ("Bugün", "Yarın", "12 Aralık Cumartesi").
  - Güne göre gruplama.
  - Doluluk yüzdesi (sunucuyla aynı yuvarlama).
  - Ton: %30 altı düşük, %80 ve üstü yüksek.
  - Metinler.
- **`Layout/PanelLinks.cs`:** firma panelinin ilk sekmesi "Özet" (`firma`).
- **`Pages/Home.razor`:** uyarılar kaldırıldı. Firma yöneticisi `firma`'ya yönlendirilir; geçmişte ana sayfa kalmaz (`replace`).
- **`Layout/MainLayout.razor`:**
  - Logo firma yöneticisi için `firma`'ya, diğerleri için ana sayfaya gider.
  - Logo oturum çözülürken de çizilir.
  - Tema düğmesi hesap düğmeleriyle gelir.
- **`wwwroot/css/app.css`:** "Company overview (phase 14)" bölümü ve `scrollbar-gutter`.
  - Geniş ekranda sayılar yan yana, kalkışlar ile yan sütun iki sütundur.
  - 960 pikselin altında alt alta dizilirler.
  - 600 pikselin altında kalkış satırı iki satıra bölünür.

## Uçtan uca iz: firma yöneticisi ana sayfaya gelir

1. Tarayıcıda `/` açılır. `App.razor`'daki `AuthorizeRouteView` oturum çözülene kadar ince bir yükleme çubuğu gösterir.
   - `JwtAuthenticationStateProvider` → `SessionManager.EnsureRestoredAsync()`.
   - Saklı refresh token ile `POST api/auth/refresh` gider.
   - Bu sırada üst çubukta yalnızca logo vardır.
2. Oturum gelince `Home.razor`'un `OnInitializedAsync`'i rolü okur. Rol `CompanyAdmin` ise:
   - `_redirecting = true` olur ve hiçbir şey çizilmez.
   - `NavigationManager.NavigateTo("firma", replace: true)` çağrılır.
3. `Pages/CompanyPanel/Overview.razor` açılır (`[Authorize(Roles = CompanyAdmin)]`). `LoadAsync` iki isteği aynı anda gönderir:
   - `BusTicketApi.GetCompanySummaryAsync()` → `GET api/company/summary`.
   - `GetCompanyAuditLogsAsync(Size = 5)`.
4. API tarafında `CompanySummaryController.Get` çalışır.
   - `Policies.CompanyAdmin` rolü denetler. Yanlış rol 403, oturumsuz istek 401 alır.
   - Ardından `ICompanySummaryService.GetAsync` çağrılır.
5. `CompanySummaryService.GetAsync`:
   - `RequireCompanyId()` firmayı token'dan alır. `IClock` ve `TurkeyTime.DayRangeUtc` İstanbul günlerinin UTC sınırlarını verir.
   - **Kalkışlar:** `DepartureUtc > now` ve yarının sonundan önce olan seferler sayılır. İlk 20'si `CompanyTripRows.Query` ile otobüs, şehir ve koltuk sayılarıyla çekilir.
   - **`UpcomingWeekAsync`:** yedi günün seferlerini durum, koltuk ve dolu koltuk olarak çeker. Toplar bellekte alınır, yüzde `Occupancy.Percent`'ten gelir.
   - **`SalesAsync`:** iki sorgu yapar.
     - Biletler: bilet → satın alma → sefer üzerinden, firmanın onaylanmış satın almaları.
     - Bilet iadeleri: iade → ödeme → satın alma → sefer üzerinden.
     - Tutarlar bellekte toplanır, çünkü SQLite kuruşa çevrilmiş `decimal`'i `SUM` edemez.
   - **`AttentionAsync`:**
     - 48 saat içindeki planlanmış seferleri çeker ve `CompanySummaryRules.NeedsSales` ile süzer.
     - Kalkmamış iptal seferleri sayar.
     - Otobüsleri tipleriyle birlikte okuyup pasif olanları ayırır.
6. Cevap `CompanySummaryDto` olarak döner. Sayfa:
   - Kalkışları `CompanyOverview.ByDay` ile günlere ayırır.
   - Doluluk tonunu `CompanyOverview.Tone` ile verir.
   - Eşik metnini cevaptaki `LowOccupancyPercent` / `DepartingSoonHours`'tan yazar.

## Kararlar ve nedenleri

- **Hesap sunucuda.** İş kuralı Blazor'da olmaz (CLAUDE.md). Var olan uçlarla yapılsaydı istemci bütün seferleri, satın almaları ve iadeleri çekip toplamak zorunda kalırdı.
- **Tek uç, dört bölüm.** İlk ekran tek istekle dolar. Son kayıtlar zaten var olan audit ucundan gelir; tekrar yazılmadı.
- **Firma her zaman token'dan.** Uç parametre almaz. Başka bir firmanın özeti istenemez. Testte başka firmanın satışları görünmüyor.
- **Satış, onaylanmış satın almanın biletidir.** Bilet sonradan iptal edilse de satılmıştır; iadesi ayrıca sayılır ve net ikisinin farkıdır. Telafi iadesi (bilet kesilemeyen ödemenin iadesi) sayılmaz, çünkü ortada satış yoktur.
- **Doluluk "boş olmayan" koltuktur.** Koltuk haritasıyla aynı mantık: satılmış ya da ödeme bekleyen koltuk doludur.
- **Yönlendirme, gizleme değil.** Firma yöneticisinin ana sayfaya ihtiyacı yok. Ama yolcunun gördüğünü kontrol etmek isteyebilir. Bu yüzden arama ve harita silinmedi, özetin altında katlandı.
- **Logo role göre.** Firma yöneticisi için "ana sayfa" artık özettir. Logonun da oraya gitmesi tutarlı.
- **Kayma için tasarım değil, kaynak düzeltildi.** Uyarı başka bir yere taşınmadı, kaldırıldı. Yerine yönlendirme geldi. Üst çubuk oturum çözülmeden önce de sonra da aynı yerde durur.

## Eklenen paketler

Yok.

## Testler

| Proje | Toplam |
|---|---|
| Birim | 256 |
| Entegrasyon | 313 (6'sı yeni: `CompanySummaryTests`) |
| Web | 406 |

Hepsi yeşil, derleme uyarısız.

**Birim:**

- `OccupancyTests`: yuvarlama, %99 sınırı, boş sefer, geçersiz sayılar.
- `CompanySummaryRulesTests`:
  - Yalnızca planlanmış seferler sayılır.
  - Kalkmış seferler sayılmaz.
  - 48 saat sınırı ve %30 sınırı.

**Entegrasyon (`CompanySummaryTests`, gerçek HTTP ve geçici SQLite dosyası):**

- Oturumsuz istek 401 alır; yolcu ve platform yöneticisi 403 alır.
- Yeni firmanın özeti boştur.
- Haftanın sayıları, iptal sayısı ve bugün/yarın kalkışları doğrudur. Saat iki gün ilerletilince pencere kayar.
- Satış, yolcu iptali ve sefer iptali sonrasında satış/iade/net doğrudur. Ödeme sağlayıcısı iadeyi reddedince başarısız iade sayılır. Başka firmanın özeti boş kalır.
- Yedi günden eski satış sayılmaz (altıncı gün sayılır, yedinci gün sayılmaz).
- Dikkat isteyenler:
  - Boş ve %25 dolu seferler listelenir.
  - %33 dolu sefer ve dört gün sonraki sefer listelenmez.
  - Pasif otobüs listelenir.
  - Kalkıştan sonra sefer hem dikkat listesinden hem kalkışlardan çıkar.

**Web:**

- `CompanyOverviewTests`:
  - Gün etiketleri. 22:30 UTC Türkiye'de ertesi gündür.
  - Gruplama, yüzde, ton, metinler ve "her şey yolunda" durumu.
- `PanelLinks`: `firma` ve `/firma/` "Özet" sekmesini seçer.
- API istemcisi: özetin kendi adresinden okunduğu test edildi.

**Tarayıcıda kontrol** (kendi API'si ve web sunucusuyla, demo verisiyle):

- Firma yöneticisi girişten sonra `/firma`'ya geliyor. `/` adresi de onu `/firma`'ya götürüyor. Logo `firma`'ya bağlı.
- Özet aydınlık ve karanlık temada, 1440 piksel genişlikte ve telefon genişliğinde (375 piksel) yatay taşma olmadan çiziliyor.
- Kalkış listesi 20 satır ve "52 sefer daha" ile bitiyor.
- "Yolcu görünümü" açılınca arama ve harita geliyor.
- Çıkış yapmış ziyaretçide üst çubuk sırası ve tema düğmesi çalışıyor.

## Varsayımlar

- Platform yöneticisinin ana sayfadaki uyarısı da kaldırıldı. Aynı kaymayı yapıyordu, panele giden bir yol zaten var (2. turdan sonra logo). Platform yöneticisi yönlendirilmez, ana sayfayı görür.
- Eşikler sabit: "az dolu" %30'un altı, "yakında" 48 saat. "Yüksek doluluk" tonu %80 ve üstü; yalnızca renk içindir.
- Pencereler:
  - "Önümüzdeki 7 gün": bugün ile altı gün sonrası, bugün kalkmış olanlar dahil.
  - "Son 7 gün": altı gün öncesinin başından şu ana kadar.
  - Kalkışlar: yalnızca henüz kalkmamış olanlar.
- Liste sınırları: kalkışlarda 20, dikkat gruplarında 5. Fazlası "N sefer daha" / "N otobüs daha" bağlantısıyla gösterilir.
- Başarısız iade sayısı da cevaba eklendi (`FailedRefundCount`); yöneticinin bilmesi gereken bir durum.
- **Otobüs ekle** otobüs sayfasını açar. Yeni otobüs formu o sayfada zaten her zaman açık.
- İptal edilen seferin satırı seferin kayıt geçmişini açar. İptal edilmiş sefer düzenlenemez; neden ve ne zaman iptal edildiği kayıtta görünür.
- Yolcu görünümü varsayılan olarak kapalıdır ve kapalıyken hiç yüklenmez.
- Tema düğmesi, oturum geri yüklenirken (genelde birkaç yüz milisaniye) görünmez. Hesap düğmeleriyle birlikte gelir.

## Bilinen eksikler ve notlar

- Eşikler firma tarafından değiştirilemez.
- Özet anlık değildir. Sayfa açılınca ve **Yenile** ile yeniden okunur.
- Satış ve iade grafikle değil sayıyla gösterilir. Günlük kırılım yoktur.
- Oturum çözülmeden önceki ilk açılış kayması tarayıcıda ölçülemedi: önizleme penceresi o sırada görünür değildi ve tarayıcı sayfanın çerçeve içinde açılmasına izin vermedi. Düzeltmeler kod üzerinden yapıldı (yukarıda); son durum tarayıcıda gözle kontrol edildi.

## 2. tur: üst çubukta panel menüsü yok

İstek:

> "ekranda 2 tane frima paneli yazmasına gerek yok üsttekini kaldır ve aynı işlemi admin için de geçrekleştir"

### Neden iki kez görünüyordu

Panel sayfalarında "Firma paneli" iki kez yazıyordu:

- üst çubuktaki **Firma paneli** menüsünde (açılınca panelin bölümleri);
- sayfanın üstündeki sekme çubuğunun etiketinde ("FİRMA PANELİ").

İkisi de aynı bölümlere götürüyordu. Platform yöneticisinde de durum aynıydı: üst çubukta **Yönetim** menüsü, sayfada "YÖNETİM PANELİ" sekmeleri.

### Ne yapıldı

- **`Layout/MainLayout.razor`:** üst çubuktaki **Firma paneli** ve **Yönetim** menüleri kaldırıldı. Giriş yapmış yöneticinin üst çubuğunda artık yalnızca tema düğmesi ve hesap menüsü var. Yolcunun **Biletlerim** düğmesi değişmedi.
- **`Layout/PanelLinks.cs`:** yeni `PanelLinks.HomeFor(user)`, logonun gideceği yeri verir:
  - firma yöneticisi → `firma` (firma özeti);
  - platform yöneticisi → `yonetim/firmalar`;
  - yolcu ve ziyaretçi → ana sayfa.
- Menü gidince panele başka bir sayfadan (örneğin **Parola değiştir**) dönmenin yolu logodur. Panel sayfalarının içinde sekmeler zaten her sayfanın üstünde.

### Uçtan uca iz: platform yöneticisi logoya tıklar

1. `MainLayout.razor`'daki logo bir `AuthorizeView` içindedir. Oturum gelince `PanelLinks.HomeFor(brandUser.User)` rolü okur ve `yonetim/firmalar` döndürür.
2. Logo bu adrese bağlanır. Tıklayınca `Pages/PlatformPanel/Companies.razor` açılır (`[Authorize(Roles = PlatformAdmin)]`).
3. Sayfanın üstündeki `PanelNav` "Yönetim paneli" sekmelerini gösterir, "Firmalar" seçilidir.
4. Firmalar `GET api/admin/companies` ile gelir. Rolü sunucu denetler; logo ve sekmeler yalnızca arayüz kolaylığıdır.

### Kararlar ve nedenleri

- **Kalan, sayfadaki sekmeler.** Sekmeler bulunduğun bölümü işaretler ve tek tıkla öbürüne götürür. Menü ise bir tıklama daha ister ve bulunduğun yeri göstermez. Kaldırılan üstteki oldu, istendiği gibi.
- **Logo panele götürür.** Menü kalkınca panel dışındaki bir sayfadan panele dönmenin görünür bir yolu kalmalıydı. Firma yöneticisinin logosu ilk turda zaten firma özetine gidiyordu; platform yöneticisi için de aynısı yapıldı.
- **Platform yöneticisi ana sayfadan yönlendirilmez.** İstek yalnızca tekrarı kaldırmaktı. Platform yöneticisi `/` adresini açarsa yolcu ana sayfasını görür; logo onu panele götürür.

### Testler

- Web: `PanelLinksTests.The_logo_leads_an_admin_to_their_panel_and_everyone_else_home`, dört durum (firma yöneticisi, platform yöneticisi, yolcu, ziyaretçi).
- Bütün testler yeşil, derleme uyarısız.
- Tarayıcıda (kendi API'si ve web sunucusuyla, demo verisiyle):
  - Firma yöneticisinin üst çubuğunda yalnızca tema düğmesi ve "Demo Firma Yöneticisi" var. "Firma paneli" yalnızca sekme çubuğunda yazıyor.
  - Platform yöneticisinin üst çubuğunda yalnızca tema düğmesi ve "Platform Yöneticisi" var. Logo `/yonetim/firmalar`'a götürüyor. Sayfada yalnızca "Yönetim paneli" sekmeleri görünüyor.

### Varsayımlar

- Hesap menüsüne panel bağlantısı eklenmedi; logo yeterli görüldü.
- Telefonda da üst çubuk aynı: tema düğmesi ve hesap menüsü.

### Bilinen eksikler ve notlar

- Panele dönmek için logonun kullanıldığını ilk kez gelen bir yönetici bilmeyebilir. Panel sayfalarının dışında yönetici pek az sayfa açar (yalnızca parola değiştirme ve yolcu sayfaları).
