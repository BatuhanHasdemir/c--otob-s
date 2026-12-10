# Faz 17 — Kartlar yerine birbirine bağlanan çizgiler

Bu faz PLAN.md'de yoktu, sonradan istendi. İstek:

> "her yer panellerden oluşmasın fazla mobil gözüküyor bu şekilde ben birbiri ile birleşen ve akışta bütün gibi hissetiren çizgiler olan bir görünüm istiyorum her tarafta kartlar var şu anda onların sayısını azalt"

Kapsam:

- Yalnızca Blazor istemcisinin görünümü (CSS ve birkaç sınıf adı) ve belgeler değişti.
- Sunucu, sözleşmeler ve veri modeli değişmedi; migration yok. Yeni paket yok. İş kuralları değişmedi.
- PLAN.md'ye dokunulmadı.

Kapsamı ve çizgi dilini sordum:

- **Kapsam:** bütün site (ana sayfa, arama, sefer, bilet sayfaları ve iki panel).
- **Çizgi dili:** Önerdiğim iki seçenek (tek bir ızgarada birleşen hücreler ya da yalnızca ince ayırıcılar) beğenilmedi. İstenen, "birbiri ile uyumlu farklı tasarımların bir arada" olmasıydı. Buna göre birkaç çizgi biçiminin bir arada kullanıldığı bir taslak gösterdim (şerit, duraklı hat, sütun ayırıcı, adımları bağlayan kesikli hat). Taslak onaylandı.

## Tasarım okuması

Sorun kartların kendisi değil, sayısıydı. Her bölüm kendi gölgeli, yuvarlak köşeli kutusundaydı ve kutular aralarında boşlukla diziliyordu. Telefon arayüzlerinde her şey ayrı bir kart olur. Masaüstünde bu, sayfayı birbirinden kopuk parçalara böler.

Yeni düzende içerik doğrudan sayfaya oturur. Onu bir arada tutan şey çizgilerdir, ve çizgiler birbirine değer:

- **Bir blok kalın bir çizgiyle başlar** (`--line-strong`). Satırlar ince çizgiyle (`--line`) ayrılır.
- **Sütunları ayıran dikey çizgi**, üstteki ve alttaki yatay çizgilere değer. Gözün gördüğü şey kutular değil, birleşen bir iskelettir.
- **Sırayla olan şeyler duraklı bir hatta dizilir.** Bu bir otobüs bileti uygulaması. Arama sonuçlarındaki `RouteLine` zaten kalkıştan varışa uzanan, iki ucu noktalı bir hattı. Aynı dil başka yerlere taşındı: günün kalkışları, son işlemler, satın almanın üç adımı, haritadaki rotalar, seferi olan günler.
- **Biçimler farklı, dil aynı.** Şerit (dikey çizgilerle ayrılmış sayılar), duraklı hat (noktalar ve onları bağlayan çizgi), cetvel (günlerin arasında kısa çentikler), kesikli yol (adımlar), delikli bilet kenarı (yolcular arasında kesikli çizgi). Hepsi aynı iki renkle, aynı kalınlıklarla çizilir.
- **Yalnızca gerçek nesneler kart kalır:** e-bilet ve bilet listesi, fırsat kuponları, rota önerilerinin fotoğrafları, arama kutusu (bir kontrol grubu), eğik harita (bir sergi), giriş ve kayıt sayfalarının film çerçevesi, menüler ve pencereler. Bunlar ele alınan, tıklanan "şeyler"dir; bölüm değildir.

Faz 16'nın hareket kuralları korundu. Çizgileri taşıyan kutular yerinde durur, içerikleri yükselerek gelir. Böylece iskelet ilk kareden yerindedir.

## Ne yapıldı

Değişikliklerin hemen hepsi `src/BusTicket.Web/wwwroot/css/app.css` içinde, kuralların kendi yerinde yapıldı. Dosyanın başındaki açıklamaya çizgili düzenin kuralları eklendi.

### Ortak parçalar

- **Tablolar** (`.mud-simple-table`): arka plan, çerçeve, köşe ve gölge yok. Üstte ve altta kalın bir çizgi, başlık satırının altında da kalın bir çizgi var. Başlık satırının zemini kaldırıldı. Bu, panellerdeki bütün tablolara ve **Biletlerim**'deki tabloya uygulanır.
- **Boş durum** (`.empty-state`): kesikli çerçeveli kutu yerine iki kesikli çizgi arasında sakin bir alan.
- **Sütunlar** (`.split`, yeni): `MudGrid Spacing="0" Class="split"`. Geniş ekranda (MudBlazor'un `md` sınırı, 960 piksel) sütunlar arasında, üstteki çizgiye değen dikey bir çizgi çizilir. Dar ekranda sütunlar alt alta gelir.
  - `split--ruled`: sütunların üstüne tek bir kalın çizgi çeker. Sütunun kendi ilk çizgisi (formun ya da tablonun) ona yol verir. Böylece formun çizgisi ile tablonun çizgisi ayrı parçalar değil, tek bir çizgidir.
  - `split--stacked`: geniş ekranda da sütunları alt alta tutar.

### Paneller

- **Sekme çubuğu** (`PanelNav`): kutu değil, sayfa genişliğinde bir çizgi. Güncel sekme, bu çizgiye oturan 2 piksellik bir alt çizgiyle işaretlenir. "Firma paneli" etiketi sekmelerden, çizginin üstünde duran kısa bir dikey çizgiyle ayrılır.
  - Faz 16'daki kayan vurgu korundu. Kopya artık zemin değil, alt çizgi taşır. Sekmeler arasındaki boşluk kaldırıldı (aralık sekmenin kendi iç boşluğudur), böylece kayan alt çizgi hiçbir yerde kesilmez.
  - Çubuk yapışkan kalmaya devam eder. Zemini sayfanın kendi rengidir; altından geçen içeriği gizler ama kutu gibi görünmez.
  - Fareyle üzerine gelinen sekmenin altında açık gri bir çizgi belirir.
- **Formlar ve süzgeçler** (`MudPaper`): panelde kutu değil, üst çizgili bir bölümdür. Alanlar sayfanın kenarıyla hizalanır.
- **Otobüsler, Firmalar, Firma ayrıntısı, Otobüs tipi düzenleme:** form ve tablo sütunları `split split--ruled` oldu.
  - Düzenlenen otobüsün formunun üstündeki çizgi parçası marka rengine döner ve soldan sağa çizilerek gelir (`rule-in`, 280 ms). Satırın işareti (zemin ve soldaki çubuk) değişmedi.
- **Firma özeti** (`Overview.razor`, işaretleme değişmedi):
  - Haftanın sayıları iki kalın çizgi arasında tek bir şerittir. İki haftayı ayıran dikey çizgi iki çizgiye de değer.
  - Şeridin altında iki sütun vardır. Aradaki dikey çizgi şeridin alt çizgisinden ekranı kapatan çizgiye kadar iner. Sağ sütunun iki bölümü ince bir çizgiyle ayrılır.
  - **Bugün ve yarın kalkacaklar** bir hatta dizilir: her gün için bir halka, her sefer için bir nokta. Kalkmış sefer gri, iptal edilen kırmızıdır. Seferleri ayıran ince çizgiler hattan çıkar, dallanır gibi. Hat ilk halkada başlar, son noktada biter. Telefonda nokta saatin hizasındadır.
  - **Son işlemler**: renkli noktalar birbirine ince bir çizgiyle bağlanır; kayıtları ayıran çizgi hattan sonra başlar.
  - **Yolcu görünümü** (katlanmış bölüm) ekranı kapatan çizginin altında bir satırdır.
  - Faz 16'daki giriş sırası korundu. Ancak artık kutular değil, içerikleri hareket eder; çizgiler yerinde kalır.
- **Seferler ve İşlem kayıtları:** süzgeç iki çizgi arasında bir bant gibidir: üstte formun çizgisi, altta tablonun çizgisi.

### Arama ve sefer sayfaları

- **Arama sonuçları:** seferler kalın bir çizginin altında, ince çizgilerle ayrılmış satırlardır. Fareyle üzerine gelince satır yükselmez, çizgiden çizgiye hafifçe renklenir. Yükleme sırasındaki yer tutucular satır yüksekliğindedir.
- **Seferi olan günler** (`TripDateStrip`): günler bir cetvelin üstündeki işaretler gibi tek bir çizgiye oturur, aralarında kısa çentikler vardır. Ekrandaki gün açık marka zemini ve çizgiye oturan kalın bir alt çizgiyle işaretlenir.
- **Sefer sayfası** (`Trip.razor`):
  - Firma, güzergâh ve fiyat iki kalın çizgi arasında tek bir şerittir. Aralarındaki dikey çizgiler iki çizgiye de değer. Telefonda firma ve fiyat üstte, güzergâh altta ince bir çizginin altındadır.
  - Koltuk haritası ile ödeme, şeridin alt çizgisinden inen iki sütundur (`split trip-columns`). Yatay dönen otobüste (`split--stacked`) ya da dar ekranda alt alta durur ve aralarında ince bir çizgi vardır.
  - Yolcu ile ödeme yan yanaysa aralarındaki dikey çizgi üstteki ince çizgiden başlar.
  - Yolcular arasında, iki bileti ayıran delikli kenar gibi kesikli bir çizgi vardır. Ödeme seçenekleri seçilebilir kontrol oldukları için kutu olarak kaldı.
- **Parola değiştir:** form kutu değil, marka renginde bir çizginin altındadır.

### Ana sayfa

- **Haritanın altındaki rotalar:** her sütun, kalın çizgiden başlayan bir hattır. Her varış bir noktadır, indirimli seferi olan pembe (gecede altın). Duraklar ince çizgilerle ayrılır.
- **Bir rotanın firma fiyatları:** sefer saatleri tablosu gibi çizgili satırlar.
- **Otobüs yolculuğunuz için BusTicket:** dört neden, bir çizginin altında dört sütun; aralarındaki dikey çizgiler o çizgiye oturur. Dar ekranda ikişer, telefonda tek sütun ve aralarında yatay çizgi.
- **Firmalar** ve **Popüler otobüs seferleri:** sütunlara dizilmiş çizgili listeler.
- **BusTicket'ta şu an:** kart değil, pencerenin bir kenarından öbürüne uzanan bir bant. İçeriği sayfanın içeriğiyle hizalıdır.
- **Nasıl çalışır?:** üç adım kesikli bir yolun üç durağıdır. Simgeler halkadır, son durak (bilet) dolu. Dar ekranda yol aşağı döner.
- **Hesap bandı:** marka renginde iki çizgi arasında, sağa doğru solan bir zemin.
- **Sıkça sorulan sorular:** bir çizginin altında, her soru ince bir çizgiyle ayrılır; açık sorunun çizgisi marka rengindedir.
- Yüklenemeyen ya da boş bölüm notları (`.home-note`) iki kesikli çizgi arasındadır.

### İşaretlemede değişenler

- `Pages/CompanyPanel/Buses.razor`, `Pages/CompanyPanel/BusTypeEdit.razor`, `Pages/PlatformPanel/Companies.razor`, `Pages/PlatformPanel/CompanyDetail.razor`: `MudGrid Spacing="4"` → `Spacing="0" Class="split split--ruled"`.
- `Pages/Trip.razor`: `MudGrid Spacing="4"` → `Spacing="0"` ve `split trip-columns` (yatay dönen otobüste ayrıca `split--stacked`).
- Başka bileşen değişmedi.

## Uçtan uca iz: firma yöneticisi özeti açar ve kalkış hattını görür

1. Tarayıcıda `/firma` açılır. `Pages/CompanyPanel/Overview.razor` (`[Authorize(Roles = CompanyAdmin)]`) önce `PanelNav`'ı çizer. `PanelNav.OnAfterRender` `busTicketPanel.place`'i eşzamanlı çağırır. `js/panel.js` kopyayı güncel sekmenin kutusuna kırpar, ilk karede alt çizgi "Özet"in altındadır.
2. `LoadAsync`, `BusTicketApi.GetCompanySummaryAsync()` ile `GET api/company/summary` gönderir.
3. API'de `CompanySummaryController.Get` rolü denetler (`Policies.CompanyAdmin`), `ICompanySummaryService.GetAsync`'i çağırır. `CompanySummaryService` firmayı token'dan alır, `IApplicationDbContext` üzerinden bugünün ve yarının seferlerini, haftanın ve son yedi günün sayılarını okur ve `CompanySummaryDto` döner.
4. İstemcide `CompanyOverview.ByDay` seferleri güne göre böler. Razor her gün için bir `h3.overview-day`, ardından bir `ul.departures` yazar. Her `li` içinde bir `a.departure` vardır; kalkmış sefere `is-departed`, iptal edilene `is-cancelled` eklenir.
5. Hattı CSS çizer, işaretlemede hat için hiçbir öğe yoktur:
   - `.overview-day::before` ve `.departures > li::before`: aynı x konumunda 2 piksellik dikey çizgi parçaları. Parçalar uç uca gelir, tek bir hat görünür. Hat ilk halkanın ortasında başlar (`.overview-card__head + .overview-day::before`), son seferin noktasında biter (`.departures:last-of-type > li:last-child::before`).
   - `.overview-day::after`: günün halkası. `.departures > li::after`: seferin noktası; `li:has(> .is-departed)` gri, `li:has(> .is-cancelled)` kırmızı.
   - `.departures > li + li > .departure::before`: iki sefer arasındaki ince çizgi, hattan başlar.
6. Şerit, sütunlar ve dikey çizgiler `.overview-stats`, `.overview-grid` ve `.overview-side` üzerindedir. Bu kutular hareket etmez; Faz 16'nın giriş animasyonu artık onların içindeki öğelere (`.overview-group > *`, `.overview-card > *`) uygulanır.

## Kararlar ve nedenleri

- **Kartlar silinmedi, sayıları azaltıldı.** Bölüm kutuları çizgiye döndü; bilet, kupon, fotoğraf gibi elle tutulur nesneler kart kaldı. Böylece "her şey kart" hissi gider, ama gerçekten nesne olan şeyler nesne gibi durmaya devam eder.
- **Yeni renk ya da kalınlık eklenmedi.** Çizgiler mevcut `--line` ve `--line-strong` değişkenleriyle çizilir. İki tema da değişkenleri kendisi tanımladığı için karanlık temada ek kural gerekmedi.
- **İşaretleme mümkün olduğunca değiştirilmedi.** Hatlar, noktalar, çentikler `::before` ve `::after` ile çizilir. Bileşen mantığı değişmedi, testler etkilenmedi.
- **Çizgiler parça parça çizilir.** Bir hattı tek bir öğe olarak çizmek (örneğin listenin tamamına) başlangıç ve bitiş noktalarını bilmeyi gerektirirdi. Her satırın kendi parçasını çizmesi, satır sayısı ve yüksekliği ne olursa olsun hattı kesintisiz tutar.
- **Satırlar fareyle yükselmez.** Bir kart yükselince gölgesi onu sayfadan ayırır. Çizgili bir listede bu, çizgileri koparır. Bunun yerine satır iki çizgi arasında hafifçe renklenir. Biletler ve fırsat kartları yükselmeye devam eder.
- **Sekme vurgusu alt çizgi oldu.** Kutusuz bir sekme çubuğunda zemin vurgusu yeniden bir kutu yaratırdı. Alt çizgi, çubuğun kendi çizgisine oturur ve onunla birleşir.
- **Düzenleme işareti çizgiye taşındı.** Formun artık bir çerçevesi olmadığı için, formun üstündeki çizgi parçası marka rengine döner. Satırdaki işaret aynı kaldı; ikisi yine aynı renktedir.
- **İstatistik bandı kenardan kenara uzadı.** Koyu renkli bandın yuvarlak köşeli bir kart olarak kalması isteğe ters düşerdi. Kenardan kenara bir bant, sayfayı bölen bir kutu değil, akışın bir parçasıdır.

## Testler

- Bu fazda yeni mantık yok. Değişiklikler stil ve sınıf adlarıdır. Var olan bütün testler değişmeden geçer: `dotnet test BusTicket.slnx` → 1022 test, 0 başarısız.
- Derleme uyarısızdır.
- Tarayıcıda (yerel test API'si ve yayımlanmış istemciyle) denetlendi:
  - 1280 piksel genişlikte: ana sayfanın bütün bölümleri, haritanın altındaki rota hattı, bir rotanın firma fiyatları, arama sonuçları ve gün şeridi, sefer sayfası (giriş yapmamış ve yolcu olarak iki koltuk seçilmiş), Biletlerim, firma özeti, Seferler, Otobüsler (düzenleme açık ve kapalı), Otobüs tipi düzenleme.
  - Karanlık temada firma özeti.
  - 375 piksel genişlikte: firma özeti, ana sayfa (nedenler, adımlar, hesap bandı), arama sonuçları, sefer sayfası, Parola değiştir.
  - Konsolda hata yok.
  - Düzenleme formu kaydedilmeden **Vazgeç** ile kapatıldı; seçilen koltuklarla satın alma yapılmadı.

## Varsayımlar

- Arama kutusu kart olarak kaldı. O bir bölüm değil, alanları bir arada tutan bir kontrol grubudur; ana sayfada hero'nun altında da öne çıkması istenir.
- Eğik Türkiye haritasının sahnesi kart olarak kaldı. O bir sergidir (fotoğraf gibi), içerik kutusu değil.
- Giriş ve kayıt sayfalarının film çerçevesi (Faz 13) değişmedi. Faz 13'te bilerek istenmiş bir görseldir.
- Ödeme seçenekleri (test kartları) kutu olarak kaldı. Seçilebilir kontrollerdir; seçili olanın zemini değişir.
- Başarı şeridi, uyarılar (`MudAlert`), menüler ve pencereler değişmedi.
- Çizgi renkleri yeniden ayarlanmadı. İnce çizgiler aydınlık temada soluk görünebilir; bu, onların yapıyı taşırken öne çıkmaması için seçilmiş mevcut değerlerdir.

## Bilinen eksikler ve notlar

- Platform paneli (Firmalar ve Firma ayrıntısı) tarayıcıda ayrıca açılmadı. Bu sayfalar, denetlenen Otobüsler ve Otobüs tipi düzenleme sayfalarıyla aynı sınıfları (`split split--ruled`, çizgili tablo, üst çizgili form) kullanır.
- `prefers-reduced-motion` tarayıcıda taklit edilemediği için elle denenmedi. Yeni `rule-in` animasyonu için hareket azaltma bloğuna yalnızca solma eklendi.
- Sekmeler dar bir pencerede iki satıra sarılırsa, ilk satırdaki sekmenin alt çizgisi çubuğun çizgisine değil, kendi satırının altına oturur.
- `:has()` seçicisi kalkmış ve iptal edilen seferlerin noktasını boyar. Bu seçiciyi desteklemeyen eski bir tarayıcıda bütün noktalar marka renginde kalır; satırın kendi görünümü (gri saat, üstü çizili güzergâh, durum etiketi) yine durumu gösterir.
