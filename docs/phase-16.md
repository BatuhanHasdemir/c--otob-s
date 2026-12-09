# Faz 16 — Panellerde hareket ve geçişler

Bu faz PLAN.md'de yoktu, sonradan istendi. İstek:

> "her panel için görünüm çok sade duruyor biraz hareket ve geçiş istiyorum"

Kapsam:

- Yalnızca Blazor istemcisi, testler ve belgeler değişti.
- Sunucu, sözleşmeler ve veri modeli değişmedi; migration yok. Yeni paket yok.
- PLAN.md'ye dokunulmadı. İş kuralları değişmedi.

## Tasarım okuması

Faz 9 ve Faz 13'te paneller bilerek hareketsiz bırakılmıştı ("Firma ve yönetim panelleri günde defalarca kullanılır"). Bu istek o kuralı kaldırıyor. Yine de panel bir yönetim aracıdır: yönetici aynı sekmeleri günde onlarca kez açar. Bu yüzden hareket şu ilkelerle tasarlandı:

- **Her hareketin bir işi var:**
  - Sekme vurgusunun kayması nereden nereye geçtiğini gösterir.
  - Satırların sırayla gelmesi yeni sayfanın ya da yeni verinin geldiğini gösterir.
  - Doluluk çubuğunun dolması miktarı anlatır.
  - Değişen sayının yerine kayması neyin değiştiğini gösterir.
  - Düzenlenen satır ile formun aynı renkle işaretlenmesi ikisini birbirine bağlar.
- **Kısa ve sessiz:** Girişler 240–300 ms sürer, 4–6 piksel kayar. Sıralı gelişlerde aralar 25–40 ms'dir. Vurgu 280 ms'de kayar. Yolcu sayfalarındaki girişler (380 ms, 10 piksel) daha uzun ve belirgindir. Panel daha hızlı ve sade kaldı.
- **Hiçbir şey bekletmez:** Animasyonlar yalnızca görünüşü değiştirir. Her düğme ilk kareden tıklanabilir.
- **Hareket eden özellikler:** Yalnızca `transform`, `opacity` ve `clip-path`. Genişlik ya da yükseklik canlandırılmaz.
- **Girişler** güçlü bir ease-out ile yapılır (`--ease-out`). Ekranda yol alan vurgu için yeni bir eğri eklendi (`--ease-slide`): hemen başlar, yumuşak durur.
- **Hareket azaltma:** `prefers-reduced-motion` açıksa kayma, dolma ve dönme yoktur, yalnızca solmalar kalır.

## Ne yapıldı

### Kayan sekme vurgusu

Önceden her panel sayfası kendi sekme çubuğunu (`PanelNav`) çiziyordu. Başka bir sekmeye geçince çubuk baştan çiziliyor, vurgu yeni sekmede bir anda beliriyordu. Şimdi vurgu, önceki sayfanın sekmesinden yeni sekmeye kayar.

- **`Components/PanelNav.razor`:**
  - Sekmelerin yanında aynı sekmelerin bir kopyası çizilir (`.panel-nav__active`). Kopya, aktif renklerdedir: açık marka zemini, marka rengi yazı.
  - Kopya, yalnızca güncel sekmenin kutusu görünecek şekilde kırpılır (`clip-path: inset(... round 8px)`).
  - Kırpma bir sekmeden ötekine kayınca vurgu kayar. Vurgunun geçtiği yerde yazı da tam o anda renk değiştirir (Emil Kowalski'nin sekme tekniği).
  - Kopya `aria-hidden`'dır ve bağlantı içermez. Ekran okuyucu ve klavye yalnızca gerçek sekmeleri görür.
  - Sayfa kapanırken (`Dispose`) hangi sekmenin gösterildiği `PanelTabMemory`'ye yazılır.
  - Yeni çubuk ilk çizildiğinde (`OnAfterRender`) oradan okunur.
  - JS çağrısı eşzamanlıdır (`IJSInProcessRuntime`). Tarayıcı ilk kareyi boyamadan önce çalışır. Bu yüzden vurgu yeni sekmede bir an görünüp sonra geri zıplamaz.
- **`Layout/PanelTabMemory.cs` (yeni, DI'da tekil):** Vurgunun nereden kayacağına karar verir. Kayma ancak şu durumda olur:
  - kapanan sayfa aynı paneldendir (firma ↔ yönetim değil);
  - sekme farklıdır (Seferler → Yeni sefer aynı sekmedir);
  - yeni çubuk bir saniye içinde açılmıştır.

  Panele başka bir sayfadan (örneğin **Parola değiştir**) sonra dönülürse vurgu yerinde durur. Cevap bir kez verilir, birim testlidir.
- **`wwwroot/js/panel.js` (yeni, `<head>`'de sıradan betik, `theme.js` gibi):** `busTicketPanel.place(list, fromHref)`.
  - Güncel sekmenin kutusunu ölçer (`offsetLeft/Top/Width/Height`) ve kırpmayı ona taşır.
  - Önceki sekme verildiyse önce geçişsiz oraya koyar, sonra yeni sekmeye geçişle taşır.
  - Hareket azaltma açıksa vurgu doğrudan yerine konur.
  - Telefonda sekme çubuğu yana kayar. Güncel sekme görünmüyorsa çubuk ona kaydırılır.
  - `ResizeObserver` sekmeler yer değiştirince (pencere daralır, sekmeler alt satıra geçer) vurguyu geçişsiz yeniden yerleştirir. İlk bildirimi atlar, yoksa başlamış bir kaymayı keserdi.
- **Betik yüklenemezse** güncel sekme eski vurgusunu korur, yalnızca kayma olmaz. CSS bunu `data-pill` özelliğiyle ayırır.

### Sayfa girişi ve tablolar (`wwwroot/css/app.css`, "Panel motion")

- **İçerik:**
  - Sekme çubuğunun altındaki bloklar 260 ms'de, 6 piksel aşağıdan, 40 ms arayla gelir.
  - Sekme çubuğu hareket etmez. Sayfalar arasında yerinde duran tek şey odur; yalnızca vurgusu kayar.
- **Yükleme sonrası:** İlerleme çubuğunun yerine gelen içerik (tablo, uyarı) de aynı şekilde gelir. Seferlerde sayfa değiştirmek ve filtrelemek böylece görünür olur.
- **Tablo satırları:** Bütün panel tablolarının satırları 240 ms'de, 25 ms arayla gelir. Sekizinci satırdan sonrası birlikte gelir.
  - Satırlara `@key` verildi: Seferler, Otobüsler, Otobüs tipleri, Firmalar, Firma yöneticileri, İşlem kayıtları.
  - Sonradan eklenen satır (yeni otobüs, firma ya da yönetici) yerinde tek başına gelir, öbürleri yerinde kalır.
- **Fare üstünde:** Satırın zemin rengi bir anda değişmez, 150 ms'de solarak geçer.
- **Uyarılar:** Formların içindeki hata ve bilgi kutuları (`MudAlert`) kayarak gelir.

### Durum geçişleri

- **Otobüsler (`Pages/CompanyPanel/Buses.razor`):** **Düzenle**'ye basınca:
  - düzenlenen satır açık marka zemini ve solda bir marka çizgisi alır;
  - form kartı marka renginde bir halka alır;
  - formun başlığı ("34 ABC 123 düzenleniyor") yerine kayarak gelir (`@key`).

  **Vazgeç** ya da **Kaydet** sonrası işaret kalkar ve başlık "Yeni otobüs"e döner.
- **Firma ayrıntısı (`Pages/PlatformPanel/CompanyDetail.razor`):** Firma pasifleştirilip aktifleştirilince durum çipi ("Aktif"/"Pasif") yeniden kayarak gelir.
- **`.panel-tick`:** Değerine göre anahtarlanan bir öğe değişince yenisi yerine kayar. Bu sınıf otobüs başlığında, firmanın durum çipinde ve özetteki sayılarda kullanılır.

### Firma özeti (`Pages/CompanyPanel/Overview.razor`)

- **Kartlar okuma sırasıyla gelir:**
  - "Önümüzdeki 7 gün" (40 ms);
  - "Son 7 gün" (80 ms);
  - "Bugün ve yarın kalkacaklar" (120 ms);
  - "Dikkat isteyenler" (160 ms);
  - "Son işlemler" (200 ms).

  Kartları dizen kapsayıcılar kendileri hareket etmez.
- **Kalkışlar:** "Bugün" ve "Yarın" listeleri boyunca sırayla, 30 ms arayla gelir. Sıra `--i` ile verilir; iki günün listesi tek bir sıra gibi akar.
  - Her satırın doluluk çubuğu, satırından 120 ms sonra soldan dolmaya başlar (700 ms).
  - Çubuk `clip-path` ile açılır, yuvarlak uçları dolarken de korunur.
- **Diğer listeler:** "Dikkat isteyenler" ve "Son işlemler" de sırayla gelir.
- **Sayılar:**
  - Sefer, doluluk, satış, iade ve net değerleriyle anahtarlandı (`@key`).
  - **Yenile**'ye basınca yalnızca değişen sayı yerine kayar, aynı kalanlar kıpırdamaz.
  - Kalkış satırları da sefer kimliğiyle anahtarlandı; yenilemede yeniden oynamazlar.
- **Yenile düğmesi:** Özet okunurken simgesi döner (700 ms'de bir tur).

### Hareket azaltma

`prefers-reduced-motion` açıkken:

- `panel-in`, `panel-row-in` ve `fill-in` yalnızca solmaya iner.
- Vurgu kaymaz, doğrudan yerindedir (CSS'te geçiş yok, JS de kaydırmaz).
- Yenile simgesi dönmez. Yüklendiğini ilerleme çubuğu ve iskelet kartlar zaten gösterir.

## Uçtan uca iz: firma yöneticisi "Seferler"den "Otobüsler"e geçer

Bu akışta sunucuya giden istek yalnızca yeni sayfanın verisidir. Kayma tamamen istemcide olur.

1. **Tıklama.** Kullanıcı sekme çubuğundaki **Otobüsler**'e tıklar (`PanelNav.razor`'daki `<a href="firma/otobusler">`). Blazor bağlantıyı yakalar ve `NavigationManager` adresi değiştirir.
2. **Yeni sayfa.** Router `Pages/CompanyPanel/Buses.razor`'u açar (`[Authorize(Roles = CompanyAdmin)]`). Aynı çizim içinde eski sayfa (`Trips.razor`) ve onun `PanelNav`'ı kaldırılır.
3. **Eski çubuk.** Eski `PanelNav.Dispose()` çalışır ve `PanelTabMemory.Leave("Firma paneli", "firma/seferler", şimdi)` yazar. Blazor kaldırılan bileşenleri, yeni bileşenlerin `OnAfterRender`'ından önce kapatır.
4. **Yeni çubuk.** Yeni `PanelNav` güncel sekmeyi `PanelLinks.Current` ile bulur ("Otobüsler") ve çizilir. İlk `OnAfterRender`'da şunu sorar:
   - `PanelTabMemory.SlideFrom("Firma paneli", "firma/otobusler", şimdi)`;
   - cevap `"firma/seferler"` olur (aynı panel, farklı sekme, bir saniyeden kısa).
5. **Yerleştirme.** `busTicketPanel.place(list, "firma/seferler")` eşzamanlı çağrılır (`IJSInProcessRuntime`). `js/panel.js`:
   - "Seferler" sekmesinin kutusunu ölçer ve kırpmayı geçişsiz oraya koyar;
   - stili okuyarak bunu geçişin başlangıcı yapar;
   - kırpmayı "Otobüsler"in kutusuna taşır;
   - `data-pill` yazar. Gerçek sekmenin kendi vurgusu kalkar, artık kopya görünür.
6. **İlk kare.** Tarayıcı ilk kareyi boyar: vurgu "Seferler"in üstündedir. CSS geçişi (`clip-path 280ms var(--ease-slide)`) onu "Otobüsler"e kaydırır.
7. **İçerik.** Aynı anda içerik gelir:
   - "Otobüsler" başlığı yerine kayar;
   - `Buses.razor`'un `LoadAsync`'i `GET api/company/buses` ve `GET api/company/bus-types` isteklerini gönderir;
   - API firmayı token'dan alır ve yalnızca o firmanın otobüslerini döner;
   - veri gelince ilerleme çubuğunun yerine form ve tablo gelir, tablonun satırları 25 ms arayla belirir.

## Kararlar ve nedenleri

- **Kopya ve `clip-path`, kayan bir kutu değil.**
  - Yalnızca zemini kayan bir kutu, yazının rengini kutudan ayrı değiştirirdi. Yeni sekmenin yazısı vurgu gelmeden marka rengine dönerdi.
  - Kopyayı kırpınca renk, vurgunun kenarıyla birlikte değişir.
  - Genişlik canlandırılmadığı için yerleşim (layout) her karede yeniden hesaplanmaz. Yeni sayfa çizilirken bile kayma takılmaz.
- **Çubuk sayfada kaldı, ortak bir düzene taşınmadı.**
  - Sekme çubuğunu bir `PanelLayout`'a taşımak, on bir sayfayı ve yönetici ana sayfası yönlendirmelerini değiştirmek demekti.
  - Bunun yerine çubuğun hangi sekmeyi gösterdiği küçük bir bellekte tutuldu. Etki tek bileşende kaldı.
- **Bellek C#'ta, JS'te değil.** Kaymanın ne zaman olacağı kuralı (aynı panel, farklı sekme, bir saniye) `PanelTabMemory`'dedir. Saat dışarıdan verildiği için birim testlidir. JS yalnızca ölçer ve taşır.
- **Eşzamanlı çağrı.** JS modül olarak (`import()`) yüklenseydi çağrı ilk kareden sonra çalışabilirdi. Vurgu yeni sekmede görünüp sonra eski sekmeye zıplardı. Sıradan betik ve `IJSInProcessRuntime`, tema düğmesinde kullanılan yolun aynısıdır.
- **Sayılar için sayaç yok.** 0'dan yukarı sayan rakamlar gösterişli durur, ama yöneticiyi gerçek değeri okumak için her açılışta bekletir. Bunun yerine sayı bir kez yerine kayar ve yalnızca değişince yeniden oynar.
- **Satırlarda `@key`.** Anahtarsız tabloda yeni bir firma eklenince Blazor son satırı ekler ve öbürlerinin yazılarını kaydırırdı. Animasyon yanlış satırda (sondakinde) oynardı. Anahtarla yalnızca gerçekten yeni olan satır gelir.
- **Düzenleme işareti.** Geniş ekranda form solda, tablo sağdadır. Aynı renk, hangi satırın formda olduğunu bağlar. Yeni bir durum metni ya da düğme eklenmedi.

## Eklenen paketler

Yok. Hareket yalnızca CSS ve tarayıcının kendi API'leriyle yapıldı: CSS animasyonları ve geçişleri, `clip-path`, `ResizeObserver`.

## Testler

Toplam 1022 test, hepsi yeşil. Derleme uyarısız.

- **Web birim (`Web.Tests/PanelMotionTests.cs`, 13 test), `PanelTabMemory` için:**
  - Başka bir sekmeye tıklanınca vurgu kapanan sayfanın sekmesinden kayar.
  - Cevap bir kez verilir.
  - Aynı bölümün başka sayfası (Seferler → Yeni sefer), öbür panel, sonradan dönüş (pencere + 1 tick), geri giden saat ve güncel sekmesi olmayan çubuk kaymaz.
  - Tam bir saniyede hâlâ kayar.
  - Hiç sayfa kapanmamışsa kaymaz.
  - Yalnızca son kapanan sayfa sayılır. Sekmesi olmayan bir sayfa belleği siler.
  - Her iki panelin sekme adresleri birbirinden farklıdır (JS kayılacak sekmeyi adresinden bulur).
- **Tarayıcıda** (kendi API'si 5082'de, yayınlanmış istemci 5092'de, demo verisiyle). Önizleme penceresi gizliydi; o sırada animasyonlar yalnızca ekran görüntüsü alınırken ilerliyordu. Bu yüzden zamanlamalar Web Animations API ile okundu (`getAnimations()`, anahtar kareler, gecikmeler), son durum ve ara kareler ekran görüntüsüyle denetlendi.
  - **Firma yöneticisi:**
    - Özet → Seferler → Otobüsler geçişinde vurgunun geçişi "Seferler"in kutusundan (`inset(0 414px 0 85px)`) "Otobüsler"inkine (`inset(0 294px 0 191px)`) 280 ms ve `cubic-bezier(0.32, 0.72, 0, 1)` ile oldu.
    - Ara karede vurgu eski sekmedeydi, yeni sayfanın başlığı yarı saydamdı.
  - **Özet:**
    - Kartlar 40/80/120/160 ms gecikmeyle, kalkışlar 160/190/220/250 ms, çubukları 280/310/340/370 ms, son işlemler 220 ms'den 30 ms arayla geldi.
    - Yenile'ye basınca simge döndü; aynı kalan sayılar yeniden oynamadı.
  - **Otobüsler:** Satırlar sırayla geldi. **Düzenle** satırı ve formu işaretledi, başlık "02 ABC 424 düzenleniyor" oldu. **Vazgeç** işareti kaldırdı (kayıt yapılmadı).
  - **Telefon genişliği (390 piksel):** İşlem kayıtları açılınca sekme çubuğu "İşlem kayıtları"nı gösterecek kadar kaydı. Özet'e geçerken vurgu sağdan kaydı.
  - **Karanlık tema:** Vurgu ve kartlar doğru renklerde.
  - **Platform yöneticisi:**
    - Firmalar → İşlem kayıtları geçişinde vurgu kaydı.
    - Test veritabanına "Deneme Turizm" eklenince yalnızca yeni satır animasyon oynattı. Diğer üç satır yerinde kaldı.
  - Konsolda hata yoktu.

## Varsayımlar

- **Faz numarası:** Bu iş "Faz 16" olarak numaralandı, `phase-16` etiketiyle.
- **"Her panel":** Firma paneli ve yönetim paneli, bütün sayfalarıyla. Yolcunun **Biletlerim** sayfası zaten Faz 13'ten beri hareketliydi, değişmedi.
- **Süreler:** Sayfa girişi 260 ms (6 piksel, 40 ms arayla); satırlar 240 ms (4 piksel, 25 ms arayla, en çok 175 ms gecikme); özet kartları 300 ms; doluluk çubuğu 700 ms; vurgu 280 ms; yenile simgesi 700 ms'de bir tur.
- **Kayma penceresi:** bir saniye. Sayfa geçişi birkaç milisaniye sürer; bir saniye, yavaş bir cihazda bile yeter. Bilerek yapılan bir dönüş (başka sayfadan panele) için çok kısadır.
- **Değişmeyenler:**
  - İletişim kutuları ve bildirimler MudBlazor'un ve Faz 9'un hareketleriyle kaldı.
  - "Yolcu görünümü"nün açılıp kapanması MudBlazor'un kendi açılma hareketiyle kaldı.

## Bilinen eksikler ve notlar

- **Hareket azaltma tarayıcıda denenmedi.** Önizleme `prefers-reduced-motion`'ı taklit edemiyor. Kurallar kodda denetlendi: CSS'teki azaltma bloğu ve `panel.js`'teki `reduced()`.
- **Doluluk çubuğu yenilemede kaymaz.** Yalnızca ilk gelişte dolar. **Yenile** sonrası doluluk değişirse çubuk yeni genişliğe hemen geçer.
- **Telefonda vurgu görünmeyen bir sekmeden kayabilir.** Yeni çubuk güncel sekmeye kaydırılmış açılır. Önceki sekme ekran dışında kaldıysa vurgu kenardan girer.
- **Telefonda Otobüsler formu tablonun üstündedir.** Aşağıdaki bir satırda **Düzenle**'ye basınca sayfa forma kaymaz. Bu eskiden de böyleydi; işaret yalnızca geniş ekranda iki tarafı birbirine bağlar.
- **Sekme çubuğu her sayfada yeniden çizilir.** Kayma bunu gizler, ama ekran okuyucu her sayfada çubuğu yeniden duyar (eskisi gibi).
