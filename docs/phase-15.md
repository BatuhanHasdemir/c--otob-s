# Faz 15 — Ana sayfanın alt bölümleri (obilet uyarlaması)

Bu faz PLAN.md'de yoktu, sonradan istendi. İstek:

> "obilet isimli websiteye gerekirse chrome extension ile bak ve obilete özel fırsatlardan başlayarak sadece otobüsler için olacak şekilde sayfa sonuna kadar bu projeye uyarla"

obilet.com'un ana sayfası "Obilet'e özel fırsatlar" bölümünden sayfa sonuna kadar incelendi. Uçak, otel, araç kiralama ve feribot kısımları atlandı. Her bölüm BusTicket'ın gerçekten yaptığı bir şeye çevrildi. Platformun yapmadığı bir şey (çağrı merkezi, ödül, mobil uygulama, kampanya kodu) yazılmadı.

İki karar soruldu:

- **Fırsat kartları neyden beslensin?** İndirimli seferlerden. Faz 11'deki `Trip.ListPrice` kullanılır, yeni bir veri modeli yok. Kartta görülen fiyat, ödenecek fiyattır.
- **Blog bölümü neye dönüşsün?** Fotoğraflı rota önerilerine. Dört yer, Pexels'ten dört fotoğraf. Fotoğrafların indirilmesi bu seçenekle onaylandı.

Kapsam:

- Sunucuda iki yeni, herkese açık uç var: `GET api/trips/highlights` ve `GET api/refund-policy`.
- Application'da iki servis, saf bir hesaplayıcı ve aramayla paylaşılan bir sorgu eklendi.
- Blazor'da dokuz bölüm bileşeni, bir site alt bilgisi, bir önbellek ve küçük bir JS modülü eklendi.
- Veri modeli değişmedi; migration yok. Yeni paket yok. PLAN.md'ye dokunulmadı.
- Aynı klasörde başka bir oturum Faz 14'ü (firma özeti) yapıyordu. Bu iş onun bitmesinden sonra Faz 15 olarak commit'lendi. Ortak dosyalarda (`Home.razor`, `MainLayout.razor`, `app.css`) yalnızca bu fazın parçaları eklendi.

## obilet'ten BusTicket'a

Bölümler obilet'teki sırayla, arama kutusu ve haritanın altında gelir:

| obilet | BusTicket | Neden böyle |
|---|---|---|
| Obilet'e özel fırsatlar (kaydırılan kartlar, kategori çipleri) | **BusTicket'a özel fırsatlar**: firma ve güzergâh başına bir kart, kalkış iline göre çipler | Fırsat, firmanın tanımladığı gerçek indirimdir. Kod ya da kampanya yok |
| Dört vaat (7/24 destek, güvenli ödeme…) | **Otobüs yolculuğunuz için BusTicket**: fiyatlar yan yana, onaylı firmalar, koltuğunuz yalnızca sizin, kalkışa kadar iptal | Çağrı merkezi yok, ödeme simülasyon; yalnızca platformun yaptıkları yazıldı |
| Firma logoları | **Seferleri satışta olan firmalar**: renkli firma işareti, güzergâh, il ve sefer sayısı, en düşük fiyat | Firmaların logosu yok; işaret Faz 5'teki `CompanyMark` |
| Popüler otobüs seferleri | **Popüler otobüs seferleri**: en çok seferi olan 12 güzergâh ve en düşük fiyatları | Satır, en ucuz günün arama sonuçlarını açar |
| Ödül bandı | **BusTicket'ta şu an**: firma, il, güzergâh ve satıştaki sefer sayısı, indirimli sefer sayısı | Kazanılmamış bir ödül yerine platformun kendi sayıları |
| Popüler şehirler | **Seferlerin en sık kalktığı iller**: 12 il ve "…ve Türkiye'nin 81 ilinin hepsine" | İle dokununca arama kutusu ve harita o kalkışa geçer, sayfa yukarı kayar |
| Nasıl çalışır | Var olan **Nasıl çalışır?** bölümü | Bölüm başlığı diğerleriyle aynı stile geçti |
| Uygulamayı indir bandı | **Biletleriniz tek yerde**: Hesap oluştur / Giriş yap (yolcuya Biletlerim) | Mobil uygulama kapsam dışı (PLAN §14) |
| Sıkça sorulan sorular | **Sıkça sorulan sorular**: altı soru | Cevaplar kurallardan gelir; firmalar ve iade oranları API'den |
| Son yazılar (blog) | **Rota önerileri**: Kapadokya, Uzungöl, Kaleiçi, Bodrum | Her kartta oraya satışta olan en ucuz sefer; düğme rotayı arama kutusuna yazar |
| Alt bilgi | **Site alt bilgisi**: bölümler, hesap, popüler seferler, firmalar, "ders projesi" satırı | Bütün yolcu sayfalarında; panellerde yok |

## Ne yapıldı

### Sunucu

- **`Application/Trips/PublicTrips.cs` (yeni):** "Satılabilir sefer" kuralı tek yerde: planlanmış, kalkışı gelecekte, firması aktif. Firma yalıtım filtresi bilerek kapatılır (herkese açık sorgu). `TripSearchService` de artık bunu kullanır; davranışı değişmedi.
- **`Application/Trips/TripHighlights.cs` (yeni):** Saf hesaplayıcı. Sefer satırlarını alır, cevabın altı parçasını kurar. Kurallar burada olduğu için veritabanı olmadan birim testlidir:
  - **Sayılar:** firma, il (kalkış ve varış), güzergâh, sefer ve indirimli sefer sayısı.
  - **Fırsatlar:** indirimli seferler firma ve güzergâha göre gruplanır. Her grubun en iyi seferi: tasarruf oranı (`(liste − fiyat) / liste`) en yüksek, eşitse en ucuz, sonra en erken. Kartın günü o seferin Türkiye günü, "tarihine kadar" günü grubun son indirimli seferinin günü. En çok 24.
  - **Popüler güzergâhlar:** en çok sefer önce. Eşitlikte kalkış ve varış illerinin toplam trafiği (kalkan + gelen sefer) büyük olan önce, sonra en düşük fiyat. En çok 12.
  - **En sık kalkılan iller:** sefer sayısı, sonra varış sayısı. En çok 12.
  - **Firmalar:** sefer, güzergâh, il sayısı ve en düşük fiyat. En çok 24.
  - **Varışlar:** her varış ili için en ucuz sefer, kalkış ili ve günü (rota önerileri bunu kullanır).
- **`Application/Trips/TripHighlightsService.cs` (yeni):** Satılabilir ve en az bir boş koltuğu olan seferleri firma ve il adlarıyla tek düz sorguda çeker, `TripHighlights.Build`'e verir.
- **`Application/Tickets/RefundPolicyService.cs` (yeni):** Yapılandırılmış iade kademelerini (`RefundPolicyOptions`) sözleşmeye çevirir.
- **`Api/Controllers/TripControllers.cs`:** `GET api/trips/highlights` eklendi (`TripsController` zaten `[AllowAnonymous]`).
- **`Api/Controllers/RefundPolicyController.cs` (yeni):** `GET api/refund-policy`, herkese açık.
- **Sözleşmeler:** `Contracts/Trips/HighlightContracts.cs` (yeni), `RefundPolicyDto` ve `RefundTierDto` (`TicketContracts.cs`), liste sınırları (`ContractLimits`).

### Blazor

- **`Api/HighlightsCache.cs` (yeni):** Cevap 5 dakika tutulur, hata tutulmaz (`RouteNetworkCache` ile aynı desen). Ana sayfa ve alt bilgi aynı isteği paylaşır.
- **`Ui/HomeHighlights.cs`, `Ui/TravelIdeas.cs`, `Ui/HomeFaq.cs` (yeni):** Kartların metinleri ve bağlantıları saf kayıtlarda kurulur, birim testlidir. Örnekler: "%17 indirim", "23 Aralık tarihine kadar · 14 indirimli sefer", "İstanbul'dan" çipi, "Ankara'dan ₺450", iade cümlesi.
- **`Components/Home/*.razor` (yeni, dokuz bileşen):** `HomeDeals`, `HomeWhy`, `HomeCompanies`, `HomePopularRoutes`, `HomeStats`, `HomeBusyCities`, `HomeAccountCta`, `HomeFaqSection`, `HomeTravelIdeas`.
- **`Layout/SiteFooter.razor` (yeni):** Alt bilgi. `MainLayout` onu panel dışındaki sayfalarda çizer.
  - Bölüm bağlantıları başka bir sayfadan ana sayfanın ilgili bölümünü açar.
  - Popüler seferler ve firmalar önbellekten gelir; API'ye ulaşılamazsa bu iki sütun çizilmez.
- **`Pages/Home.razor`:** Bölümleri sıraya dizer. Öne çıkanlar ve iade kademeleri birbirini beklemeden yüklenir; biri başarısız olursa öbürü çalışır.
  - İl çipi ya da rota önerisi seçilince `_route` değişir; arama kutusu ve harita güncellenir, sayfa `#sefer-ara`'ya kayar.
  - Adres `/#sss` gibi bir bölümle açılmışsa veri gelince oraya kaydırılır (bölümler ancak o zaman var olur).
- **`wwwroot/js/home.js` (yeni):** Kaydırılan satırın okları (`scrollRail`), uçlarda okların gizlenmesi (`data-at-start`, `data-at-end`) ve bir bölüme kaydırma.
- **`wwwroot/media/ideas/*.jpg` (yeni):** Dört fotoğraf, 1200×800 JPEG.
- **`wwwroot/css/app.css`:** "Home below the search (phase 15)" bloğu, kendi hover, dar ekran ve azaltılmış hareket kurallarıyla dosyanın sonunda.

### Tasarım ve hareket

Faz 13'ün kuralları sürer:

- Yalnızca bir yere götüren şey işaretçiye cevap verir.
  - Fırsat kartı ve popüler sefer satırı fareyle 2 piksel yükselir.
  - Basılınca kartlar `scale(0.98)`, çipler `scale(0.97)` olur.
  - Firma ve "neden" kartları tıklanmaz; hareket etmezler.
- Fırsat kartı bir bilet gibidir: kesik çizgi ve iki yanda yarım daire çentikler. Liste fiyatı üstü çizili, fiyat büyük.
- Kaydırılan satır:
  - Geniş ekranda dört kart, tablette üç, telefonda bir kart ve bir sonrakinin ucu görünür.
  - Devamı olan kenar solar.
  - Oklar yalnızca fareli cihazlarda görünür ve sekme sırasına girmez. Klavyede Tab kartları gezer, dokunmatikte satır parmakla kayar.
- Telefonda fırsat çipleri tek satırda yana kayar, üst üste yığılmaz.
- Sorular yerel `<details>` öğesidir. Destekleyen tarayıcıda cevap 250 ms'de kayarak açılır (`::details-content`, `interpolate-size`), ok döner.
- Bölüm başlıkları ve kartlar pencereye girerken yükselir (kaydırmaya bağlı, `animation-timeline: view()`). Aynı satırdaki kartlar biraz arayla gelir. Fırsat kartları bunun dışında: yana kayan kutuda kendi kaydırmalarına bağlanırlardı.
- "Hareketi azalt" açıkken renk değişimleri kalır. Hiçbir şey yükselmez, kaymaz ya da dönmez; cevaplar bir anda açılıp solarak belirir.
- İki temada da çalışır. Sayılar bandı temanın hero renklerini, rota önerilerindeki yer etiketi gecede koyu camı kullanır.

## Bir akışın uçtan uca izi: ana sayfadaki fırsatlar

1. Ziyaretçi `/` adresini açar. `Pages/Home.razor` `OnInitializedAsync` içinde `LoadSectionsAsync`'i çağırır.
2. `HighlightsCache.GetAsync()` 5 dakika içinde bir cevap yoksa `BusTicketApi.GetTripHighlightsAsync()` ile `GET api/trips/highlights` isteğini atar. Alt bilgi de aynı önbelleği kullandığı için istek bir kez gider.
3. API'de `TripsController.Highlights` → `ITripHighlightsService.GetAsync`.
4. `TripHighlightsService`:
   - `PublicTrips.Bookable(db, clock.UtcNow)` ile planlanmış, kalkmamış ve aktif firmaya ait seferleri alır.
   - En az bir koltuğu `Available` olmayanları eler.
   - `Companies` ve iki kez `Cities` ile birleştirip `HighlightTrip` satırlarına çevirir. Fiyatlar DB'de kuruştur, value converter ile `decimal` gelir.
5. `TripHighlights.Build`:
   - İndirimli seferleri firma ve güzergâha göre gruplar.
   - Her grubun en iyi seferini ve son indirimli gününü bulur. Günü `TurkeyTime.ToLocalDate` ile Türkiye gününe çevirir.
   - Tasarruf oranına göre sıralar, 24 ile sınırlar.
6. Cevap `TripHighlightsDto` olarak döner (fırsat başına `TripDealDto`).
7. Blazor'da `HomeDeals` her `TripDealDto`'yu `DealCard.From` ile karta çevirir ("%17 indirim", "Trabzon → Rize", "23 Aralık tarihine kadar"). `DealFilter.From` çipleri kurar.
8. Kart, `TripDateCard.SearchHref` ile en iyi seferin gününün arama sonuçlarını açar (`seferler?kalkis=61&varis=53&tarih=…`). Orada fiyat yine sunucudan gelir; ödenecek tutar karttakiyle aynıdır.
9. Satır çizildikten sonra `HomeDeals.OnAfterRenderAsync` `js/home.js`'in `watchRail` fonksiyonunu çağırır. Kaydırdıkça okların görünürlüğü güncellenir.

## Kararların nedenleri

- **Hepsi tek uçta.** Altı bölüm aynı sefer kümesinden hesaplanır. Tek istek, sayıların birbiriyle tutarlı olmasını sağlar ve sayfayı altı isteğe bölmez.
- **Gruplama bellekte.** Bir seferin Türkiye günü saat dilimi kuralına bağlıdır ve SQLite bunu bilmez. Projenin boyutunda (demo veride 2.338 satıştaki sefer) satırlar küçüktür. Sorgu yalnızca gereken sütunları çeker.
- **Kurallar saf bir sınıfta.** Entegrasyon testleri ortak bir veritabanı kullanır. Bütün platformu toplayan bir ucun sıralamasını orada sınamak kırılgan olurdu. Sıralama kuralları `TripHighlights` birim testlerindedir; uç, kendi veritabanıyla tek bir uçtan uca testle sınanır.
- **Satılabilir sefer kuralı paylaşıldı.** Arama ve öne çıkanlar aynı seferleri satar; kural iki yerde ayrı ayrı değişmesin diye `PublicTrips`'e taşındı.
- **Yalnızca boş koltuklu seferler sayılır.** Haritadaki gibi (Faz 11), satın alınamayan bir sefer fırsat ya da en düşük fiyat olarak gösterilmez.
- **İade kademeleri için açık uç.** SSS'deki oranlar istemcide kopyalanmasın, yapılandırma değişince cevap da değişsin diye. Uç yalnızca yapılandırmayı okur, kişisel veri yoktur.
- **Cevaplar dürüst.** Ödeme sorusu, bunun bir ders projesi olduğunu ve ödemenin simülasyon olduğunu söyler. Yan koltuk ve firma iptali cevapları koddaki kurallardan (`SeatSelectionPolicy`, `TripCancellationService`) doğrulandı.

## Varsayımlar

- Alt bilgi bütün yolcu sayfalarında görünür (giriş ve kayıt kendi düzenini kullanır). Firma ve yönetim panellerinde görünmez.
- obilet'in alt bilgideki değer bandı eklenmedi: ana sayfada "Otobüs yolculuğunuz için BusTicket" bölümünü tekrar ederdi.
- "Tüm kampanyalar" sayfası yok. Fırsatlar en çok 24 karttır ve hepsi satırda kayar.
- Popülerlik, satıştaki sefer sayısıdır. Gerçek satış sayısı kullanılmadı: herkese açık bir uçta satış hacmi göstermek istenmedi.
- "… tarihine kadar", indirimli son seferin günüdür. Firmanın indirim için bir bitiş tarihi yoktur.
- Rota önerilerindeki dört yer sabittir (Nevşehir, Trabzon, Antalya, Muğla). Fiyat ve kalkış ili API'den gelir; o ile satışta sefer yoksa kart bunu yazar.
- Öneriler yalnızca varılan yerde yapılacakları anlatır; yolculuk otobüsledir. Bodrum kartı ilk hâlinde "Ege'de mavi yolculuk" diyordu, bu bir tekne turu demekti. Sonradan "Beyaz evlerin arasında bir kale" oldu. Fotoğrafı da önde büyük bir yelkenli gösterdiği için değişti: yeni fotoğraf tepeden çekilmiş, önde beyaz evler, ortada kale var (Pexels 33135680, Ugur Gurtekin). Pexels bu dosyayı AVIF olarak verdi; öbür dört fotoğraf gibi JPEG'e çevrildi (1200×800, kalite 82). Bir test, önerilerde mavi yolculuk, tekne turu, feribot, gemi ya da uçak geçmediğini denetler.
- Önbellek süresi 5 dakikadır; fiyat ve boş koltuk değişebildiği için uzun tutulmadı.
- Fotoğraflar Pexels lisanslıdır. Kaynak belirtmek zorunlu değildir, yine de her kartta ve README'de fotoğrafçının adı yazar.

## Testler

- **Birim (`UnitTests/Trips/TripHighlightsTests.cs`, 10 test):** fırsat başına en iyi tasarruf, oran sonra fiyat sırası, gece yarısına yakın seferin Türkiye günü, fırsat sınırı, popüler güzergâh sırası ve kalabalık il eşitlik kuralı, en sık kalkılan iller, firmalar, varışların en ucuz seferi, sayılar, boş girdi.
- **Entegrasyon (`IntegrationTests/Trips/TripHighlightsApiTests.cs`, 2 test):**
  - Kendi veritabanında iptal edilmiş sefer, dolu otobüs ve pasif firma da kurulur; hiçbiri sayılmaz.
  - Saat ilerletilince kalkmış sefer fırsattan düşer ve kart bir sonraki indirimli güne geçer.
  - İade kademeleri anonim olarak okunur.
- **Web (`Web.Tests/HomeHighlightsTests.cs`, 13 test):** kart metinleri ve bağlantıları, yıl değişen tarih, çipler ve sınırı, popüler satır, sayı biçimleri, rota önerisi teklifi, fotoğraf bilgileri, iade cümlesi, SSS cevapları, önbelleğin süresi ve hatayı tutmaması.
- Release derlemesi uyarısız. Üç test projesinde toplam 1000 test yeşil.
- **Tarayıcıda doğrulama:** Demo verisiyle ayrı portlarda (API 5082, Web 5092) çalıştırıldı. Doğrulama süresince index.html'deki CSP'ye geçici olarak 5082 eklendi, sonra geri alındı.
  - 17 fırsat ve 5 çip çıktı. Ok ve kenar solması kaydırmayla değişti.
  - Firmalar, popüler seferler, sayılar, iller, sorular, rota önerileri ve alt bilgi gerçek verilerle geldi.
  - "Seferlere bak" arama kutusuna Ankara → Nevşehir yazıp sayfayı yukarı kaydırdı.
  - Arama sonuçlarındaki alt bilgiden "Sıkça sorulan sorular" `/#sss` bölümünü açtı.
  - Gece teması ve 375 piksel genişlik denendi; yatay taşma yok.

## Bilinen eksikler

- Öne çıkanlar her istekte bütün satıştaki seferlerden hesaplanır. Sefer sayısı on binlere çıkarsa sunucuda kısa süreli bir önbellek ya da SQL'de ön gruplama gerekir.
- Önceki bir oturumda başlatılan geliştirme sunucuları (API 7080/5080, Web 7090/5090) hâlâ eski kodla çalışıyor olabilir. Yeni bölümleri görmek için onları yeniden başlatın.
- Rota önerileri kod içinde sabittir; yönetim panelinden düzenlenmez.
