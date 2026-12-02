# Manuel demo senaryosu (yolcu akışı)

Bu senaryo Blazor arayüzünün yolcu akışını uçtan uca gösterir: arama, koltuk haritası, yan koltuk kuralı, test kartlarıyla satın alma, biletlerim, PDF bilet, bilet iptali ve iade, firmanın sefer iptali ve oturum yönetimi. Blazor için otomatik arayüz testi kapsam dışıdır (PLAN.md §11). Arayüzün arkasındaki mantık `tests/BusTicket.Web.Tests` içinde birim testleriyle, API ise entegrasyon testleriyle doğrulanır.

Senaryo yaklaşık 20 dakika sürer. Adımlar sırayla yapılmalıdır, çünkü sonraki adımlar önceki adımların verisini kullanır.

## Hazırlık

1. [README](../README.md#ilk-kurulum) içindeki ilk kurulumu yapın: geliştirme sertifikası, `Jwt:SigningKey` ve `Seed:PlatformAdmin:*` sırları.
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

4. Üçüncü bir pencerede demo verisini yükleyin. Betik PlatformAdmin parolasını ve oluşturacağı firma yöneticisinin parolasını gizli olarak sorar:

   ```powershell
   .\scripts\demo-data.ps1 -AdminEmail admin@ornek.com
   ```

   `-AdminEmail` olarak user-secrets'a yazdığınız `Seed:PlatformAdmin:Email` değerini verin. Betik bittiğinde örnek aramanın tarihini yazar (yarının tarihi). Betik şunları API üzerinden oluşturur:

   | Veri | Değer |
   |---|---|
   | Firma | Anadolu Ekspres |
   | Firma yöneticisi | `firma.yonetici@example.com` (parolayı siz verdiniz) |
   | Otobüs tipi | 2+1 Suit, 30 koltuk. Her sırada solda tekli koltuk, sağda ikili koltuk (2-3, 5-6, 8-9 ...) |
   | Seferler | Yarından itibaren 14 gün: Ankara → İstanbul 08:30 (₺650) ve 23:00 (₺590), İstanbul → Ankara 16:00 (₺650) |
   | Dolu koltuklar | Yarınki 08:30 Ankara → İstanbul seferinde 2 (kadın), 6 ve 7 (erkek) |

5. Tarayıcıda https://localhost:7090 adresini açın. Aşağıda "yarın" dediğimiz gün, betiğin yazdığı tarihtir.

> **Geliştirme sertifikasına güvenmeden denemek için:** API'yi `dotnet run --project src/BusTicket.Api --launch-profile http`, Web'i `dotnet run --project src/BusTicket.Web --launch-profile http` ile başlatın ve http://localhost:5090 adresini açın. Betiğe `-ApiUrl http://localhost:5080` verin. Web, düz http sayfasında API'nin http adresini (`Api:HttpBaseUrl`) kullanır.

## 1. Sefer arama

1. Ana sayfada **Nereden** alanına `ankara`, **Nereye** alanına `ISTANBUL` yazın ve önerilen şehri seçin.
   - Beklenen: Büyük/küçük harf ve Türkçe harf fark etmez. `istanbul`, `ISTANBUL` ve `İstanbul` aynı sonucu verir, `canakkale` de "Çanakkale"yi bulur.
2. **Tarih** alanından yarını seçin.
   - Beklenen: Takvim Türkçedir, hafta pazartesi başlar, geçmiş günler seçilemez.
3. **Sefer ara**'ya tıklayın.
   - Beklenen: Başlık "Ankara - İstanbul, <tarih> seferleri". İki sefer listelenir:
     - 08:30 - 14:00, "5 sa 30 dk", **27 / 30 boş koltuk**, ₺650,00
     - 23:00 - 04:30, "5 sa 30 dk (+1 gün)", 30 / 30 boş koltuk, ₺590,00
   - Saatler İstanbul saatidir. API UTC döner, arayüz çevirir.
4. Kalkış ve varışı aynı şehir yapıp aramayı deneyin.
   - Beklenen: "Kalkış ve varış şehri aynı olamaz."

## 2. Koltuk haritası (giriş yapmadan)

1. 08:30 seferinde **Koltuk seç**'e tıklayın.
   - Beklenen: Otobüs yukarıdan görünür, ön taraf üsttedir. Koridor boş sütundur.
   - **2** pembe (dolu, kadın), **6** ve **7** mavi (dolu, erkek).
   - **3** pembe kesikli çerçeveli: boş ama yalnızca kadın yolcu oturabilir, çünkü yanındaki 2'de kadın yolcu var.
   - **5** mavi kesikli çerçeveli: yalnızca erkek yolcu.
   - Fareyle koltuğun üzerine gelince açıklama çıkar, örneğin "Koltuk 3: boş, yalnızca kadın yolcu (erkek yolcu için seçilemez)".
2. Boş bir koltuğa tıklayın.
   - Beklenen: "Koltuk seçmek için yolcu hesabınızla giriş yapın." Sağ panelde **Giriş yap** ve **Üye ol** düğmeleri vardır.

## 3. Üye olma

1. **Üye ol**'a tıklayın. Adres `kayit?returnUrl=/sefer/...` olur.
2. Ad soyad ve e-posta girin, parolaya `kisa`, tekrarına `farkli` yazıp **Üye ol**'a basın.
   - Beklenen: "Parola 10-128 karakter olmalı." ve "Parolalar eşleşmiyor." Bu kontroller istemcidedir. Sunucu aynı kuralları ayrıca uygular.
3. En az 10 karakterlik bir parolayı iki alana da yazıp gönderin.
   - Beklenen: Aynı sefer sayfasına geri dönülür. Sağ üstte **Biletlerim** ve adınız görünür. Sağ panel artık "Yolcu bilgileri"dir.

## 4. Yan koltuk kuralı (arayüz)

1. **3** numaralı koltuğa tıklayın.
   - Beklenen: Koltuk koyu maviye döner (seçili). "Koltuk 3" kartında **Kadın** seçili gelir, **Erkek** seçilemez. Altta "Yan koltukta kadın yolcu oturuyor; bu koltuğa yalnızca kadın yolcu oturabilir." yazar.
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
   - Beklenen: Bilet sayfasına geçilir: "Ödemeniz alındı, biletiniz oluşturuldu. İyi yolculuklar!" 6 karakterlik PNR, güzergâh, İstanbul saatiyle kalkış/varış, iki bilet (koltuk, yolcu, cinsiyet, ₺650,00, "Geçerli"), toplam **₺1.300,00**.
   - Reddedilen denemeden sonra arayüz yeni bir `Idempotency-Key` üretir. Aynı anahtarla tekrar denenseydi sunucu ilk sonucu (red) döndürürdü (PLAN.md §6.2).
2. Sağ üstten **Biletlerim**'e gidin.
   - Beklenen: Onaylanan bilet PNR ile listelenir. Altta "Tamamlanmayan işlemler" tablosunda reddedilen deneme "Başarısız" olarak görünür.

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
   - Beklenen: Her bilet satırında **PDF** ve **İptal et** düğmeleri, tablonun altında "Biletinizi kalkıştan önce iptal edebilirsiniz. İade tutarı kalkışa kalan süreye göre belirlenir ve iptal onayından önce gösterilir." yazar.
2. Koltuk 5'in satırında **PDF**'e tıklayın.
   - Beklenen: `bilet-<PNR>-koltuk-5.pdf` iner. Dosyada güzergâh, İstanbul saatiyle kalkış ve varış, yolcu adı, koltuk, "650,00 TL" ve bir QR kodu vardır. QR yalnızca PNR, bilet ve koltuk numarasını içerir.
3. Koltuk 3'ün satırında **İptal et**'e tıklayın.
   - Beklenen: Onay penceresinde "3 numaralı koltuktaki <ad> adına kesilen bilet iptal edilecek. Ödediğiniz ₺650,00 tutarın %90 kadarı, yani ₺585,00 kartınıza iade edilecek. Bu işlem geri alınamaz." yazar. Kalkışa 12 saatten az varsa oran %50, tutar ₺325,00 olur.
   - Tutarı arayüz hesaplamaz, sunucudan alır (`GET /api/tickets/{id}/refund-quote`).
4. **Vazgeç**'e basın.
   - Beklenen: Hiçbir şey değişmez.
5. Tekrar **İptal et**'e, sonra **Bileti iptal et**'e basın.
   - Beklenen: "Bilet iptal edildi. ₺585,00 kartınıza iade edildi." (ya da ₺325,00). Koltuk 3'ün durumu "İptal edildi", İade sütunu "₺585,00 (%90) · İade edildi" olur. Bu satırın düğmeleri kaybolur. Koltuk 5 etkilenmez.
6. **Biletlerim**'e dönün.
   - Beklenen: Rezervasyonun yanında "1 bilet iptal edildi" etiketi görünür.
7. Ana sayfadan yarınki Ankara → İstanbul 08:30 seferini açın.
   - Beklenen: 3 numaralı koltuk yeniden boştur ve satılabilir. Yanındaki 2'de kadın yolcu olduğu için hâlâ "yalnızca kadın yolcu" uyarısı taşır.
   - Bu sayfanın adres çubuğundaki `/sefer/` sonrasındaki kimliği bir kenara not edin. 11. adımda gerekecek.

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

1. Çıkış yapın ve `firma.yonetici@example.com` ile giriş yapın.
   - Beklenen: Menüde **Biletlerim** yoktur. `/biletlerim` adresinde "Bu sayfa yolcu hesapları içindir." yazar. Sefer sayfasında "Bilet satın almak için yolcu hesabıyla giriş yapmalısınız." görünür.
   - Bunlar yalnızca arayüz kolaylığıdır. API aynı istekleri `403` ile reddeder.

## 11. Firma seferi iptal ediyor (Swagger)

Firma yönetim ekranları Faz 7'de eklenecek. Bu adım şimdilik Swagger ile yapılır.

1. https://localhost:7080/swagger adresini açın. `POST /api/auth/login` ile `firma.yonetici@example.com` hesabına giriş yapın ve cevaptaki `accessToken` değerini kopyalayın.
2. Sağ üstteki **Authorize**'a tıklayıp token'ı yapıştırın.
3. `POST /api/company/trips/{tripId}/cancel` ucunda `tripId` olarak 8. adımda not ettiğiniz kimliği verip çalıştırın.
   - Beklenen: `200`. Cevapta `trip.status` "Cancelled", `failedRefundCount` 0 olur. Senaryoyu sırayla izlediyseniz `cancelledTicketCount` 6, `refundedAmount` 3900 olur: demo betiğinin 3 bileti, sizin koltuk 5'iniz ve gizli penceredeki yolcunun 8 ve 10 numaralı biletleri. Daha önce iptal ettiğiniz koltuk 3 bu sayıya girmez.
4. Aynı isteği tekrar gönderin.
   - Beklenen: `409 trip_already_cancelled`. Sefer ikinci kez iptal edilmez, iadeler tekrarlanmaz.
5. Web'de çıkış yapın ve ilk yolcu hesabıyla (9. adımda değiştirdiğiniz parolayla) giriş yapın. **Biletlerim**'e gidin.
   - Beklenen: Rezervasyonun yanında "Sefer iptal edildi" etiketi görünür.
6. Rezervasyonu açın.
   - Beklenen: Üstte "Bu sefer firma tarafından iptal edildi. Biletlerinizin ücretinin tamamı iade edilir…" uyarısı vardır. Koltuk 5 "Firma iptal etti", İade sütunu "₺650,00 (%100) · İade edildi". Koltuk 3 kendi iadesini korur, ikinci kez iade edilmez. Hiçbir satırda düğme yoktur.
7. Ana sayfada yarın için Ankara → İstanbul araması yapın.
   - Beklenen: Yalnızca 23:00 seferi listelenir. İptal edilen sefer artık satılmaz.

## 12. API'ye ulaşılamadığında

1. API penceresinde `Ctrl+C` ile API'yi durdurun ve Web'de ana sayfayı yenileyin.
   - Beklenen: "Sunucuya ulaşılamıyor. Bağlantınızı kontrol edip tekrar deneyin." Oturum bilgisi silinmez. API tekrar açılıp sayfa yenilenince oturum geri gelir.
