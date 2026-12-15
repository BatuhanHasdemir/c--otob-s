# BusTicket

Otobüs bileti rezervasyon sistemi (C# dersi projesi).

- **Backend:** ASP.NET Core Web API, Clean Architecture, EF Core + SQLite.
- **Frontend:** Ayrı bir Blazor WebAssembly uygulaması (MudBlazor).
- **Kapsam:** Birden çok firma ve üç rol (`Passenger`, `CompanyAdmin`, `PlatformAdmin`).

Belgeler:

- [`PLAN.md`](PLAN.md): projenin sözleşmesi, onaylanmış kararlar
- [`docs/architecture.md`](docs/architecture.md): katmanlar ve nedenleri
- [`docs/domain-model.md`](docs/domain-model.md): ER diyagramı
- [`docs/demo.md`](docs/demo.md): arayüzün manuel demo senaryosu
- [`docs/known-issues.md`](docs/known-issues.md): bilinen eksikler ve sınırlamalar
- [`docs/degerlendirme.md`](docs/degerlendirme.md): hoca gözüyle değerlendirme, mutasyon ve kara kutu testlerinin sonuçları
- `docs/phase-N.md`: her fazın raporu

> Proje faz faz geliştirildi ve bütün fazlar tamamlandı: **Faz 0 — İskelet**, **Faz 1 — Kimlik**, **Faz 2 — Firma ve filo**, **Faz 3 — Sefer**, **Faz 4 — Satın alma**, **Faz 5 — Blazor yolcu akışı**, **Faz 6 — İptal/iade**, **Faz 7 — Yönetici arayüzü ve audit**, **Faz 8 — Cila**, **Faz 9 — Görsel yenileme**, **Faz 10 — Sefer tarihleri**, **Faz 11 — 3B Türkiye haritası ve indirimli seferler**.

## Gereksinimler

- Windows + PowerShell (komutlar PowerShell için yazılmıştır)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (10.0.100 veya üstü; `global.json` bunu sabitler)

```powershell
winget install --id Microsoft.DotNet.SDK.10 --exact
```

## İlk kurulum

Tüm komutlar depo kök klasöründe çalıştırılır.

1. HTTPS geliştirme sertifikasına güvenin. Bu adım bir kez yapılır. Windows bir onay penceresi açar, onu onaylayın:

   ```powershell
   dotnet dev-certs https --trust
   ```

2. Yerel araçları (`dotnet-ef`) geri yükleyin:

   ```powershell
   dotnet tool restore
   ```

3. Sırları ayarlayın: JWT imza anahtarı, ilk PlatformAdmin hesabı ve demo hesaplarının parolası. Ayrıntılar aşağıdaki [Sırlar](#sırlar-user-secrets) bölümünde. **İmza anahtarı olmadan API açılmaz.**

4. Derleyin. Derleme uyarısız olmalıdır, çünkü her uyarı derlemeyi kırar:

   ```powershell
   dotnet build
   ```

## Çalıştırma

API ve Web iki ayrı uygulamadır, iki ayrı PowerShell penceresinde çalıştırın.

**1. API:**

```powershell
dotnet run --project src/BusTicket.Api
```

**2. Web arayüzü:**

```powershell
dotnet run --project src/BusTicket.Web
```

| Uygulama | Adres |
|---|---|
| API Swagger arayüzü (yalnızca Development) | https://localhost:7080/swagger |
| API sağlık kontrolü | https://localhost:7080/health |
| Web arayüzü | https://localhost:7090 |

Web ana sayfasında sefer arama formu açılıyor ve **Nereden** alanında şehirler listeleniyorsa iki uygulama birbirine bağlanmıştır. API'ye ulaşılamazsa formun altında "Sunucuya ulaşılamıyor..." yazar.

**Geliştirme sertifikasına güvenmeden (yalnızca http):** İki uygulamayı `http` profiliyle başlatıp http://localhost:5090 adresini açın. Web, düz http sayfasında API'nin http adresine (`Api:HttpBaseUrl`, http://localhost:5080) gider.

```powershell
dotnet run --project src/BusTicket.Api --launch-profile http
```

```powershell
dotnet run --project src/BusTicket.Web --launch-profile http
```

### Demo verisi

API, Development ortamında açılırken boş veritabanına demo verisini kendisi yükler. Bunun için user-secrets'ta `Seed:Demo:Password` tanımlı olmalıdır (bkz. [Sırlar](#sırlar-user-secrets)). Bütün demo hesapları bu parolayı kullanır.

- **Ne zaman yüklenir:** Yalnızca Development ortamında, `Seed:Demo:Enabled` açıkken (`appsettings.Development.json` içinde açıktır) ve veritabanında hiç firma ve demo hesabı yokken, bir kez. Parola tanımlı değilse API logda bir uyarı yazar ve demo verisini atlar.
- **Nasıl yüklenir:** Veri, API'nin kullandığı domain kurallarıyla üretilir ve tek bir transaction'da yazılır. Yarıda kalırsa hiçbir şey yazılmaz. Bir HTTP isteği olmadığı için işlem kayıtlarında yapan "Sistem" görünür.
- **Demo verisini yeniden yüklemek için:** API'yi durdurun, [veritabanını silin](#veritabanı) ve API'yi yeniden başlatın. Tarihler yükleme anına göre hesaplanır.

| Firma | Firma yöneticisi | Otobüs tipleri ve otobüsler | Her gün çalışan seferler (yarından itibaren 14 gün) |
|---|---|---|---|
| Anadolu Ekspres | `firma.yonetici@example.com` | 2+1 Suit (30 koltuk): 06 ABC 101 … 06 ABC 105 | Ankara → İstanbul 08:30 (₺650) ve 23:00 (**₺590**, indirimsiz ₺650), İstanbul → Ankara 16:00 (₺650), İstanbul → Antalya 21:30 (**₺890**, indirimsiz ₺1.050), İstanbul → Eskişehir 09:00 ve Eskişehir → İstanbul 14:30 (₺380), Ankara → Antalya 22:00 ve Antalya → Ankara 12:00 (₺690) |
| Ege Yıldızı Turizm | `ege.yonetici@example.com` | 2+2 Standart (40 koltuk): 35 EGE 201 … 35 EGE 204 | İzmir → İstanbul 09:30 ve İstanbul → İzmir 22:00 (₺720), İzmir → Ankara 10:00 ve Ankara → İzmir 22:30 (₺680), İstanbul → Bursa 10:00 ve Bursa → İstanbul 14:30 (₺320), İstanbul → Çanakkale 08:00 (**₺480**, indirimsiz ₺560) ve Çanakkale → İstanbul 15:30 (₺480) |
| Karadeniz Hatları | `karadeniz.yonetici@example.com` | 2+1 Konfor (39 koltuk): 61 KRD 301, 61 KRD 302, 61 KRD 304. 2+2 Ekonomi (44 koltuk): 06 KRD 303, 55 KRD 305, 06 KRD 306 | Ankara → Trabzon 21:00 ve Trabzon → Ankara 20:00 (₺850), Ankara → İstanbul 12:00 (₺540), İstanbul → Trabzon 18:00 (₺1.150), İstanbul → Samsun 21:00 (**₺790**, indirimsiz ₺920), Ankara → Samsun 09:00 ve Samsun → Ankara 18:00 (₺560) |

**Bölgesel hatlar (Faz 12):** Ana güzergâhlarda olmayan 72 il en yakın merkeze bağlanır, böylece 81 ilin her birinden sefer kalkar ve her birine sefer gider. Her hat için bir otobüs vardır (plaka: ilin kodu, firmanın harfleri, 401'den başlayan sıra numarası, örneğin `18 ABC 401`). Otobüs her gün merkezden 07:00, 08:30, 10:00, 11:30 ya da 13:00'te (hatlar sırayla) kalkar, varıştan bir saat çeyrek sonra sonraki çeyrek saatte döner. Fiyat ₺150 ile dakika başına ₺1,10'dur, ona yuvarlanır. Her firmanın 1., 7., 13. … hattında merkezden kalkan sefer indirimlidir (indirimsiz fiyat %20 yüksek).

| Firma (otobüs tipi) | Merkez → bağlı iller (her gün gidiş ve dönüş). Kalın olanın merkezden kalkan seferi indirimlidir |
|---|---|
| Anadolu Ekspres (2+1 Suit) | Ankara → **Çankırı**, Kırıkkale, Kırşehir, Yozgat, Çorum, Aksaray, **Nevşehir**, Konya, Kayseri, Afyonkarahisar, Sivas, Adana. Konya → **Karaman**. Kayseri → Niğde, Malatya. Malatya → Elazığ. Elazığ → Tunceli. Adana → Mersin, **Osmaniye**, Hatay, Gaziantep. Gaziantep → Kilis, Kahramanmaraş, Adıyaman, **Şanlıurfa**, Diyarbakır. Diyarbakır → Mardin, Batman, Siirt, Şırnak, **Bingöl**, Muş |
| Ege Yıldızı Turizm (2+2 Standart) | İstanbul → **Kocaeli**, Sakarya, Düzce, Bolu, Yalova, Tekirdağ, **Edirne**, Kırklareli. Bursa → Bilecik, Balıkesir. İzmir → Manisa, Aydın, **Muğla**, Denizli, Uşak. Eskişehir → Kütahya. Antalya → Burdur, Isparta |
| Karadeniz Hatları (2+2 Ekonomi) | Trabzon → **Rize**, Artvin, Giresun, Gümüşhane, Bayburt, Erzurum. Samsun → **Ordu**, Amasya, Tokat, Sinop. Ankara → Kastamonu, Karabük, **Zonguldak**. Zonguldak → Bartın. Erzurum → Erzincan, Kars, Ağrı, Van. Kars → Ardahan, **Iğdır**. Van → Bitlis, Hakkari |

Toplam 87 otobüs, günde 167 sefer, 14 günde 2.338 sefer. 17 günlük sefer indirimlidir (Faz 11): ana sayfadaki haritada vurgu renginde, arama sonuçlarında üstü çizili indirimsiz fiyat ve "%N indirim" rozetiyle görünür.

| Yolcu hesabı | Biletleri |
|---|---|
| `yolcu@example.com` (Demo Yolcu) | 3 gün sonraki İzmir → İstanbul seferinde 5 ve 6 (kadın), 5 gün sonraki Ankara → Trabzon seferinde 1 (erkek) |
| `doluluk.yolcusu@example.com` | Yarınki 08:30 Ankara → İstanbul seferinde 2 (kadın), 6 ve 7 (erkek). Koltuk haritasında yan koltuk kuralını göstermek içindir |

PlatformAdmin hesabı demo verisinin parçası değildir, `Seed:PlatformAdmin:*` ayarlarından oluşturulur. Firma adları uydurmadır, e-posta adresleri örnekler için ayrılmış `example.com` alanındadır.

Arayüzde adım adım denenecekler [`docs/demo.md`](docs/demo.md) içinde.

### Web arayüzü sayfaları

| Adres | Sayfa | Kim |
|---|---|---|
| `/` | Sefer arama: Nereden, Nereye, tarih (takvim ve Bugün/Yarın) ve **Sefer ara**. İl listelerinde yalnızca seferi olan iller çıkar. Kalkış ve varış seçilince seferi olan günler de sefer sayısı ve en düşük fiyatla listelenir. Altında Türkiye haritası: kalkıştan bu haftaki varışlara yaylar (indirimliler vurgu renginde) ve en düşük fiyatlar, varış da seçilince firmaların fiyat listesi | Herkes |
| `/seferler` | Arama sonuçları. Üstteki arama kutusundan ya da gün şeridinden başka bir gün seçilebilir. O gün güzergâhta hiç doğrudan sefer yoksa aktarmalı seferler listelenir (Faz 20) | Herkes |
| `/sefer/{id}` | Koltuk haritası, yolcu bilgileri, test kartı seçimi ve satın alma | Harita herkese, satın alma yolcuya |
| `/aktarmali-satin-al/{ilk}/{ikinci}` | Aktarmalı seferin iki koltuk haritası, yolcular ve tek ödeme. Her ayak ayrı bir PNR olur | Yolcu |
| `/aktarmali-islemler/{id}` | Aktarmalı bir satın almanın durumu ve iki ayağın biletleri | Yolcu |
| `/biletlerim`, `/biletlerim/{pnr}` | Yolcunun biletleri ve tamamlanmayan işlemleri. Bilet ayrıntısında her bilet için PDF indirme ve iptal (iade tutarı onaydan önce gösterilir) | Yolcu |
| `/giris`, `/kayit` | Giriş, yolcu kaydı | Herkes |
| `/hesap/parola` | Parola değiştirme | Giriş yapmış kullanıcı |
| `/firma` | Firma özeti (Faz 14): önümüzdeki 7 günün seferleri ve doluluğu, son 7 günün satış, iade ve net tutarı, bugün ve yarın kalkacak seferler, dikkat isteyenler (48 saat içinde kalkacak ve doluluğu %30'un altında olanlar, iptal edilenler, pasif otobüsler), hızlı işlemler ve son işlem kayıtları. En altta katlanmış **Yolcu görünümü** (arama ve harita) | Firma yöneticisi |
| `/firma/seferler` | Firmanın seferleri: ekleme, düzenleme ve silme (satışı başlamamış seferde), iptal (kalkışa kadar), kayıt geçmişi | Firma yöneticisi |
| `/firma/seferler/yeni`, `/firma/seferler/{id}`, `/firma/seferler/toplu` | Tek sefer ve toplu sefer (tarih aralığı + haftanın günleri) | Firma yöneticisi |
| `/firma/otobusler` | Otobüsler: ekleme, düzenleme, pasifleştirme, silme | Firma yöneticisi |
| `/firma/otobus-tipleri`, `/firma/otobus-tipleri/yeni`, `/firma/otobus-tipleri/{id}` | Otobüs tipleri ve koltuk düzeni editörü (2+1 / 2+2 hazır düzen, koltuk ekleme/kaldırma, yan koltuk eşleme, numaralama) | Firma yöneticisi |
| `/firma/kayitlar` | Firmanın işlem kayıtları (audit) | Firma yöneticisi |
| `/yonetim/firmalar`, `/yonetim/firmalar/{id}` | Firmalar ve firma yöneticileri: ekleme, ad değiştirme, aktifleştirme/pasifleştirme | Platform yöneticisi |
| `/yonetim/kayitlar` | Bütün firmaların işlem kayıtları, firma filtresiyle | Platform yöneticisi |

- Oturum: access token yalnızca bellekte tutulur. Sayfa yenilenince oturumun sürmesi için tarayıcının localStorage'ında yalnızca refresh token (`busticket.refreshToken`) saklanır. Çıkışta silinir.
- Panellerin bölümleri her panel sayfasının üstündeki sekmelerdedir; üst çubukta ayrıca bir panel menüsü yoktur (Faz 14, 2. tur). Logo firma yöneticisini firma özetine, platform yöneticisini firmalar sayfasına, diğerlerini ana sayfaya götürür. Bunlar yalnızca arayüz kolaylığıdır. Yetkiyi ve firmayı her istekte sunucu denetler.
- Firma yöneticisinin ilk ekranı firma özetidir (Faz 14). Girişten sonra, ana sayfaya gelince ve logoya tıklayınca `/firma` açılır. Yolcunun ana sayfası ona gösterilmez; arama ve harita özetin altında katlanmış durur ve yalnızca açılınca yüklenir.
- Sayfa ilk açılırken, kayıtlı oturum geri yüklenene kadar logo yerinde kalır. Tema düğmesi hesap düğmeleriyle birlikte gelir ve kaydırma çubuğunun yeri baştan ayrılır. Böylece üst çubuk ve içerik yerinden kaymaz.
- Dar ekranlarda (600 pikselden dar) tablolar her satırı "başlık: değer" satırlarından oluşan bir kart olarak gösterir. Giriş yapmış kullanıcının üst çubuk düğmelerinde yalnızca simge görünür, ekran okuyucu düğmenin adını okumaya devam eder. Giriş yapmamış ziyaretçi telefonda da **Giriş yap** ve **Hesap oluştur** yazılarını görür.
- Görünüm: iki tema var. Sabah (aydınlık, varsayılan) lagün mavisi, beyaz ve pembedir. Gece (karanlık) siyah, koyu mor ve altın sarısıdır. Üst çubuktaki düğmeyle değiştirilir, seçim tarayıcının localStorage'ında (`busticket.theme`) saklanır.
- Üst çubuk yarı saydam, buzlu bir camdır ve sayfa kaydırılınca yerinde kalır. Ana sayfanın en üstünde tamamen şeffaftır, hero'nun videosu arkasından devam eder.
- Ana sayfa bütün ekranı kaplayan bir hero ile açılır. Arkada her tema için üç kısa, sessiz video sırayla, yumuşak geçişle oynar: sabahta turkuaz kıyıda kıvrılan bir yol, gecede turuncu sokak lambalarıyla aydınlanan, bir köprünün altından geçen otoyol. Önünde kısa yazılar sırayla gelir. Tema değişince videolar yumuşakça birbirine geçer. **Sefer ara** düğmesi hemen alttaki arama alanına kaydırır.
- Yalnızca açık temanın videosu indirilir. Hero ekrandan çıkınca video durur. "Hareketi azalt" ya da veri tasarrufu açıksa video hiç yüklenmez, yerinde durağan bir kare görünür.
- Arama kutusu (Faz 12): **Nereden** listesinde yalnızca satışta seferi olan kalkış illeri, **Nereye** listesinde yalnızca varış illeri çıkar. Biri seçilince öbürü yalnızca ona bağlı illere iner; önce varış seçilirse kalkış listesi süzülür. Satıştaki rotalar yüklenemezse listeler boş kalır ve bunu yazar, seferi olmayan bir il hiçbir durumda listelenmez. Seçili ilin yanındaki yuvarlak × alanı temizler. Yanında seçili tarihi gösteren **Tarih** alanı (tıklanınca takvim açılır, seferi olan günler yeşil noktayla işaretlidir), **Bugün** ve **Yarın** düğmeleri ve **Sefer ara** durur. Tarih varsayılan olarak bugündür.
- Aktarmalı seferler (Faz 20): ayrı bir sekme ya da sayfa yoktur. Seçilen gün güzergâhta hiç doğrudan sefer yoksa (dolu seferler de sayılır) arama sonuçları aktarmalı seferleri listeler: aktarma noktasına giden ve oradan kalkan iki sefer, tek ödemeyle. Aktarmada en az 30 dakika, en çok 24 saat 29 dakika beklenir: akşam aktarma şehrine varıp ertesi gün devam eden yolculuklar da çıkar (İstanbul → Ankara → Kırşehir gibi) ve her gün kalkan bir devam seferi tam bir kez yakalanır. İki seferde de boş koltuk olmalıdır. Listenin üstündeki not bunu anlatır, satırlar varış saatine göre sıralıdır. İl listelerinde yalnızca aktarmayla ulaşılan iller "aktarmalı" etiketiyle çıkar. Gün şeridinde ve takvimde yalnızca aktarmalı seferi olan günler menekşe renkle işaretlidir ("2 aktarmalı").
- Hero'nun altında, arama kutusunun hemen altında eğik, kalın bir Türkiye haritası durur (Faz 11). 81 ilin sınırları görünür. Kalkış şehri **Nereden** alanından ya da haritada ile tıklanarak seçilir. Kalkış iline (ya da "Kalkış" etiketine) yeniden tıklamak seçimi kaldırır. Seçilince kalkıştan bu hafta (bugün ve sonraki altı gün) boş koltuklu seferi olan her şehre yükselen bir yay çizilir, ucunda şehir ve en düşük fiyat yazar. Haftada indirimli seferi olan rotalar sabahta pembe, gecede altındır. Varış da seçilince yalnızca o rota kalır ve altında firmaların fiyat listesi görünür. Her firma satırı en uygun seferin gününü açar. Harita ekran okuyucudan gizlidir, aynı bilgiler ve seçimler haritanın altındaki listededir.
- Giriş ve kayıt (Faz 13): solda form, sağda ana sayfanın filmi yuvarlak bir çerçevede. İki sayfa arasında geçerken film kesilmez. Parola alanlarında göz düğmesi var; yeni parolanın altındaki liste ("En az 10 karakter", "İki parola aynı") yazdıkça işaretlenir. Telefonda çerçeve formun üstünde kısa bir şerittir ve film yüklenmez.
- Koltuk haritası (Faz 13): geniş ekranda otobüs yatay durur (ön taraf solda, şoför tarafı altta), yolcu ve ödeme bölümü altında iki sütundur. Karar haritanın kutusunun genişliğine göre verilir (container query). Telefonda ve 14 sıradan uzun otobüslerde harita dikeydir.
- Hareket (Faz 13): yolcu sayfalarının blokları ve kart listeleri sırayla gelir. Ana sayfada kaydırınca hero yazısı solar, bölümler pencereye girerken yükselir (destekleyen tarayıcıda). Bir yere götüren biletler ve fırsat kartları fareyle hafifçe yükselir; listelerin satırları yerinde kalıp hafifçe renklenir. Tema, düğmeden çember hâlinde açılarak değişir. Basılan düğme, açılan menü, seçilen koltuk ve ödeme sonrası başarı şeridi de hareket eder. "Hareketi azalt" açıkken yalnızca solmalar kalır. Ek paket ya da web fontu yoktur.
- Panellerde hareket (Faz 16): firma ve yönetim panellerinde sekme vurgusu bir sekmeden ötekine kayar. İçerik kısa ve sade bir hareketle gelir, tablo satırları sırayla belirir, sonradan eklenen satır tek başına gelir. Firma özetinde bölümler okuma sırasıyla gelir, doluluk çubukları dolar, **Yenile** sonrası yalnızca değişen sayılar yerine kayar. Düzenlenen otobüsün satırı ve formu aynı renkle işaretlenir. Hareketler kısadır ve hiçbir düğmeyi bekletmez.
- Çizgili düzen (Faz 17): sayfalar kutulardan değil, birbirine bağlanan çizgilerden kurulur. Bir bölüm kalın bir çizgiyle başlar, satırlar ince çizgilerle ayrılır, sütunları ayıran dikey çizgi üstteki ve alttaki çizgilere değer. Sırayla olan şeyler duraklı bir hatta dizilir: firma özetinde bugünün ve yarının kalkışları ile son işlemler, ana sayfada "Nasıl çalışır?" adımları ve haritanın altındaki rotalar, arama sonuçlarında seferi olan günler. Sekmelerin vurgusu, alttaki çizgiye oturan bir alt çizgidir ve bir sekmeden ötekine kayar. Kart olarak yalnızca gerçek nesneler kalır: e-bilet ve bilet listesi, fırsat kuponları, rota önerilerinin fotoğrafları, arama kutusu, harita, giriş ve kayıt çerçevesi, menüler ve pencereler.
- Renkler (Faz 18): ana sayfanın alt bölümleri artık tek renk değil. Altı yolculuk rengi var: lagün, yaprak yeşili, güneş sarısı, mercan, gül pembesi ve menekşe. Her temada ayrı değerleri var, gecede çoğu mor değil. Her bölümün başlığının üstünde kendi renginde kısa bir hat durur. Simgeler, adımlar, il çipleri, fırsat kuponları ve rota önerileri sırayla bu renkleri alır. "Neden BusTicket" sıcak, "Sıkça sorulan sorular" serin renkli bir bantta durur. Canlı sayılar iki renk arasında geçen bir bantta, her sayı kendi renginde yazılır. Yolcu sayfalarının alt bilgisi altı rengin şeridiyle açılır. 2. turda her firmanın rengi de bu altı renkten biri oldu: rozeti her sayfada, arama sonuçlarındaki satırının ve sefer sayfasındaki şeridin rota çizgisi o renkte. Seferi olan günlerde cumartesi ve pazar mercan rengindedir, sefer sayfasının başlıkları renkli kısa hatlarla açılır. Düğmeler ve koltuklar eski renklerini korur: kontroller marka renginde, ana eylemler vurgu renginde, koltuklar durumlarının renginde.
- Ana sayfanın arama ve haritanın altındaki bölümleri (Faz 15, obilet'in ana sayfasından yalnızca otobüs için uyarlandı):
  - **BusTicket'a özel fırsatlar:** firmaların indirimli seferleri, firma ve güzergâh başına bir kart (indirim oranı, liste fiyatı ve fiyat, son indirimli gün). Kartlar yana kayan bir satırdadır; çipler kalkış iline göre süzer. Kart, en iyi indirimli günün arama sonuçlarını açar.
  - **Otobüs yolculuğunuz için BusTicket:** platformun yaptığı dört şey.
  - **Seferleri satışta olan firmalar**, **Popüler otobüs seferleri** (en çok seferi olan güzergâhlar ve en düşük fiyatları) ve **BusTicket'ta şu an** (firma, il, güzergâh ve satıştaki sefer sayısı).
  - **Seferlerin en sık kalktığı iller:** bir ile dokununca arama kutusu ve harita o kalkışa geçer.
  - **Nasıl çalışır?**, hesap bandı (**Hesap oluştur** / **Giriş yap**, yolcuya **Biletlerim**) ve **Sıkça sorulan sorular** (firmalar ve iade oranları API'den gelir).
  - **Rota önerileri:** Kapadokya, Uzungöl, Kaleiçi ve Bodrum fotoğraflarıyla, oraya satışta olan en ucuz sefer. **Seferlere bak** rotayı arama kutusuna yazar.
  - Bütün bölümler tek istekle (`GET /api/trips/highlights`) dolar ve 5 dakika önbellekte tutulur. API'ye ulaşılamazsa fırsatların yerinde bir not görünür, sayfanın geri kalanı çalışır.
- Alt bilgi (Faz 15): yolcu sayfalarının altında bölüm bağlantıları, hesap bağlantıları, popüler seferler ve firmalar ile "ders projesi" satırı. Başka bir sayfadan bir bölüme (`/#sss` gibi) gidilebilir. Firma ve yönetim panellerinde alt bilgi yoktur.

### Görseller

Hero videoları [Pexels](https://www.pexels.com)'ten alındı. [Pexels Lisansı](https://www.pexels.com/license/) ücretsiz kullanıma ve düzenlemeye izin verir, kaynak belirtmek zorunlu değildir. Videolar web için küçültüldü (1280×720, sessiz; sabah 30 fps, gece 24 fps) ve her birinden durağan bir kare çıkarıldı. Gece videosu göz yormasın diye hızlandırılmış değil, gerçek zamanlı ve yavaş ilerleyen bir drone çekimidir. Dosyalar `src/BusTicket.Web/wwwroot/media/` içindedir.

| Dosya | Kaynak | Çeken |
|---|---|---|
| `hero-day.mp4`, `hero-day.jpg` | [Aerial View of Curvy Coastal Road and Beach](https://www.pexels.com/video/aerial-view-of-curvy-coastal-road-and-beach-29525846/) | Kenan Turguç |
| `hero-night.mp4`, `hero-night.jpg` | [Drone Shot of the Highway at Night](https://www.pexels.com/video/drone-shot-of-the-highway-at-night-4062950/) | K (@kelly) |
| `hero-day-2.mp4` | [Stunning Aerial View of Kaputaş Beach and Roadway](https://www.pexels.com/video/stunning-aerial-view-of-kaputas-beach-and-roadway-29525840/) | Kenan Turguç |
| `hero-day-3.mp4` | [Scenic Coastal Drive in Kaş, Turkey](https://www.pexels.com/video/scenic-coastal-drive-in-kas-turkey-aerial-view-33200181/) | Kenan Turguç |
| `hero-night-2.mp4` | [Drone Shot of the Highway at Night](https://www.pexels.com/video/drone-shot-of-the-highway-at-night-4062948/) | K (@kelly) |
| `hero-night-3.mp4` | [Vehicles Passing by the Expressway at Night](https://www.pexels.com/video/vehicles-passing-by-the-expressway-at-night-4062951/) | K (@kelly) |

Rota önerilerinin fotoğrafları (Faz 15) da [Pexels](https://www.pexels.com)'tendir ve aynı lisansla kullanılır. 1200×800 JPEG olarak `src/BusTicket.Web/wwwroot/media/ideas/` içindedir; her kartta fotoğrafçının adı yazar.

| Dosya | Kaynak | Çeken |
|---|---|---|
| `kapadokya.jpg` | [Pexels 30370450](https://www.pexels.com/photo/30370450/) | Sena |
| `uzungol.jpg` | [Pexels 9508338](https://www.pexels.com/photo/9508338/) | Abdulrhman Alkady |
| `antalya.jpg` | [Pexels 35389856](https://www.pexels.com/photo/35389856/) | Elaine Krige |
| `bodrum.jpg` | [Pexels 33135680](https://www.pexels.com/photo/33135680/) | Ugur Gurtekin |

Haritanın il sınırları [Natural Earth](https://www.naturalearthdata.com)'ün 1:10m "Admin 1 – States, Provinces" verisinden alındı. Natural Earth verisi kamu malıdır, kaynak belirtmek zorunlu değildir. Veri `tools/TurkeyMap/build-turkey-map.cs` ile Türkiye'nin 81 iline indirgenip sadeleştirildi ve `src/BusTicket.Web/wwwroot/data/turkey.json` (67 KiB) olarak kaydedildi. Yeniden üretmek için GeoJSON dosyasını indirip:

```powershell
dotnet run tools/TurkeyMap/build-turkey-map.cs -- ne_10m_admin_1_states_provinces.geojson src/BusTicket.Web/wwwroot/data/turkey.json
```

## Veritabanı

- SQLite dosyası `src/BusTicket.Api/App_Data/busticket.db` konumundadır ve git'e girmez.
- API her açılışta bekleyen migration'ları otomatik uygular.
- Veritabanını sıfırlamak için API'yi durdurun ve dosyayı silin:

  ```powershell
  Remove-Item -Recurse -Force src/BusTicket.Api/App_Data
  ```

- Yeni bir migration eklemek için (model değiştiğinde):

  ```powershell
  dotnet ef migrations add <MigrationAdi> --project src/BusTicket.Infrastructure --startup-project src/BusTicket.Api --output-dir Persistence/Migrations
  ```

## Testler

```powershell
dotnet test
```

- **Birim testleri** (`tests/BusTicket.UnitTests`): Domain ve Application katmanını test eder.
- **Entegrasyon testleri** (`tests/BusTicket.IntegrationTests`): API'yi gerçek HTTP hattıyla ve geçici klasördeki gerçek bir SQLite dosyasıyla çalıştırır. In-memory veritabanı kullanılmaz.
- **Web testleri** (`tests/BusTicket.Web.Tests`): Blazor istemcisinin bileşen dışındaki mantığını test eder: oturum yenileme, 401 sonrası tekrar, idempotency anahtarı, koltuk seçimi, bilet iptali ve PDF düğmelerinin kuralları ve metinleri, koltuk düzeni editörü (ürettiği her düzen sunucunun doğrulamasından geçer), sefer formları, işlem kayıtlarının Türkçe metni, hata mesajları, biçimlendirme, haritanın izdüşümü, yayları, etiket yerleşimi ve gerçek harita verisi. Blazor arayüzü için otomatik test yoktur, arayüz [`docs/demo.md`](docs/demo.md) ile elle denenir.

Tek bir projeyi çalıştırmak için:

```powershell
dotnet test --project tests/BusTicket.Web.Tests
```

### Kara kutu ve mutasyon testleri

`tests/scripts` içindeki iki PowerShell betiği test paketini dışarıdan sınar. Sonuçları ve nasıl çalıştıkları [`docs/degerlendirme.md`](docs/degerlendirme.md) içinde.

- **Kara kutu testi:** Çalışan API'ye bir istemci gibi 32 HTTP isteği gönderir: roller, başkasının verisi, satın alma kuralları, aynı koltuğa 20 eşzamanlı istek, idempotency, ödeme hataları, iptal, refresh token tekrarı ve hız sınırı. API demo verisiyle `http` profilinde çalışıyor olmalıdır. Betik bir rezervasyon açıp iptal eder ve giriş hız sınırını bir dakikalığına doldurur, bu yüzden yalnızca yerel API'ye karşı çalışır. Demo parolasını `-DemoPassword` parametresinden, `BUSTICKET_DEMO_PASSWORD` ortam değişkeninden ya da user-secrets'taki `Seed:Demo:Password` anahtarından okur.

  ```powershell
  .\tests\scripts\Invoke-BlackBoxTests.ps1
  ```

- **Mutasyon testi:** Altı önemli kuralı (write skew, iki erişim denetimi, iade sınırı, yan koltuk kuralı, refresh token tekrarında oturum ailesinin iptali) sırayla bilerek bozar ve her birinde en az bir testin kırıldığını doğrular. Dosyaları bayt bayt geri yükler, derlemeyi `artifacts/mutation` klasörüne yapar. Birkaç dakika sürer. API `dotnet run` ya da `dotnet watch` ile çalışırken başlatılmamalıdır.

  ```powershell
  .\tests\scripts\Invoke-MutationTests.ps1
  ```

## Sırlar (user-secrets)

JWT imza anahtarı ve ilk `PlatformAdmin` parolası gibi sırlar **repoya yazılmaz**. Geliştirmede .NET user-secrets, diğer ortamlarda ortam değişkenleri kullanılır. API projesinde user-secrets zaten etkin (`UserSecretsId`).

| Anahtar | Zorunlu mu? | Açıklama |
|---|---|---|
| `Jwt:SigningKey` | Evet | En az 32 baytlık rastgele değer. Yoksa API açılmaz. |
| `Seed:PlatformAdmin:Email` | Önerilir | İlk PlatformAdmin hesabının e-postası |
| `Seed:PlatformAdmin:Password` | Önerilir | İlk PlatformAdmin parolası, en az 10 karakter |
| `Seed:Demo:Password` | Demo için | Development'ta yüklenen bütün demo hesaplarının parolası, en az 10 karakter. Yoksa demo verisi yüklenmez |

**1. JWT imza anahtarı.** Rastgele bir anahtar üretip kaydeder, anahtarı ekrana yazmaz:

```powershell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($b)) --project src/BusTicket.Api; Remove-Variable b
```

**2. İlk PlatformAdmin hesabı.** API her açılışta bu e-postayla bir hesap var mı diye bakar. Yoksa hesabı oluşturur. Varsa hesaba dokunmaz, parolasını da değiştirmez. Bu iki ayar boş bırakılırsa PlatformAdmin oluşturulmaz, logda bir uyarı görünür.

```powershell
dotnet user-secrets set "Seed:PlatformAdmin:Email" "admin@ornek.com" --project src/BusTicket.Api
```

Parolayı komut geçmişine düşmemesi için ekrandan okutarak kaydedin:

```powershell
$p = Read-Host "PlatformAdmin parolası"; dotnet user-secrets set "Seed:PlatformAdmin:Password" $p --project src/BusTicket.Api; Remove-Variable p
```

**3. Demo hesaplarının parolası.** Firma yöneticileri ve örnek yolcular bu parolayla giriş yapar. Bu ayar veritabanı boşken API ilk açıldığında kullanılır. Sonradan değiştirmek, var olan demo hesaplarının parolasını değiştirmez.

```powershell
$p = Read-Host "Demo hesaplarının parolası"; dotnet user-secrets set "Seed:Demo:Password" $p --project src/BusTicket.Api; Remove-Variable p
```

Kayıtlı sırların anahtarlarını görmek için aşağıdaki komutu kullanın. Dikkat: değerleri de ekrana yazar.

```powershell
dotnet user-secrets list --project src/BusTicket.Api
```

Aynı değerleri ortam değişkeniyle vermek için `:` yerine çift alt çizgi (`__`) kullanılır. Örneğin `Jwt__SigningKey`, `Seed__PlatformAdmin__Email`. Bu yalnızca açık olan PowerShell oturumunda geçerlidir.

## API uçları

Tüm uçların ayrıntısı Development ortamında Swagger arayüzündedir (https://localhost:7080/swagger). Korumalı uçları denemek için:

1. `POST /api/auth/login` ile giriş yapın ve cevaptaki `accessToken` değerini kopyalayın.
2. Sağ üstteki **Authorize** düğmesine tıklayıp token'ı yapıştırın. Başına `Bearer` yazmanıza gerek yok.

**Kimlik**

| Uç | Kim | Açıklama |
|---|---|---|
| `POST /api/auth/register` | Herkes | Yolcu (`Passenger`) hesabı açar ve oturum başlatır (201) |
| `POST /api/auth/login` | Herkes | E-posta + parola ile giriş. 5 hatalı denemede hesap 10 dk kilitlenir |
| `POST /api/auth/refresh` | Herkes (refresh token ile) | Token'ları yeniler. Eski refresh token geçersiz olur |
| `POST /api/auth/logout` | Herkes (refresh token ile) | Oturumu sonlandırır (204) |
| `POST /api/auth/change-password` | Giriş yapmış kullanıcı | Parolayı değiştirir, tüm oturumları kapatır, yeni oturum döner |

- Access token 15 dakika, refresh token 14 gün geçerlidir.
- Kimlik uçlarında IP başına dakikada 10 istek sınırı vardır. Sınır aşılırsa 429 döner.

**Platform yönetimi (PlatformAdmin)**

| Uç | Açıklama |
|---|---|
| `GET /api/admin/companies`, `GET /api/admin/companies/{id}` | Firmaları listeler / gösterir |
| `POST /api/admin/companies` | Firma oluşturur. Ad büyük/küçük harf duyarsız tekildir |
| `PUT /api/admin/companies/{id}` | Adı ve aktifliği değiştirir. Pasif firma kapanır: admin'leri giriş yapamaz, oturumları iptal edilir |
| `GET /api/admin/companies/{id}/admins` | Firmanın admin'lerini listeler |
| `POST /api/admin/companies/{id}/admins` | CompanyAdmin hesabı açar. İlk parolayı PlatformAdmin belirler, admin sonra değiştirebilir |
| `POST /api/admin/companies/{id}/admins/{userId}/deactivate` / `activate` | Admin'i pasifleştirir (oturumları hemen kapanır) ya da yeniden etkinleştirir |

**Firma yönetimi (CompanyAdmin, yalnızca kendi firması)**

| Uç | Açıklama |
|---|---|
| `GET /api/company/summary` | Firma özeti (Faz 14). Önümüzdeki 7 gün: planlanmış sefer, koltuk, satılmış koltuk, doluluk, iptal sayısı. Son 7 gün: satılan bilet ve tutarı, yapılan iadeler ve tutarı, net, yapılamayan iade sayısı. Bugün ve yarın kalkacak en fazla 20 sefer ve toplam sayı. Dikkat isteyenler: 48 saat içinde kalkacak ve doluluğu %30'un altındaki seferler, kalkmamış iptal seferler, pasif otobüsler (her biri en fazla 5 ve toplam sayı). Günler İstanbul'a göredir |
| `GET/POST /api/company/bus-types`, `GET/PUT/DELETE /api/company/bus-types/{id}` | Otobüs tipleri ve koltuk şablonları. Kullanılan tip silinemez |
| `GET/POST /api/company/buses`, `GET/PUT/DELETE /api/company/buses/{id}` | Otobüsler. Plaka normalize edilir (`34 abc 123` → `34 ABC 123`) ve tüm sistemde tekildir. Seferi olan otobüs silinemez, pasifleştirilir |
| `GET /api/company/trips`, `GET /api/company/trips/{id}` | Firmanın seferleri. İstanbul tarihine göre filtrelenir ve sayfalanır |
| `POST /api/company/trips` | Tek sefer. Kalkış İstanbul tarihi ve saatiyle (`"departureDate": "2027-01-04"`, `"localDepartureTime": "09:30"`), süre dakika olarak girilir. İsteğe bağlı `listPrice` (Faz 11): indirimsiz fiyat, `price`'tan yüksek olmalı. Varsa sefer indirimli görünür, bilet yine `price`'a satılır |
| `POST /api/company/trips/bulk` | Toplu sefer: seçilen haftanın günlerinde (`["Monday","Friday"]`), en fazla 90 günlük aralıkta. Hepsi ya da hiçbiri: otobüs çakışmasında hiç sefer oluşmaz ve çakışan tarihler döner |
| `PUT /api/company/trips/{id}`, `DELETE /api/company/trips/{id}` | Yalnızca hiç koltuğu alınmamış sefer için. Düzenlemede koltuklar yeni otobüse göre yeniden kopyalanır |
| `POST /api/company/trips/{id}/cancel` | Seferi iptal eder. Geçerli biletlerin hepsi iptal edilir ve ücretlerinin %100'ü iade edilir. Cevap: iptal edilen bilet sayısı, iade toplamı, başarısız iade sayısı. Kalkmış sefer 422 `trip_departed`, zaten iptal edilmiş sefer 409 `trip_already_cancelled` |

**Herkese açık (giriş gerekmez)**

| Uç | Açıklama |
|---|---|
| `GET /api/cities` | 81 il, Türkçe alfabe sırasıyla. `id` ilin plaka kodudur |
| `GET /api/trips?originCityId=34&destinationCityId=6&date=2027-01-04&page=1&size=20` | Sefer arama. `date` bir İstanbul günüdür. Yalnızca aktif firmaların, kalkışı gelecekte olan seferleri gelir, en erken kalkış önce. `size` en fazla 50 |
| `GET /api/journeys?originCityId=35&destinationCityId=61&date=2027-01-04&page=1&size=20` | Arama sonuçları sayfasının araması (Faz 20), sorgusu `GET /api/trips` ile aynı. `kind` `Direct` ise `trips` o günün doğrudan seferleridir, dolular dahil. O gün güzergâhta hiç doğrudan sefer yoksa `kind` `Connecting` olur ve `connections` aktarmalı seferleri taşır: ilk seferi o gün kalkan, aktarması 30 dakika ile 24 saat 29 dakika arasında süren, iki seferinde de boş koltuk olan yolculuklar, en erken varış önce. Her biri için `firstLeg`, `secondLeg`, `transferWaitMinutes`, `totalDurationMinutes` ve `totalPricePerPassenger`. Yalnızca `kind`'ın söylediği liste doldurulur ve sayfalanır. Eşleştirilecek sefer çok fazlaysa 422 `connecting_search_limit` |
| `GET /api/trips/dates?originCityId=34&destinationCityId=6&from=2027-01-04&days=30` | Güzergâhın seferi olan günleri (Faz 10). Aramayla aynı kural: aktif firma, iptal edilmemiş, kalkışı gelecekte. Her gün için `date` (İstanbul günü), `tripCount`, `lowestPrice` ve `availableSeatCount` (o günün seferlerindeki boş koltuklar; 0 ise hepsi dolu). Seferi olmayan gün listelenmez. Doğrudan seferi olan günlerin `kind`'ı `Direct`'tir. Doğrudan seferi olmayan ama aktarmalı seferi olan gün de listelenir (Faz 20): `kind` `Connecting`, `tripCount` aktarmalı sefer sayısı, `lowestPrice` en ucuzunun kişi başı toplamı, `availableSeatCount` bir aktarmalı seferde alınabilecek en çok koltuk. `from` verilmezse bugün, `days` 1–60, varsayılan 30 |
| `GET /api/trips/connections` | Satıştaki rotalar (Faz 12): seferi olan her kalkış ili için `originCityId` ve seferlerinin gittiği `destinationCityIds`. Aramayla aynı kural, gün sınırı yok, dolu seferler de sayılır. `connectingDestinationCityIds` (Faz 20): hiçbir seferin gitmediği, ama boş koltuklu iki seferle aktarmalı gidilebilen iller. Arama kutusu il listelerini bununla süzer |
| `GET /api/trips/routes?originCityId=34` | Kalkışın bu haftaki varışları (Faz 11). Hafta bugün ve sonraki altı gündür (İstanbul günü). Yalnızca en az bir boş koltuğu olan, aramayla aynı kurala uyan seferler sayılır. Cevap `from`, `to` ve her varış için `destinationCityId`, `destinationCityName`, `tripCount`, `availableSeatCount`, `lowestPrice`, `listPrice` (en ucuz seferin indirimsiz fiyatı, yoksa `null`) ve `discountedTripCount`. En ucuz varış önce |
| `GET /api/trips/offers?originCityId=34&destinationCityId=6` | Rotanın bu haftaki fiyat listesi (Faz 11): firma başına `companyName`, `tripCount`, `availableSeatCount`, `lowestPrice`, `listPrice`, `lowestPriceDepartureUtc` (en ucuz seferin kalkışı) ve `discountedTripCount`. En ucuz firma önce |
| `GET /api/trips/highlights` | Ana sayfanın özeti (Faz 15). Aramayla aynı kurala uyan ve en az bir boş koltuğu olan bütün gelecek seferlerden hesaplanır. `stats` (firma, il, güzergâh, sefer ve indirimli sefer sayısı); `deals` (firma ve güzergâh başına en iyi indirim: `price`, `listPrice`, `tripCount`, `date` en iyi seferin günü, `lastDate` son indirimli gün; en çok 24); `popularRoutes` (en çok seferi olan 12 güzergâh, en düşük fiyat ve günü); `busiestCities` (en çok sefer kalkan 12 il); `companies` (en çok 24 firma) ve `destinations` (her varış ilinin en ucuz seferi ve kalkış ili). Günler İstanbul'a göredir |
| `GET /api/refund-policy` | Yapılandırılmış iade kademeleri (Faz 15), en uzun süre önce: `hoursBeforeDeparture` ve `ratePercent`. Son kademeden daha az süre kaldıysa iade yoktur. Bir biletin iade tutarı yine `refund-quote` ile alınır |
| `GET /api/trips/{id}/seats` | Koltuk haritası: koltuk no, satır, sütun, yan koltuk, `Available`/`Unavailable`. Dolu koltukta yalnızca cinsiyet görünür, kişisel veri yoktur. Boş koltukta `restrictedToGender`: yan koltuk doluysa bu koltuğa oturabilecek tek cinsiyet, yoksa `null` |

Saatler API'de UTC olarak döner (`...Z`), arayüz İstanbul saatine çevirir.

**Satın alma (Passenger)**

| Uç | Açıklama |
|---|---|
| `POST /api/bookings` | 1–5 koltuk tek adımda satın alınır: koltuklar alınır, ödeme yapılır, onaylanır. `Idempotency-Key` başlığı zorunludur (8–100 karakter, her satın alma için yeni bir değer). Cevap 201 + PNR ve biletler |
| `GET /api/bookings` | Yolcunun rezervasyonları (onaylanan ve başarısız denemeler), en yenisi önce |
| `GET /api/bookings/{pnr}` | PNR ile rezervasyon. Başka bir yolcunun PNR'si 404 döner |

Örnek gövde:

```json
{
  "tripId": "…",
  "paymentToken": "tok_success",
  "passengers": [
    { "seatNumber": 2, "fullName": "Ayşe Yılmaz", "gender": "Female" },
    { "seatNumber": 3, "fullName": "Ali Yılmaz", "gender": "Male" }
  ]
}
```

Ödeme bir simülatördür ve kart numarası yoktur. Sonucu yalnızca `paymentToken` belirler:

| `paymentToken` | Sonuç |
|---|---|
| `tok_success` | Ödeme alınır, 201 |
| `tok_declined` | 402 `payment_declined` |
| `tok_insufficient_funds` | 402 `payment_insufficient_funds` |
| `tok_gateway_error` | 502 `payment_gateway_error` |

**Kurallar:**
- **Yan koltuk cinsiyet kuralı:** Dolu bir koltuğun yanına farklı cinsiyetten bir yolcu oturamaz (422 `gender_rule_violation`). Aynı satın almadaki yolcular (aile, arkadaş) bu kuraldan muaftır.
- **Çakışma:** Koltuk o sırada başkası tarafından alınmışsa 409 `seat_unavailable` döner ve hiçbir koltuk alınmaz.
- **Aynı `Idempotency-Key` ile tekrar:** İlk sonuç döner (`Idempotent-Replayed: true`). Farklı istekle 422, ilk istek hâlâ sürüyorsa 409.

Ayarlar (`appsettings.json`):
- `Payments:TimeoutSeconds` (30): ödeme zaman aşımı.
- `Payments:SimulatedDelayMilliseconds` (800): simülatörün yapay gecikmesi.
- `BookingSweeper`: Süreç ödeme sırasında çökerse askıda kalan rezervasyonları 30 sn'de bir kontrol eder, 2 dakikadan eskileri iptal edip koltuklarını serbest bırakır.

**Biletler (Passenger, yalnızca kendi biletleri)**

| Uç | Açıklama |
|---|---|
| `GET /api/tickets/{id}/refund-quote` | Bilet şimdi iptal edilirse iade edilecek oran ve tutar. Hiçbir şeyi değiştirmez |
| `POST /api/tickets/{id}/cancel` | Bileti iptal eder, koltuğu yeniden satışa açar, iadeyi yapar. İkinci kez 409 `ticket_not_active`, kalkıştan sonra 422 `trip_departed` |
| `GET /api/tickets/{id}/pdf` | QR kodlu PDF bilet (`bilet-{PNR}-koltuk-{n}.pdf`). Yalnızca geçerli bilet için, iptal edilmiş bilette 409 |

Bilet kimliği, `GET /api/bookings/{pnr}` cevabındaki `tickets[].ticketId` değeridir. Başka bir yolcunun bileti 404 döner.

İade oranı kalkışa kalan süreye göre belirlenir (varsayılan ayar):

| Kalkışa kalan süre | İade |
|---|---|
| 12 saat ve fazlası | %90 |
| 2 saat ve fazlası, 12 saatten az | %50 |
| 2 saatten az | Yok. Bilet yine iptal edilir, koltuk boşalır |

- Sınır değer üst orana aittir: tam 12 saat kala %90 iade edilir. Tutar kuruşa yuvarlanır.
- Firma seferi iptal ederse geçerli biletlerin hepsi %100 iade edilir. İptal edilen sefer aramada görünmez ve satılmaz.
- Ayar: `appsettings.json` içinde `RefundPolicy:Tiers`. Her kademe `HoursBeforeDeparture` ve `RatePercent` içerir. Tablo bozuksa API açılmaz. Bozuk sayılan durumlar: boş liste, sıfır ya da negatif saat, 0–100 dışında oran, kısa sürede uzun süreden yüksek oran.
- QR kodu yalnızca PNR, bilet ve koltuk numarasını içerir, kişisel veri içermez. QR'ı doğrulayan bir uç yoktur (kapsam dışı).
- PDF [QuestPDF](https://www.questpdf.com) ile üretilir. Kullanılan Community lisansı bireyler, eğitim projeleri ve yıllık geliri 1 milyon ABD dolarının altındaki kuruluşlar için ücretsizdir. Ayrıntı [`docs/phase-6.md`](docs/phase-6.md) içinde.

Koltuk şablonu bir satır/sütun ızgarasıdır. Koridor boş bırakılan bir sütundur. Örneğin 2+1 düzende tekli koltuk 1. sütunda, koridor 2. sütunda, ikili koltuklar 3. ve 4. sütunlardadır. Yan yana koltuklar birbirini `adjacentSeatNumber` ile karşılıklı göstermelidir.

**İşlem kayıtları (audit)**

| Uç | Kim | Açıklama |
|---|---|---|
| `GET /api/company/audit-logs` | CompanyAdmin | Yalnızca kendi firmasının verisiyle ilgili kayıtlar. Firma token'dan alınır |
| `GET /api/admin/audit-logs` | PlatformAdmin | Bütün kayıtlar. `companyId` ile tek firmaya süzülebilir |

- Filtreler: `dateFrom`, `dateTo` (İstanbul günü, iki uç dahil), `entity` (`Company`, `BusType`, `Bus`, `Trip`, `Booking`, `Ticket`, `Refund`, `User`), `entityId` (tek kaydın geçmişi), `page`, `size`. En yeni kayıt önce gelir.
- Firma, otobüs tipi, otobüs, sefer, rezervasyon, bilet, iade ve kullanıcı (rol, firma, aktiflik) değişiklikleri, değişikliği yapan `SaveChanges` içinde otomatik yazılır. Değişiklik geri alınırsa kayıt da yazılmaz. Hesap kilitlenmesi ve refresh token'ın yeniden kullanılması da kayda geçer.
- Kayıtlarda kişisel veri ve gizli bilgi yoktur: yolcu adı, e-posta, parola hash'i ve token'lar yazılmaz. İşlemi yapan kimlikle tutulur. Liste okunurken yalnızca bilmeye yetkili olana yöneticinin e-postası gösterilir. IP adresini yalnızca platform yöneticisi görür.
- Kayıt, verinin ait olduğu firmaya yazılır. Yolcunun satın alması seferin firmasının kayıtlarında görünür.
- Kayıtlar değiştirilemez ve silinemez. Bunun için bir uç yoktur, veritabanı tetikleyicileri ham SQL ile değiştirmeyi de engeller.

## Proje yapısı

```
src/
  BusTicket.Domain          entity'ler, enum'lar, saf iş kuralları (paket bağımlılığı yok)
  BusTicket.Contracts       HTTP sözleşmesi: istek/cevap DTO'ları, hata kodları, sınırlar (API ve Web ortak kullanır)
  BusTicket.Application     use-case servisleri, arayüzler, hata modeli
  BusTicket.Infrastructure  EF Core + SQLite, Identity, JWT, sahte ödeme, süpürücü (arka plan işi), PDF bilet, audit interceptor, demo verisi
  BusTicket.Api             controller'lar, yetki policy'leri, hata yönetimi, rate limit, CORS, Swagger, health
  BusTicket.Web             Blazor WebAssembly (standalone, MudBlazor): oturum, API istemcisi, yolcu sayfaları, firma ve platform panelleri
tests/
  BusTicket.UnitTests
  BusTicket.IntegrationTests
  BusTicket.Web.Tests
  scripts                   kara kutu ve mutasyon testi betikleri (PowerShell)
docs/                       mimari, domain modeli, demo senaryosu, bilinen eksikler, değerlendirme, faz raporları
```
