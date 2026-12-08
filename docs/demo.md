# Manuel demo senaryosu

Bu senaryo Blazor arayüzünü uçtan uca gösterir:
- **Yolcu akışı:** arama, koltuk haritası, yan koltuk kuralı, test kartlarıyla satın alma, biletlerim, PDF bilet, bilet iptali ve iade, oturum yönetimi.
- **Firma paneli:** sefer iptali, otobüs tipi editörü, otobüsler, tek ve toplu sefer, işlem kayıtları.
- **Platform paneli:** firmalar, firma yöneticileri, bütün kayıtlar.
- **Görünüm, tema ve hareket:** aydınlık ve karanlık tema, hareketli hero, animasyonlar ve "hareketi azalt" ayarı (19. bölüm).
- **Türkiye haritası ve indirimler:** bu haftanın rotaları, indirimli seferler ve firmaların fiyat listesi (20. bölüm).

Blazor için otomatik arayüz testi kapsam dışıdır (PLAN.md §11). Arayüzün arkasındaki mantık `tests/BusTicket.Web.Tests` içinde birim testleriyle, API ise entegrasyon testleriyle doğrulanır.

Senaryo yaklaşık 40 dakika sürer. Adımlar sırayla yapılmalıdır, çünkü sonraki adımlar önceki adımların verisini kullanır.

## Hazırlık

1. [README](../README.md#ilk-kurulum) içindeki ilk kurulumu yapın: geliştirme sertifikası, `Jwt:SigningKey`, `Seed:PlatformAdmin:*` ve `Seed:Demo:Password` sırları. Aşağıda "demo parolası" dediğimiz, `Seed:Demo:Password` değeridir.
2. Boş bir veritabanıyla başlayın. API kapalıyken:

   ```powershell
   Remove-Item -Recurse -Force src/BusTicket.Api/App_Data
   ```

3. API'yi ve Web'i iki ayrı PowerShell penceresinde başlatın:

   ```powershell
   dotnet run --project src/BusTicket.Api
   ```

   ```powershell
   dotnet run --project src/BusTicket.Web
   ```

   - Beklenen: API penceresinde `Demo data loaded: 3 companies, 2338 trips, 5 accounts, 3 bookings` satırı görünür. API, Development ortamında boş veritabanına demo verisini kendisi yükler. `Seed:Demo:Password is not configured` uyarısı görürseniz parola tanımlı değildir. Parolayı tanımlayıp 2. adımdan tekrar başlayın.

   Senaryonun kullandığı veri (bütün demo verisi [README](../README.md#demo-verisi) içinde):

   | Veri | Değer |
   |---|---|
   | Firma | Anadolu Ekspres |
   | Firma yöneticisi | `firma.yonetici@example.com`, demo parolası |
   | Otobüs tipi | 2+1 Suit, 30 koltuk. Her sırada solda tekli koltuk, sağda ikili koltuk (2-3, 5-6, 8-9 ...) |
   | Seferler | Yarından itibaren 14 gün: Ankara → İstanbul 08:30 (₺650) ve 23:00 (₺590), İstanbul → Ankara 16:00 (₺650). Aynı güzergâhta Karadeniz Hatları'nın 12:00 seferi (₺540, 2+2 düzen) |
   | Dolu koltuklar | Yarınki 08:30 Ankara → İstanbul seferinde 2 (kadın), 6 ve 7 (erkek) |
   | Hazır yolcu | `yolcu@example.com`, demo parolası. İki onaylı rezervasyonu vardır. Senaryo kendi yolcu hesabınızı açarak ilerler, bu hesap hızlı bir göz atma içindir |

4. Tarayıcıda https://localhost:7090 adresini açın. Aşağıda "yarın" dediğimiz gün, API'yi başlattığınız günün ertesi günüdür.

> **Geliştirme sertifikasına güvenmeden denemek için:** API'yi `dotnet run --project src/BusTicket.Api --launch-profile http`, Web'i `dotnet run --project src/BusTicket.Web --launch-profile http` ile başlatın ve http://localhost:5090 adresini açın. Web, düz http sayfasında API'nin http adresini (`Api:HttpBaseUrl`) kullanır.

## 1. Sefer arama

1. Ana sayfada **Nereden** alanına tıklayın.
   - Beklenen: Listede 81 ilin hepsi vardır, çünkü demo verisinde her ilden sefer kalkar (bölgesel hatlar, README). **Tarih** alanında bugünün tarihi yazar ("8 Aralık 2026 Sal" gibi), yanında **Bugün** seçilidir.
2. `ankara` yazıp Ankara'yı seçin, sonra **Nereye** alanına tıklayın.
   - Beklenen: Yalnızca Ankara'dan seferi olan 20 il çıkar: Adana, Afyonkarahisar, Aksaray, Antalya, Çankırı, Çorum, İstanbul, İzmir, Karabük, Kastamonu, Kayseri, Kırıkkale, Kırşehir, Konya, Nevşehir, Samsun, Sivas, Trabzon, Yozgat, Zonguldak. Ankara'nın kendisi, Van ya da Edirne listede yoktur.
   - Büyük/küçük harf ve Türkçe harf fark etmez: `ISTANBUL`, `istanbul` ve `İstanbul` aynı sonucu verir. Listede olmayan bir il yazılırsa (`van`) "Yazdığınıza uyan, seferi olan bir il yok." yazar.
3. İstanbul'u seçin.
   - Beklenen: Arama kutusunun altında **Seferi olan günler** şeridi açılır. Yarından başlayarak 14 gün listelenir. Her kartta gün ("Yarın", "Per" …), tarih, "3 sefer" ve en düşük fiyat **₺540** yazar. Seferi olmayan gün listede yoktur.
   - Şerit yana kayar. İki uçta ok düğmeleri vardır, telefonda da görünür ve parmakla kaydırmak da mümkündür. Klavyede bir karta Tab ile gelince sol/sağ ok tuşları, Home ve End kartlar arasında gezdirir.
   - Şeridin sonunda kesik çerçeveli **Sonraki 30 gün** kartı vardır ("7 Oca – 5 Şub", "Göster"). Demo seferleri 14 gün sürdüğü için tıklayınca şeridin altında "… arasında da satışta sefer yok." yazar, başlıktaki aralık "Önümüzdeki 60 gün" olur.
4. **Tarih** alanına tıklayın.
   - Beklenen: Takvim açılır, hafta pazartesiyle başlar. Bugünden önceki günler seçilemez. Seferi olan günlerin altında yeşil bir nokta vardır, altta "Seferi olan gün" ve "Hepsi dolu" açıklaması durur. Bugün boştur, çünkü demo seferleri yarından başlar.
   - Bir sonraki aya geçin: noktalar o ayın seferli günlerinde de belirir (ay başına bir istek).
   - Bir güne tıklayın: takvim kapanır, alan o günü gösterir, şeritte aynı gün çerçeveyle işaretlenir. O gün bugün ya da yarınsa yandaki düğme de seçili görünür.
5. **Bugün**'e, sonra **Sefer ara**'ya basın.
   - Beklenen: Sonuç sayfası açılır ve "Seçtiğiniz tarihte bu güzergâhta satışta sefer yok." yazar.
6. **Yarın**'a, sonra **Sefer ara**'ya basın.
   - Beklenen: Başlık "Ankara → İstanbul", altında tarih. Şeritte yarın çerçeveyle seçili görünür. İki firmanın üç seferi kalkış saatine göre listelenir:
     - Anadolu Ekspres, 08:30 - 14:00, "5 sa 30 dk", **27 / 30 boş koltuk**, ₺650,00
     - Karadeniz Hatları, 12:00 - 17:30, "5 sa 30 dk", 44 / 44 boş koltuk, ₺540,00
     - Anadolu Ekspres, 23:00 - 04:30, "5 sa 30 dk (+1 gün)", 30 / 30 boş koltuk, ₺590,00. Bu sefer indirimlidir: fiyatın üstünde üstü çizili ₺650 ve "%9 indirim" rozeti vardır.
   - Saatler İstanbul saatidir. API UTC döner, arayüz çevirir.
7. Şeritte başka bir güne tıklayın.
   - Beklenen: Sonuçlar hemen o güne geçer (Sefer ara gerekmez). Adres, başlık ve tarih alanı o günü gösterir.
8. **Nereden** alanındaki yuvarlak **×** düğmesine basın, sonra **Nereden**'e tıklayın.
   - Beklenen: Alan boşalır. Liste yalnızca İstanbul'a seferi olan 13 ili gösterir: Ankara, Bolu, Bursa, Çanakkale, Düzce, Edirne, Eskişehir, İzmir, Kırklareli, Kocaeli, Sakarya, Tekirdağ, Yalova. Ekran okuyucu × düğmesini "Temizle" diye okur.
9. **Nereden**'i boş bırakıp **Sefer ara**'ya basın.
   - Beklenen: Nereden alanının çerçevesi kırmızı olur, altında "Aramak için kalkış ve varış şehrini seçin." yazar. Sayfa değişmez.
10. **Nereden** İstanbul, **Nereye** Trabzon seçin ve ⇄ ile yerlerini değiştirin.
    - Beklenen: Trabzon'dan İstanbul'a sefer yoktur (listelerden seçilerek bu rota kurulamaz, yer değiştirme ise bu yönü dener): "Önümüzdeki 30 günde bu güzergâhta satışta sefer yok. Sonraki günlere bakabilir ya da başka bir güzergâh deneyebilirsiniz." Yanında **Sonraki 30 gün** kartı vardır.
    - İsterseniz firma yöneticisiyle (14. bölüm) Trabzon → İstanbul için 40 gün sonrasına bir sefer ekleyip **Sonraki 30 gün**'e tıklayın. O gün şeritte belirir ve klavye odağı ona geçer. İl listeleri yeni rotayı en geç 5 dakika sonra ya da sayfa yenilenince gösterir.
11. **Nereden** ve **Nereye**'yi temizleyip önce **Nereye**'ye tıklayın.
    - Beklenen: Liste 81 ili gösterir, her ile sefer gider. Trabzon'u seçince **Nereden** listesi yalnızca Trabzon'a seferi olan sekiz ili gösterir: Ankara, Artvin, Bayburt, Erzurum, Giresun, Gümüşhane, İstanbul, Rize.

## 2. Koltuk haritası (giriş yapmadan)

1. 08:30 seferinde **Koltuk seç**'e tıklayın.
   - Beklenen: Otobüs yukarıdan görünür. Geniş ekranda yatay durur (Faz 13): ön taraf solda, şoför tarafı altta, koridor ortadaki boş sıradır. Telefonda ön taraf üsttedir ve koridor boş sütundur.
   - **2** pembe (dolu, kadın), **6** ve **7** mavi (dolu, erkek).
   - **3** pembe kesikli çerçeveli: boş ama yalnızca kadın yolcu oturabilir, çünkü yanındaki 2'de kadın yolcu var.
   - **5** mavi kesikli çerçeveli: yalnızca erkek yolcu.
   - Fareyle koltuğun üzerine gelince açıklama çıkar, örneğin "Koltuk 3: boş, yalnızca kadın yolcu (erkek yolcu için seçilemez)".
2. Boş bir koltuğa tıklayın.
   - Beklenen: "Koltuk seçmek için yolcu hesabınızla giriş yapın." Haritanın altındaki kartta **Giriş yap** ve **Hesap oluştur** düğmeleri vardır.

## 3. Hesap oluşturma

1. **Hesap oluştur**'a tıklayın. Adres `kayit?returnUrl=/sefer/...` olur.
2. Ad soyad ve e-posta girin, parolaya `kisa`, tekrarına `farkli` yazıp **Hesap oluştur**'a basın.
   - Beklenen: Yazarken parola alanlarının altındaki liste ("En az 10 karakter", "İki parola aynı") eksik maddeleri boş bırakır, karşılanınca yeşil tik koyar. Gönderince "Parola 10-128 karakter olmalı." ve "Parolalar eşleşmiyor." çıkar. Bu kontroller istemcidedir. Sunucu aynı kuralları ayrıca uygular. Göz düğmesi yazılanı gösterir ya da gizler.
3. En az 10 karakterlik bir parolayı iki alana da yazıp gönderin.
   - Beklenen: Aynı sefer sayfasına geri dönülür. Sağ üstte **Biletlerim** ve adınız görünür. Haritanın altındaki kart artık "Yolcu bilgileri" ve "Ödeme"dir (geniş ekranda yan yana).

## 4. Yan koltuk kuralı (arayüz)

1. **3** numaralı koltuğa tıklayın.
   - Beklenen: Koltuk yeşile döner (seçili). "Koltuk 3" kartında **Kadın** seçili gelir, **Erkek** seçilemez. Altta "Yan koltukta kadın yolcu oturuyor; bu koltuğa yalnızca kadın yolcu oturabilir." yazar.
2. **5** numaralı koltuğa tıklayın.
   - Beklenen: Bu kez **Erkek** seçili gelir, **Kadın** seçilemez.
3. Ad alanlarını boş bırakıp **Satın al**'a basın.
   - Beklenen: İstek gönderilmez. Ad alanları kırmızı olur, **Satın al** düğmesinin üstünde eksikler listelenir.
4. Bir koltuğa tekrar tıklayın, seçim kalkar. Tekrar seçin. En fazla 5 koltuk seçilebilir. Altıncıda "Tek seferde en fazla 5 koltuk alabilirsiniz." çıkar.

## 5. Reddedilen ödeme

1. 3 ve 5 seçili olsun, iki yolcunun adını yazın.
2. **Ödeme** bölümünde **Reddedilen kart**'ı seçin. Bu bir simülasyondur, kart numarası istenmez. Seçenek yalnızca hangi test token'ının (`tok_declined`) gönderileceğini belirler.
3. **Satın al**'a basın.
   - Beklenen: Düğmede kısa bir süre "Ödeme alınıyor…" görünür, sonra "Ödemeniz reddedildi. Farklı bir kartla tekrar deneyebilirsiniz." yazar.
   - Koltuklar seçili kalır. Sunucu, ödeme reddedilince koltukları serbest bırakmıştır ve harita kendini tazelemiştir.

## 6. Başarılı satın alma

1. **Başarılı ödeme**'yi seçip **Satın al**'a basın.
   - Beklenen: Bilet sayfasına geçilir. Üstte yeşil şeritte "Ödemeniz alındı, biletiniz oluşturuldu." yazar. Altında kâğıt bilet görünümü: 6 karakterlik PNR, güzergâh, İstanbul saatiyle kalkış/varış ve toplam **₺1.300,00**; altında iki yolcu kartı (koltuk, yolcu, cinsiyet, ₺650,00, "Geçerli") vardır.
   - Reddedilen denemeden sonra arayüz yeni bir `Idempotency-Key` üretir. Aynı anahtarla tekrar denenseydi sunucu ilk sonucu (red) döndürürdü (PLAN.md §6.2).
2. Sağ üstten **Biletlerim**'e gidin.
   - Beklenen: Onaylanan rezervasyon küçük bir bilet olarak (firma, saatler, PNR, koltuklar) listelenir. Altta "Tamamlanmayan işlemler" tablosunda reddedilen deneme "Başarısız" olarak görünür.

## 7. Yan koltuk kuralı (sunucu) ve koltuk yarışı

İkinci bir kullanıcı gerekir. Tarayıcının **gizli penceresini** açın: gizli pencerenin localStorage'ı ayrıdır, oturumlar karışmaz.

1. **Normal pencerede** yarınki 08:30 seferini açın. **9** numarayı seçin, adı yazın, **Kadın**'ı seçin. Henüz satın almayın.
2. **Gizli pencerede** aynı seferi açın, başka bir e-postayla üye olun, **8** numarayı **Erkek** bir yolcuyla, **Başarılı ödeme** ile satın alın.
3. **Normal pencerede** **Satın al**'a basın.
   - Beklenen: "Yan koltukta karşı cinsten bir yolcu oturuyor; bu koltuk seçilemez. (Koltuk: 9)". Arayüz isteği kendi kontrolünden geçirmişti, ama koltuk haritası eskiydi. Kuralı sunucu yeniden değerlendirdi ve 422 döndü.
   - Harita tazelenir: 8 mavi (dolu), 9'un altında artık "yalnızca erkek yolcu" uyarısı vardır.
4. Normal pencerede 9'u seçimden çıkarın. İki pencerede de **10** numarayı seçip adları yazın. Önce gizli pencerede, sonra normal pencerede satın alın.
   - Beklenen: İkinci satın alma "Seçtiğiniz koltuk artık müsait değil. Lütfen başka bir koltuk seçin. (Koltuk: 10)" alır, 10 seçimden çıkarılır: "Şu koltuklar artık müsait değil ve seçiminizden çıkarıldı: 10." Para çekilmez.

## 8. PDF bilet ve iptal

Normal penceredeki ilk hesapla devam edin. Bu bölümdeki iade oranı, yarınki 08:30 seferine kalan süreye bağlıdır: kalkışa 12 saat ve daha fazla varsa %90, 2 ile 12 saat arasıysa %50.

1. **Biletlerim**'den 6. adımda aldığınız PNR'yi açın.
   - Beklenen: Her yolcu kartında **PDF** ve **İptal et** düğmeleri, kartların altında "Biletinizi kalkıştan önce iptal edebilirsiniz. İade tutarı kalkışa kalan süreye göre belirlenir ve iptal onayından önce gösterilir." yazar.
2. Koltuk 5'in kartında **PDF**'e tıklayın.
   - Beklenen: `bilet-<PNR>-koltuk-5.pdf` iner. Dosyada güzergâh, İstanbul saatiyle kalkış ve varış, yolcu adı, koltuk, "650,00 TL" ve bir QR kodu vardır. QR yalnızca PNR, bilet ve koltuk numarasını içerir.
3. Koltuk 3'ün kartında **İptal et**'e tıklayın.
   - Beklenen: Onay penceresinde "3 numaralı koltuktaki <ad> adına kesilen bilet iptal edilecek. Ödediğiniz ₺650,00 tutarın %90 kadarı, yani ₺585,00 kartınıza iade edilecek. Bu işlem geri alınamaz." yazar. Kalkışa 12 saatten az varsa oran %50, tutar ₺325,00 olur.
   - Tutarı arayüz hesaplamaz, sunucudan alır (`GET /api/tickets/{id}/refund-quote`).
4. **Vazgeç**'e basın.
   - Beklenen: Hiçbir şey değişmez.
5. Tekrar **İptal et**'e, sonra **Bileti iptal et**'e basın.
   - Beklenen: "Bilet iptal edildi. ₺585,00 kartınıza iade edildi." (ya da ₺325,00). Koltuk 3'ün kartı soluklaşır, durumu "İptal edildi" olur ve altında "İade: ₺585,00 (%90) · İade edildi" yazar. Bu kartın düğmeleri kaybolur. Koltuk 5 etkilenmez.
6. **Biletlerim**'e dönün.
   - Beklenen: Rezervasyonun kartında "1 bilet iptal edildi" etiketi görünür.
7. Ana sayfadan yarınki Ankara → İstanbul 08:30 seferini açın.
   - Beklenen: 3 numaralı koltuk yeniden boştur ve satılabilir. Yanındaki 2'de kadın yolcu olduğu için hâlâ "yalnızca kadın yolcu" uyarısı taşır.

## 9. Oturum

1. Normal pencerede **Biletlerim** açıkken sayfayı yenileyin (F5).
   - Beklenen: Oturum açık kalır. Uygulama localStorage'daki refresh token'la sessizce yeni bir access token alır.
2. Geliştirici araçlarında (F12) **Application → Local Storage** bölümüne bakın.
   - Beklenen: Yalnızca `busticket.refreshToken` vardır. Access token hiçbir yerde saklanmaz, yalnızca bellektedir.
3. Hesap menüsünden **Parola değiştir**'e gidin. Mevcut parolayı yanlış girin.
   - Beklenen: "Mevcut parolanız hatalı." Doğru parolayla: "Parolanız değiştirildi." Sunucu bu hesabın bütün refresh token'larını iptal eder, bu sekme yeni oturumla devam eder.
4. Hesap menüsünden **Çıkış yap**.
   - Beklenen: Ana sayfaya dönülür, localStorage boşalır. Sunucu, refresh token ailesini iptal eder.
5. Adres çubuğuna `https://localhost:7090/biletlerim` yazın.
   - Beklenen: Giriş sayfasına yönlendirilirsiniz (`giris?returnUrl=%2Fbiletlerim`). Hatalı parolayla: "E-posta veya parola hatalı ya da hesabınız geçici olarak kilitlendi." Doğru parolayla giriş yapınca Biletlerim'e dönülür.
6. Çıkış yapın ve `https://localhost:7090/giris?returnUrl=//ornek.com` adresiyle giriş yapın.
   - Beklenen: Ana sayfaya gidilir. Yalnızca uygulama içi adreslere dönülür (açık yönlendirme yok).

## 10. Yolcu olmayan hesap

1. Çıkış yapın ve `firma.yonetici@example.com` ile demo parolasıyla giriş yapın.
   - Beklenen: Menüde **Biletlerim** yoktur. `/biletlerim` adresinde "Bu sayfa yolcu hesapları içindir." yazar. Sefer sayfasında "Bilet satın almak için yolcu hesabıyla giriş yapmalısınız." görünür.
   - Bunlar yalnızca arayüz kolaylığıdır. API aynı istekleri `403` ile reddeder.

## 11. Firma seferi iptal ediyor (firma paneli)

10. adımdaki `firma.yonetici@example.com` oturumuyla devam edin.

1. Ana sayfadaki "Firma paneline gidin" bağlantısına ya da menüdeki **Firma paneli**'ne tıklayın.
   - Beklenen: **Seferler** sayfası açılır. Üstte panel sekmeleri vardır: Seferler, Otobüsler, Otobüs tipleri, İşlem kayıtları. Liste bugünden başlar, saatler İstanbul saatidir.
2. Yarınki 08:30 Ankara → İstanbul seferini bulun.
   - Beklenen: **Satılan** sütununda 6 / 30 yazar, durum "Planlandı"dır. Satışı başladığı için düzenleme ve silme düğmeleri yoktur, yalnızca **İptal et** ve kayıt geçmişi düğmesi vardır. Henüz satışı olmayan seferlerde düzenleme ve silme düğmeleri de görünür.
3. **İptal et**'e tıklayın.
   - Beklenen: "Ankara → İstanbul, <yarın> 08:30 seferi iptal edilecek. Satılmış 6 biletin tamamı iptal edilir ve ücretleri tam olarak iade edilir. Bu işlem geri alınamaz."
4. **Seferi iptal et**'e basın.
   - Beklenen: "Sefer iptal edildi. 6 bilet iptal edildi, ₺3.900,00 iade edildi." 6 bilet şunlardır: demo verisindeki doluluk yolcusunun 3 bileti, sizin koltuk 5'iniz ve gizli penceredeki yolcunun 8 ve 10 numaralı biletleri. Daha önce iptal ettiğiniz koltuk 3 bu sayıya girmez.
   - Seferin durumu "İptal edildi" olur, **İptal et** düğmesi kaybolur. Sunucu ikinci bir iptali zaten `409 trip_already_cancelled` ile reddeder, iadeler tekrarlanmaz.
5. Çıkış yapın ve ilk yolcu hesabıyla (9. adımda değiştirdiğiniz parolayla) giriş yapın. **Biletlerim**'e gidin.
   - Beklenen: Rezervasyonun kartında "Sefer iptal edildi" etiketi görünür.
6. Rezervasyonu açın.
   - Beklenen: Üstte "Bu sefer firma tarafından iptal edildi. Biletlerinizin ücretinin tamamı iade edilir…" uyarısı vardır. Koltuk 5'in kartında "Firma iptal etti" ve "İade: ₺650,00 (%100) · İade edildi" yazar. Koltuk 3 kendi iadesini korur, ikinci kez iade edilmez. Hiçbir kartta düğme yoktur.
7. Ana sayfada yarın için Ankara → İstanbul araması yapın.
   - Beklenen: Yalnızca 12:00 (Karadeniz Hatları) ve 23:00 seferleri listelenir. İptal edilen sefer artık satılmaz.

## 12. Otobüs tipi editörü

Çıkış yapın ve yeniden `firma.yonetici@example.com` ile giriş yapın. **Firma paneli → Otobüs tipleri**.

1. Listeye bakın.
   - Beklenen: "2+1 Suit", 30 koltuk, 2 otobüs. Otobüslerde kullanıldığı için **Sil** devre dışıdır. Üzerine gelince "Otobüslerde kullanılan tip silinemez." yazar.
2. **Yeni otobüs tipi**'ne tıklayın.
   - Beklenen: 13 sıralı bir 2+1 düzen hazır gelir. Ön taraf üsttedir. Tekli koltuk 1. sütunda, koridor 2. sütunda, ikili koltuklar 3. ve 4. sütunlardadır.
3. **Düzen**'de 2+2'yi seçin, **Sıra**'yı 10 yapıp **Uygula**'ya basın.
   - Beklenen: 40 koltuk. Koridor 3. sütundur. Her sırada 1-2 ve 3-4 yan yana eşlidir.
4. 10. sıranın koridor hücresine (3. sütun) tıklayın.
   - Beklenen: Buraya 41 numaralı koltuk eklenir. Son sıra artık beş kişilik arka sıradır.
5. **Yan yana koltukları eşle** modunu seçin. Önce yeni eklediğiniz 41 numaralı koltuğa, sonra 9. sıradaki bir koltuğa tıklayın.
   - Beklenen: "Yan yana koltuklar aynı sırada ve bitişik sütunlarda olmalı." 41 seçili kalır. Ona tekrar tıklayınca seçim kalkar.
   - Bu modda eşli bir koltuğa ilk tıklama, o koltuğun eşini kaldırır.
6. **Otomatik eşle**'ye, sonra **Numaraları sırala**'ya basın.
   - Beklenen: Son sıra soldan 37-38 ve 39-40 olarak eşlenir, 41 tekli kalır. Numaralar önden arkaya, soldan sağa sıralanır.
7. **Ad** alanına `2+2 Arka Beşli` yazıp **Kaydet**'e basın.
   - Beklenen: "Otobüs tipi oluşturuldu." Listede 41 koltuk, 0 otobüs görünür.

## 13. Otobüsler

1. **Otobüsler**'e gidin. **Plaka**'ya `34 dmo 41` yazın, **Otobüs tipi** olarak "2+2 Arka Beşli"yi seçip **Ekle**'ye basın.
   - Beklenen: Listede "34 DMO 41" görünür. Plaka büyük harfe çevrilir ve boşluklar düzenlenir.
2. Aynı plakayı tekrar ekleyin.
   - Beklenen: "Bu plakayla kayıtlı bir otobüs zaten var."
3. "06 ABC 101" satırında **Sil**'e basın ve onaylayın.
   - Beklenen: "Seferi olan otobüs silinemez; bunun yerine pasifleştirebilirsiniz." Otobüs silinmez.

## 14. Tek ve toplu sefer

1. **Seferler → Yeni sefer**:
   - **Kalkış tarihi:** bir hafta sonrası.
   - **Nereden:** İzmir. **Nereye:** İzmir.
   - **Otobüs:** 34 DMO 41.
   - **Kalkış saati:** 10:00. **Süre:** 8 saat 0 dakika. **Fiyat:** 700.

   **Seferi oluştur**'a basın.
   - Beklenen: İstek gönderilmez, "Kalkış ve varış şehri aynı olamaz." yazar.
2. **Nereye**'yi Ankara yapıp tekrar **Seferi oluştur**'a basın.
   - Beklenen: "Sefer oluşturuldu ve satışa açıldı." Liste açılır. Liste bugünden başlar ve sayfada 20 sefer gösterir. Yeni seferi görmek için **Başlangıç**'ı o güne ayarlayıp **Göster**'e basın. Sefer "0 / 41" ile görünür.
3. Bu seferde düzenleme düğmesine tıklayın. Fiyatı 750 yapıp **Kaydet**'e basın.
   - Beklenen: "Sefer kaydedildi." Form, kalkışı İstanbul saatiyle (10:00) gösterir. Satışı başlamış bir seferin düzenleme sayfasında ise form kilitlidir ve nedeni yazar.
   - Aynı formda **İndirimsiz fiyat** alanına 700 yazıp **Kaydet**'e basın. Beklenen: İstek gönderilmez, "İndirimsiz fiyat, satış fiyatından yüksek olmalı." yazar.
   - 850 yapıp kaydedin. Beklenen: Listede fiyatın üstünde üstü çizili ₺850 ve "%11 indirim" görünür. Yolcu aramasında da sefer böyle görünür, bilet yine ₺750'ye satılır. **Kayıt geçmişi**'nde "İndirimsiz fiyat: — → ₺850,00" satırı vardır. Alanı boşaltıp kaydedince indirim kalkar.
4. **Toplu sefer**:
   - İzmir → Ankara, 34 DMO 41, 10:00, 8 saat, 700 TL.
   - **İlk gün:** iki hafta sonrası. **Son gün:** dört hafta sonrası.
   - **Günler:** yalnızca Çarşamba ve Cuma.
   - Beklenen: Altta "N sefer oluşturulacak." yazar. Günleri değiştirdikçe sayı güncellenir.
5. **Seferleri oluştur**'a basın.
   - Beklenen: "N sefer oluşturuldu ve satışa açıldı." Seferler listede görünür.
6. Aynı toplu seferi bir kez daha oluşturmayı deneyin.
   - Beklenen: "Otobüsün bu saatlerde başka bir seferi var. (Tarih: …)". Parantez içinde çakışan günler sırayla yazar, yani 5. adımda oluşan her Çarşamba ve Cuma. On günden fazlası varsa ilk on gün ve "ve N gün daha" yazar. Hiçbir sefer oluşmaz: toplu sefer ya hep ya hiç çalışır.

## 15. İşlem kayıtları (firma)

1. **İşlem kayıtları**'na gidin.
   - Beklenen: En yeni kayıt üsttedir. Bu adımlardaki işlemler Türkçe görünür:
     - "Sefer · Oluşturuldu": Kalkış İzmir, Varış Ankara, Otobüs 34 DMO 41, İstanbul saatiyle kalkış ve varış, ₺700,00.
     - "Sefer · Güncellendi": Fiyat ₺700,00 → ₺750,00.
     - "Otobüs · Oluşturuldu": Plaka 34 DMO 41.
     - "Otobüs tipi · Oluşturuldu": Koltuk sayısı 41. Koltuk düzeni "10 sıra, 5 sütun, 20 çift" olarak özetlenir, tıklayınca tamamı açılır.
   - **Yapan** sütununda "Firma yöneticisi" ve e-postası vardır. IP sütunu yoktur, IP'yi yalnızca platform yöneticisi görür.
2. **Kayıt türü**'nden "Sefer"i seçip **Göster**'e basın. 11. adımda iptal ettiğiniz seferin satırını bulun.
   - Beklenen: "Sefer · Güncellendi", Durum: Planlandı → İptal edildi.
   - Aynı zamanda "Bilet" ve "İade" kayıtları da yazılmıştır: biletler "Firma iptal etti", iadeler %100 "Sefer iptali". Yolcuların bu kayıtları da firmanın kayıtlarındadır, çünkü veri seferin firmasına aittir. Yolcu adı ve e-postası hiçbir kayıtta görünmez, yolcunun yaptığı işlemlerde **Yapan** yalnızca "Yolcu" der.
3. Satırdaki geçmiş düğmesine tıklayın.
   - Beklenen: Yalnızca o kaydın geçmişi listelenir. Üstte "Yalnızca bu kayıt: …" etiketi çıkar, kapatınca filtre kalkar. **Seferler** sayfasındaki geçmiş düğmesi de aynı listeyi açar.

## 16. Platform paneli

Çıkış yapın ve `Seed:PlatformAdmin:Email` hesabıyla giriş yapın. Menüde **Yönetim** görünür.

1. **Yönetim → Firmalar**. **Firma adı**'na `anadolu ekspres` yazıp eklemeyi deneyin.
   - Beklenen: "Bu adla kayıtlı bir firma zaten var." Firma adı büyük/küçük harf farkı gözetilmeden tekildir.
2. `Demo Turizm` adıyla firma ekleyin ve firmaya tıklayın.
   - Beklenen: "Firma bilgileri", "Yeni firma yöneticisi" ve "Firma yöneticileri" bölümleri. Henüz yönetici yoktur.
3. Bir yönetici ekleyin (ad soyad, e-posta, en az 10 karakterlik ilk parola).
   - Beklenen: "<e-posta> yönetici olarak eklendi." Yönetici "Aktif" olarak listelenir.
4. Yöneticinin satırında **Pasifleştir**'e basın ve onaylayın.
   - Beklenen: Onay penceresi yöneticinin artık oturum açamayacağını ve açık oturumlarının hemen geçersiz olacağını söyler. Sonra durum "Pasif" olur, düğme **Aktifleştir**'e döner.
5. Firma adını `Demo Turizm AŞ` yapıp **Adı kaydet**'e basın.
   - Beklenen: "Firma adı kaydedildi." Başlık yeni adı gösterir.
6. **Yönetim → İşlem kayıtları**.
   - Beklenen: Bütün firmaların kayıtları. **Firma** ve **IP** sütunları vardır. Demo verisinin kayıtlarında **Yapan** "Sistem", IP "—" olur, çünkü veri bir HTTP isteğiyle değil API açılırken yazıldı.
     - "Firma · Oluşturuldu" ve "Firma · Güncellendi": Ad: Demo Turizm → Demo Turizm AŞ.
     - Yönetici için üç kullanıcı kaydı: "Oluşturuldu", "Rol: — → Firma yöneticisi", "Durum: Aktif → Pasif".
   - **Firma** filtresinden "Anadolu Ekspres"i seçip **Göster**'e basın: yalnızca o firmanın kayıtları kalır.
   - Kayıtlar değiştirilemez ve silinemez. Arayüzde de API'de de bunun için bir yol yoktur.

## 17. Dar ekran

1. Tarayıcının geliştirici araçlarında (F12) cihaz görünümünü açın (`Ctrl+Shift+M`) ve 375 piksel genişliğinde bir telefon seçin. Platform yöneticisi oturumuyla **Yönetim → Firmalar**'a ve bir firmanın ayrıntısına bakın.
   - Beklenen: Sayfa yana kaymaz. Ana sayfanın arama kutusunda Nereden ile Nereye alt alta, ⇄ sağdadır. Tarih alanı tam satırdır, altında **Bugün | Yarın** ve **Sefer ara** yan yanadır. Tablolar her satırı "başlık: değer" satırlarından oluşan bir kart olarak gösterir, düğmeler kartın sağ altındadır. Üst çubukta yalnızca simgeler görünür.
2. Firma yöneticisi ile **Seferler** ve **İşlem kayıtları**'na, ilk yolcu hesabıyla bir rezervasyonun ayrıntısına bakın.
   - Beklenen: Aynı kart görünümü. Bilet kartında **PDF** ve **İptal et** düğmeleri görünür, yana kaydırmak gerekmez.
3. Cihaz görünümünü kapatın.
   - Beklenen: Tablolar yeniden sütunlu görünür.

## 18. API'ye ulaşılamadığında

1. API penceresinde `Ctrl+C` ile API'yi durdurun ve Web'de ana sayfayı yenileyin.
   - Beklenen: "Sunucuya ulaşılamıyor. Bağlantınızı kontrol edip tekrar deneyin." Oturum bilgisi silinmez. API tekrar açılıp sayfa yenilenince oturum geri gelir.

## 19. Görünüm, tema ve hareket

Bu bölüm diğerlerinden bağımsızdır, istediğiniz zaman yapılabilir.

1. Oturumu kapalıyken ana sayfayı açın.
   - Beklenen: Sabah teması: lagün mavisi, beyaz ve pembe. Üst çubukta **Giriş yap** ve **Hesap oluştur** (lagün mavisi). Hero bütün ekranı kaplar. Arkada turkuaz kıyıda kıvrılan bir yolun drone çekimi döngüde oynar. Solda beyaz bir perde, sağ üstte pembe bir ışık vardır.
   - Solda yazılar sırayla gelir: "BusTicket · 81 ilde otobüs bileti", "Türkiye'yi BusTicket ile güvenle gezin.", kısa bir açıklama ve dört rozet ("Platformca onaylı firmalar" …), en son **Sefer ara** ve **Nasıl çalışır?**.
2. **Sefer ara**'ya basın.
   - Beklenen: Sayfa yumuşakça "Nereye gidiyorsunuz?" bölümüne kayar, adres `/#sefer-ara` olur. **Nasıl çalışır?** üç adımın olduğu bölüme kaydırır.
3. Üst çubuktaki ay simgesine basın.
   - Beklenen: Bütün sayfa gece temasına geçer: siyah, koyu mor ve altın. Simge güneşe döner, düğmenin adı "Aydınlık temaya geç" olur. Hero'da sabah videosu solar, yerine turuncu lambalı bir köprünün altından geçen otoyolun sakin gece videosu gelir. Başlığın ikinci satırı ve **Sefer ara** altın, **Hesap oluştur** lila olur.
   - Geliştirici araçlarının Ağ sekmesinde media/hero-night.mp4 yalnızca bu anda istenir. Sayfa ilk açıldığında yalnızca hero-day.mp4 inmiştir.
4. Sayfayı yenileyin, sonra adres çubuğuna bir bilet adresi yazıp (`/biletlerim/...`) doğrudan açın.
   - Beklenen: İki durumda da sayfa en baştan karanlık açılır, bir an beyaz görünmez. Tarayıcının localStorage'ında `busticket.theme` = `dark` vardır. Tekrar basınca aydınlığa döner.
5. Tarayıcıyı telefon genişliğine getirin (geliştirici araçlarında cihaz görünümü).
   - Beklenen: Üst çubukta yine **Giriş yap** ve **Hesap oluştur** yazıları vardır. Hero ekranı kaplar. Perde yukarıdan aşağı açılır, sabahta deniz ve kıyı, gecede yolun kıvrımı görünür. Sayfa yana kaymaz.
6. Bir güzergâh ve gün seçin, bir sefer açın, koltuk seçin ve satın alın (6. bölüm).
   - Beklenen: Sayfalar bir kez hafifçe solarak gelir. Seçilen koltuk yeşil olur ve hafifçe yerine oturur. Basılan düğmeler bir an küçülür. Satın almadan sonra yeşil başarı şeridi ve onay simgesi belirir. Ana sayfa dışında hareket yalnızca bunlardır.
7. Firma ya da platform panelini açın.
   - Beklenen: Panel sayfaları animasyonsuz açılır. Sık kullanılan ekranlar beklemez. Sayfa aşağı kaydırılınca sekme çubuğu üst çubuğun altında kalır, arkasından içerik görünmez.
8. İşletim sisteminde hareketi azaltın (Windows: **Ayarlar → Erişilebilirlik → Görsel efektler → Animasyon efektleri** kapalı) ve sayfayı yenileyin.
   - Beklenen: Hiçbir şey kaymaz ya da büyüyüp küçülmez. Sayfalar, pencereler, başarı şeridi ve hero yazıları yalnızca solarak gelir. Hero'da video hiç yüklenmez, yerinde videonun durağan karesi görünür (Ağ sekmesinde .mp4 isteği yoktur). **Sefer ara** kaydırmadan atlar.

## 20. Türkiye haritası ve indirimli seferler

Bu bölüm diğerlerinden bağımsızdır. Oturum gerekmez. Demo seferleri yarından başladığı için "bu hafta" yarından itibaren altı gündür.

1. Ana sayfada **Sefer ara**'ya basın ya da aşağı kaydırın. Arama kutusunu boşaltın.
   - Beklenen: Arama kutusunun altında eğik, kalın bir Türkiye haritası. 81 ilin sınırları görünür, altında levhanın yan yüzü ve gölgesi vardır. Üstünde "Haritadan kalkış şehrinizi seçin" yazar. Altında "Bu hafta nereye gidebilirsiniz?" açıklaması.
2. Haritada İstanbul'a tıklayın.
   - Beklenen: **Nereden** alanında "İstanbul" yazar. Haritada İstanbul'dan 16 şehre yükselen yaylar çizilir, üzerlerinde kalkıştan varışa akan bir ışık döner. Kocaeli, Edirne, Çanakkale, Samsun ve Antalya'nın yayı, ili ve etiketi pembedir (indirimli), diğerleri lagün mavisidir. Varışlarda şehir adı ve en düşük fiyat yazar ("Kocaeli ₺250", "Bursa ₺320" …). Kalabalık batıda bazı etiketler noktanın sağında ya da solunda bayrak gibi durur, hiçbiri birbirinin üstüne binmez. Önce indirimliler, sonra ucuzlar yer alır; yer bulamayanların (Yalova, Sakarya, Ankara) yalnızca yayı ve noktası görünür.
   - Haritanın altında "İstanbul'dan bu hafta", tarih aralığı ve "16 rota, 5 indirimli". Kartlar en ucuzdan pahalıya: Kocaeli ₺250 (üstü çizili ₺300, "%16 indirim"), Tekirdağ ₺280, Yalova ₺280, Sakarya ₺300, Bursa ₺320 …
3. Haritada Ankara iline ya da altındaki Ankara kartına tıklayın.
   - Beklenen: **Nereye** alanında "Ankara" yazar. Haritada yalnızca İstanbul → Ankara yayı kalır. Listenin başlığı "İstanbul → Ankara", altında "Bu hafta firmaların fiyatları" olur: Anadolu Ekspres, 6 sefer, en uygun seferin günü ve saati, ₺650,00. Arama kutusunun gün şeridi de açılır.
4. Arama kutusundaki yer değiştirme düğmesine basın.
   - Beklenen: Harita Ankara → İstanbul'u gösterir, yay pembedir. İki firma: Karadeniz Hatları ₺540,00 ve Anadolu Ekspres ₺590,00 (üstü çizili ₺650, "%9 indirim"). İkinci firmanın fiyatı daha yüksek olsa da indirimli bir seferi olduğu için rota indirimli renktedir.
5. Anadolu Ekspres satırına tıklayın.
   - Beklenen: O günün arama sonuçları açılır (`/seferler?kalkis=6&varis=34&tarih=…`). 23:00 seferinde üstü çizili ₺650 ve "%9 indirim" vardır. Seferi açınca sefer sayfasında da aynı fiyat görünür.
6. Ana sayfaya dönüp **Tüm rotalar**'a basın.
   - Beklenen: "20 rota, 4 indirimli". Kartlar en ucuzdan pahalıya: Kırıkkale ₺230, Çankırı ₺300 (pembe, üstü çizili ₺360), Kırşehir ₺350 … İstanbul ₺540 (pembe, "indirimli sefer var") … Trabzon ₺850.
7. Haritada seferi olmayan bir ile, örneğin Van'a tıklayın.
   - Beklenen: Soluk, kesik bir yay ve "Van · sefer yok" etiketi. Listede bu hafta bu rotada boş koltuklu sefer olmadığı yazar. Van'a tekrar tıklayınca bütün rotalara dönülür.
8. Haritada kalkış iline, Ankara'ya yeniden tıklayın (ya da üzerindeki "Kalkış Ankara" etiketine).
   - Beklenen: Seçim kalkar: **Nereden** ve **Nereye** boşalır, yaylar silinir, harita yeniden "Haritadan kalkış şehrinizi seçin" der. Fare kalkış ilinin üzerindeyken "Ankara · Seçimi kaldırmak için yeniden tıklayın" ipucu görünür. Varış seçiliyken de kalkışa tıklamak ikisini birden kaldırır.
9. Gece temasına geçin.
   - Beklenen: Harita koyu mor bir levha olur, yaylar lila, indirimli rotalar altındır.
10. Tarayıcıyı telefon genişliğine getirin.
   - Beklenen: Harita küçülür, yalnızca kalkışın ve seçili varışın etiketi görünür, yaylar kalınlaşır. Açıklama haritanın altındadır. Fiyatlar haritanın altındaki listededir. Sayfa yana kaymaz.
11. Klavyeyle gezinin (Tab).
    - Beklenen: Odak haritaya girmez, arama kutusundan doğrudan rota kartlarına ya da firma satırlarına geçer. Ekran okuyucu kartın adını fiyat, indirim ve boş koltuklarla okur, yükleme sonucu ("İstanbul'dan bu hafta 16 rota, 5 indirimli.") duyurulur.
