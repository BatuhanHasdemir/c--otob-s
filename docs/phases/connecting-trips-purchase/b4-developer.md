# B4 · Aktarmalı satın alma ve Biletlerim

12 Aralık 2026 · Geliştirici teslimi · Bağımsız inceleme bekliyor

Başlangıç dalı `feat/connecting-trips-purchase`, temiz HEAD `31fbef9d73adfec48bbeee50e9a5e66a9667d338`. Kullanıcının verdiği kapsam, ortak dosya, ürün ve bağımsız iptal onayları ile plan §4 ve §6 esas alındı. B3 ve B2-R02 incelemeleri okundu. Önceki kayıtlar, eşleştirme, sunucu ve doğrudan satış sözleşmeleri korunuyor.

## Değişen yollar

Aşağıdaki ilk sekiz satırın kökü `src/BusTicket.Web/`.

- `Pages/ConnectingTrips.razor` seçilen iki seferi birlikte satın alma yoluna bağlar.
- `Api/BusTicketApi.ConnectingPurchases.cs` POST, koleksiyon, detay ve by-key isteklerini mevcut kimlik doğrulamalı istemciyle yapar.
- `Api/ApiException.cs` ortak ProblemDetails okuyucusuna isteğe bağlı purchaseId ve legIndex alanlarını ekler.
- `Purchase/ConnectingCheckout.cs` yolcu, seçim, teklif, işlem anahtarı, durum metinleri ve iptal sonrası geçerli bilet listesini yönetir.
- `Pages/ConnectingCheckout.razor` ve `Pages/ConnectingCheckout.razor.css` formu, haritaları, inceleme ve simülasyon adımlarını içerir.
- `Pages/ConnectingPurchaseDetail.razor` grup ayrıntısını ayrı sayfada ve Biletlerim içinde gösterir.
- `Pages/MyBookings.razor` doğrudan rezervasyonları ve grup işlemlerini ayrı yükler. Çocukları tekil listeden B2 sunucu filtresi çıkarır.
- `Pages/BookingDetail.razor` PNR adresini korur, grup içinde de aynı bilet, PDF, teklif ve iptal kontrollerini kullanır.
- `tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs` 16 otomatik vaka ekler.
- `docs/phases/connecting-trips-purchase/b4-developer.md` bu teslim kaydıdır.

## Yolcu ve ödeme akışı

1–5 ortak yolcu satırı iki SeatSelection listesinden bağımsız olarak iki koltuk numarasını saklar. Yenilemede kaybedilen veya yeni kısıta uymayan koltuk ilgili ayaktan çıkar. Formun açılması koltuk tutmaz. Her iki şirkete ait rota, İstanbul saati, aktarma, bekleme, ayak fiyatları ve toplam son onaydan önce gösterilir. İstemci incelenen birim fiyatları ve sefer bilgilerini yollar. Tahsilat tutarını sunucu belirler. Teklif veya koltuk uyuşmazlığında haritalar yenilenir ve ödeme öncesinde yeniden inceleme gerekir.

Haritalarda mevcut klavye düğmeleri, ayrı başlıklar, yolcuya özel etiketler, ilk hatalı alana veya harita başlığına odak ve canlı durum alanı var. İki sütun 760 piksel ve altında tek sütuna iner.

- Aynı sekmede kullanıcı ve sıralı sefer çifti başına bir işlem izlenir. sessionStorage değerinde yalnız anahtar ve biliniyorsa satın alma kimliği bulunur. Form ve test kartı bellektedir. Gönderim sırasında ikinci tıklama engellenir.
- 200/201 için iki onaylı rezervasyon, biletler ve farklı iki PNR aranır. 202 bekleme durumunda satın alma başarısı bildirilmez. Ödeme kaydı olmayan bekleyen denemede form bellekteyse aynı gövde ve anahtarla simülatör tekrar denenebilir.
- Yanıt kaybında önce salt okunur by-key, kimlik biliniyorsa detay sorgulanır. by-key 404 yeni anahtar üretmez. Oturum değişiminde açık form temizlenir ve istekler iptal edilir. Aynı hesapla dönüşte saklanan durum okunur. Yenileme sonrası form kaybolduğunda kayıtlı bekleyen işlem takip edilir.
- 402, 409, 422 ve 502 yanıtlarında işlem kimliği varsa yetkili detay belirleyicidir. Ret, süre dolumu, tam iade bekleme, tamamlanma ve başarısızlık ayrı gösterilir. Başarısız tam iadede destek kimliği görünür. Yeni satın alma ayrı yolcu eylemidir.
- İptal onayı sunucunun teklifini ve her iki PNR altında kalan aktif biletleri gösterir. Bilet iadesinde Pending, Succeeded ve Failed ayrı metinler kullanır. Firma iptali diğer ayağı otomatik iptal etmez.

## Tek doğrulama geçişi

.NET SDK 10.0.405, Microsoft.Testing.Platform. Her komut depo kökünde bir kez çalıştırıldı. Sonrasında uygulama veya test kodu değiştirilmedi.

| Komut | Çıkış | Kanıt |
| --- | ---: | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | PASS · 0 uyarı, 0 hata · 10,98 sn |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | PASS · 820 geçti, 0 başarısız, 0 atlandı · 27,538 sn · uyarı veya hata bildirilmedi |

Web, Unit ve Integration test projeleri geçti. B4 Web vakaları mevcut RecordingHandler, ManualTimeProvider, Sessions, FakeAuthApi ve sekme deposu taklidi ile çapraz koltukları, yolcu sınırlarını, cinsiyeti, hata hedefini, yenilemeyi, fiyat değişimini, çift gönderimi, yanıt kaybını, 401 ve hesap ayrımını, ödeme durumlarını, PNR ve PDF erişim yollarını, iptal ve iade metinlerini kapsıyor. Gerçek DOM odağı aşağıdaki turda ölçüldü. Önceki SQLite entegrasyon testleri tam koşuya dahildi.

## Tek izole tarayıcı turu

README HTTP profilleri, Release çıktıları ve Development demo verisi kullanıldı. Geçici dizin `%TEMP%\busticket-b4-31fbef9-7931` altında `ConnectionStrings__Default` yalnız `demo.db` dosyasına yönlendirildi. Üç firma, 140 sefer, beş demo hesap ve üç rezervasyon yüklendi. Geliştirme sunucuları ve izole Chromium oturumu tur bitince kapatıldı. Yerel günlükler aynı geçici dizinde.

~~~powershell
dotnet run --project src/BusTicket.Api --launch-profile http -c Release --no-build
dotnet run --project src/BusTicket.Web --launch-profile http -c Release --no-build
~~~

Tur, Playwright üzerinden başsız Chromium'da adım adım yürütüldü. Mobil ölçüm dar tarayıcı görünümüdür.

| Kontrol | Gözlem |
| --- | --- |
| Arama ve giriş | PASS · 15 Aralık İzmir → Ankara → Trabzon sonucu girişten sonra aynı iki sefere döndü. 10.00–19.00 ve 21.00–ertesi gün 09.00, 120 dakika bekleme. |
| Masaüstü ve mobil | PASS · 1360×900'de iki haritanın üst konumu 881 px. 360×800'de 1247 ve 1986 px. Belge genişliği sırasıyla 1360 ve 360, mobil haritaların içerik ve görünür genişlikleri 304 px. |
| Klavye ve inceleme | PASS · Boş formda Enter ilk ad soyad alanına odaklandı. Tab, yön tuşu ve boşlukla aynı yolcuya 1 ve 3 seçildi. Özette 680 + 850 = 1.530 TL tekrar görüldü. |
| Satış izi | PASS · POST /api/connecting-purchases 201, GET /api/connecting-purchases/01a26af6-56ab-7132-9ce6-e65f90e10b76 200. XC2PL7 koltuk 1 ve AGBW9R koltuk 3. İki PDF 200, %PDF- başlıklı 43.536 ve 44.428 bayt. |
| PNR ve Biletlerim | PASS · Eski XC2PL7 adresinde politika ve iki ayağa bağlantı göründü. İki grup PNR'si doğrudan kartlarda yoktu. |
| Tek bilet iptali | PASS · Biletlerim'de teklif 200, XC2PL7 iptali 200, güncel detay 200. İlk bilet iptal edildi, %90 ve 612 TL iade tamamlandı. AGBW9R geçerli kaldı ve 44.428 baytlık PDF tekrar indirildi. |
| Doğrudan satış | PASS · İzmir → Ankara koltuk 4, 680 TL, POST /api/bookings 201, PNR ZUP78C 200, PDF 43.989 bayt. Doğrudan listede bir kez göründü. |
| Sekmeye dönüş | PASS · Aynı satın alma adresi yeniden açıldığında kayıtlı grup GET ile bulundu. Yeni POST oluşmadı. |

## Sınırlar ve bağımsız inceleme

Zorunlu kapılarda ve turda FAIL veya SKIP yok. Bilinen uygulanmamış B4 ölçütü yok. Kayıp POST ve oturum kesintisi Web testlerinde kontrollü yanıtlarla sınandı. Gerçek ağ kesintisi üretilmedi. Tarayıcıda tek yolcu kullanıldı, çoklu eşleştirme otomatik testte sınandı.

Özet sözleşmesinde BookingId ve PNR bulunmadığından Biletlerim her grup için detay ister. Tekil listede bulunmayan PNR için onaylanmış grup ayrıntıları eşleşmeye kadar okunur. Uzun geçmişte ek istek maliyeti vardır. Reviewer özellikle bu yolu, hesap değişimini, bekleyen işlem ve iade metinlerini, hata odağını ve aktif PDF sahipliğini bağımsız doğrulamalı.

B2-R02 kapalıdır. B2-R03 (P3, gerçek iletim kesintisi regresyonu), B2-R04 (P3, açılış iptalinde bağlantı temizliği), B3-R01 (P2, eşzamanlı firma iade özeti) ve B3-R02 (P3, geçmiş iade taraması) kapsamları korunuyor. Turda bunlardan kaynaklı yeni yolcu regresyonu gözlenmedi.

Geliştirici teslimi burada sona erdi. Commit, push, merge, dağıtım veya başka rol başlatılmadı.
