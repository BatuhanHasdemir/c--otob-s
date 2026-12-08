# Bilinen eksikler ve sınırlamalar

Bu liste, faz raporlarında not edilen ve proje sonunda hâlâ geçerli olan eksiklerin toplamıdır. Her madde neden böyle olduğunu ve gerekirse ne yapılabileceğini söyler. Faz raporlarında yazıp sonradan kapatılanlar bu listede yoktur. Örneğin sekmeler arası tek token yenileme (Faz 5), Swagger'da yetkilendirme (Faz 2), toplu seferde çakışan günlerin gösterilmesi ve dar ekran tabloları (Faz 8) artık var.

## Oturum ve güvenlik

- **Access token iptal edilemez.** Parola değişince ya da çıkış yapılınca refresh token'lar hemen iptal edilir. Elde kalan access token ise süresi dolana kadar, en fazla 15 dakika geçerlidir. JWT durumsuz olduğu için bu bilinçli bir ödündür (Faz 1). Firma yöneticisi için istisna var: `CompanyAdmin` politikası her istekte yöneticinin ve firmanın aktif olduğuna bakar, pasifleştirme hemen etkili olur.
- **Eski refresh token kayıtları silinmez.** Süresi dolmuş ve iptal edilmiş kayıtlar tabloda birikir. Temizleyen bir iş yok. Süpürücüye günlük bir silme adımı eklenebilir.
- **Sekmeler arası çıkış eşitlenmez.** Bir sekmede çıkış yapılınca öbür sekme, bellekteki access token'ın süresi dolana kadar açık görünür. Sonraki yenileme denemesinde oturum kapanır. Tarayıcının `storage` olayı dinlenerek eşitlenebilir (Faz 5).
- **Proxy arkasında rate limit.** Giriş uçlarındaki sınır istemcinin IP adresine göredir. Ters proxy arkasında çalışılacaksa `ForwardedHeaders` ayarı gerekir. Dağıtım kapsam dışı (Faz 1).
- **Refresh token `localStorage`'da.** PLAN'ın kararı. Sayfada bir XSS açığı olursa token okunabilir. CSP satır içi ve dış betiğe izin vermediği için risk düşüktür. Daha sıkı çözüm, token'ı JavaScript'in okuyamadığı HttpOnly bir çerezde tutan bir ara sunucudur (BFF) ([değerlendirme](degerlendirme.md)).
- **Hesap kilitleme kötüye kullanılabilir.** Beş hatalı girişte hesap on dakika kilitlenir. E-postayı bilen biri bunu bilerek tetikleyebilir. Giriş ucundaki IP başına hız sınırı bunu yavaşlatır ama farklı IP'lerden gelen denemeleri durdurmaz. Parola tahminine karşı korumanın bilinçli bedelidir (Faz 1).
- **CSP bir `<meta>` etiketinde.** Statik barındırılan Blazor istemcisi başlık gönderemediği için CSP `index.html` içindedir. Tarayıcılar `frame-ancestors` kuralını meta etiketinde uygulamaz, bu yüzden sayfa başka bir sitede çerçeve içine alınabilir (clickjacking). API adresi de `connect-src` içinde sabittir. Yayında barındıran sunucu CSP'yi ve `frame-ancestors 'none'` kuralını HTTP başlığı olarak vermelidir. Dağıtım kapsam dışı ([değerlendirme](degerlendirme.md)).
- **Demo hesaplarının parolası ortaktır.** Development'taki demo verisinin bütün hesapları `Seed:Demo:Password` ile açılır. Bu yalnızca yerel geliştirme içindir. Demo verisi Development dışında hiç yüklenmez (Faz 8).

## Ödeme ve iade

- **Ödeme alındıktan sonra süreç çökerse.** Sağlayıcı parayı çekip uygulama sonucu kaydetmeden çökerse `Payment` kaydı oluşmaz. Süpürücü rezervasyonu kapatır ama iade başlatmaz. Gerçek bir sağlayıcıda çözüm, rezervasyon kimliğiyle mutabakattır (`ChargeRequest.BookingId` bunun için hazır). Simülatörde gerçek para olmadığı için kapsam dışı bırakıldı (Faz 4).
- **Bekleyen iade taranmaz.** İptal kaydedildikten sonra ve sağlayıcı çağrılmadan önce süreç çökerse iade `Pending` kalır. İşlem kayıtlarında "İşleniyor" görünür. Bu iadeleri yeniden deneyen bir iş yok (Faz 6).
- **Başarısız iade yeniden denenmez.** PLAN §5.3 gereği elle yeniden deneme kapsam dışıdır. İade `Failed` olarak kalır, loga ve işlem kayıtlarına yazılır. Simülatörde iade her zaman başarılıdır.
- **Yolcuya bildirim gitmez.** Firma seferi iptal ettiğinde yolcu bunu Biletlerim'de görür. E-posta ve SMS kapsam dışı (PLAN §14).

## Veri ve veritabanı

- **Migration'larda `PRAGMA foreign_keys = 0` uyarısı.** Yeni bir veritabanı kurulurken API logunda iki kez görünür. SQLite yabancı anahtar eklemek için bazı tabloları yeniden kurar ve bu adım transaction dışında çalışır. Veri korunur (`MigrationUpgradeTests`). Süreç tam bu sırada çökerse en kolay çözüm geliştirme veritabanını silmektir (Faz 2, Faz 4).
- **İşlem kayıtlarının tetikleyicileri.** Kayıtları ham SQL'e karşı koruyan tetikleyiciler bir migration'da tanımlı. İleride `AuditLogs` tablosunu yeniden kuran bir migration yazılırsa tetikleyiciler o migration'a elle eklenmelidir (Faz 7).
- **İşlem kayıtları için saklama süresi yok.** Kayıtlar silinemediği için tablo büyür. Arşivleme kapsam dışı (Faz 7).
- **Tek sunucu varsayımı.** SQLite ve süpürücü tek bir uygulama örneği için tasarlandı. Birden çok örnekte süpürücü her örnekte çalışır, SQLite da tek yazıcıya izin verir (Faz 4).
- **Saat dilimi verisi.** "Europe/Istanbul" işletim sisteminin saat dilimi verisinden okunur. Bu veri olmayan bir ortamda, örneğin ICU'suz küçük bir Linux imajında, uygulama açılmaz. Windows'ta ve standart .NET imajlarında sorun yoktur (Faz 3).
- **Demo verisi büyüktür.** 81 ilin her birinden sefer kalkması için 2.338 sefer yüklenir (Faz 12). API'nin boş veritabanıyla ilk açılışı bu yüzden birkaç saniye uzar. Bu yalnızca Development'ta olur.
- **Demo verisinin tarihleri sabittir.** Demo verisi yüklendiği güne göre yarından itibaren 14 günü kapsar. İki hafta sonra seferler biter. Yenilemek için veritabanı silinip API yeniden başlatılır (Faz 8).

## Arayüz

- **Girişe yönlendirmede koltuk seçimi kaybolur.** Oturum açmamış kullanıcı koltuk seçemez. Girişten sonra sefer sayfasına geri döner ve seçimi yeniden yapar (Faz 5).
- **Platform kayıtlarında otobüslerin kısa kimliği.** Platform yöneticisinin firmaların otobüslerini listeleyen bir ucu yok. Bu yüzden onun kayıt ekranında sefer kaydındaki otobüs plaka yerine kısa kimlikle (`#1a2b3c4d`) görünür. Firma yöneticisi kendi kayıtlarında plakayı görür (Faz 7).
- **Dar ekranda tablo başlıkları.** 600 pikselden dar ekranda tablolar kart görünümüne geçer. Tarayıcılar bu durumda tablo yapısını erişilebilirlik ağacından çıkarır. Ekran okuyucu her değerin başlığını hücrenin `data-label` metninden okur, sütun başlığı ilişkisinden değil (Faz 8).
- **Framework dosyaları parmak izsiz yayınlanır.** CSP satır içi betiğe izin vermediği için Blazor dosyaları adında sürüm taşımaz. Tarayıcı yeni sürümü önbellek doğrulamasıyla anlar (Faz 5).
- **Onay pencerelerinin düğme rengi.** Silme ve iptal onayları MudBlazor'un hazır mesaj kutusuyla açılır. Onay düğmesi tehlikeli işlemde de mavidir. Özel bir onay bileşeniyle kırmızı yapılabilir (Faz 9).
- **Hero videosu 720p'dir.** 2K ve 4K ekranlarda biraz yumuşak görünür. Otomatik oynatmayı kapatan tarayıcılarda (örneğin pil tasarrufu modu) yalnızca durağan kare görünür. Videolar ve durağan kareleri yaklaşık 5,9 MB tutar. Gece videosu 4. turda yeniden kodlandığı için eski sürümü de git geçmişinde kalır (Faz 9).
- **Gün şeridi en çok 360 gün ileriye bakar.** "Sonraki 30 gün" kartı aralığı 30'ar gün uzatır, 360. günde durur. Sefer oluşturmada ileri tarih sınırı olmadığı için bu, arayüzün kendi sınırıdır. Daha ileri bir tarihin sonuçları adresle yine açılır, yalnızca şeritte işaretlenmez (Faz 10).
- **Harita klavyeyle kullanılmaz.** Ana sayfadaki Türkiye haritasının illeri ve etiketleri odak almaz, harita ekran okuyucudan gizlidir. Aynı seçimler arama kutusunda ve haritanın altındaki listede vardır (Faz 11).
- **Telefonda haritada fiyat yok.** 700 pikselden dar ekranda haritada yalnızca kalkışın ve seçili varışın etiketi görünür, fiyatlar haritanın altındaki listededir. Etiketlerin genişliği yazının harf sayısından tahmin edilir, tarayıcıda ölçülmez (Faz 11).
- **Harita her zaman bu haftayı gösterir.** Bugün ve sonraki altı gün. Başka bir haftanın rotaları için arama ve gün şeridi kullanılır. Gün şeridi indirimi göstermez, indirim arama sonuçlarında ve sefer sayfasında görünür (Faz 11).
- **Kalabalık haritada bazı etiketler noktaya döner.** Etiketler önce indirimli, sonra ucuz rotalara verilir. Demo verisinde İstanbul'dan Yalova, Sakarya ve Ankara'nın yalnızca yayı ve noktası görünür. Hepsi haritanın altındaki listede vardır (Faz 12).
- **İl listeleri 5 dakikaya kadar eski kalabilir.** Arama kutusu satıştaki rotaları 5 dakika önbellekte tutar. Bu arada eklenen bir rota listelere en geç 5 dakika sonra ya da sayfa yenilenince girer. İptal edilen bir rota o süre boyunca listede kalabilir, araması "sefer yok" der. Sunucu her aramayı kendi kuralıyla yapar (Faz 12).
- **Takvimdeki noktalar ekran okuyucuya okunmaz.** Seferi olan günlerin noktası yalnızca görseldir, MudBlazor'un gün düğmesine metin eklenemiyor. Aynı günler gün şeridinde sefer sayısı ve fiyatıyla, erişilebilir adlarla listelenir. Takvim yalnızca gösterdiği ayın seferli günlerini bilir, iki şehir seçilmeden işaret koymaz (Faz 12).
- **MudBlazor'un sayılı metinleri İngilizce.** `Ui/TurkishMudLocalizer` düğme adlarını Türkçeleştirir. Sayı taşıyan birkaç metnin (örneğin sayfalayıcının "Page {0}") İngilizce biçimi bilinmediği için onlar İngilizce kalır (Faz 12).
- **Satıştaki rotalar ucu bütün gelecek seferleri tarar.** `GET /api/trips/connections` gün sınırı olmadan `DISTINCT` sorgusu yapar. Demo verisinde anlık, çok büyük bir sefer tablosunda kalkış zamanı ve durumuna göre bir indeks ya da sunucu tarafı önbellek gerekebilir (Faz 12).
- **Tema sekmeler arasında eşitlenmez.** Bir sekmede tema değiştirilince açık olan diğer sekme yenilenene kadar eski temada kalır. Tema tercihi tarayıcıya özgüdür, hesapla taşınmaz (Faz 9).
- **Sistem fontları.** CSP web fontuna izin vermediği için başlıklar Segoe UI Variable ile yazılır. Bu font Windows 11'de var. Diğer sistemlerde benzer bir sans-serif font kullanılır, görünüm biraz değişir (Faz 9).
- **Blazor bileşenleri için otomatik test yok.** PLAN §11 gereği. Bileşen dışındaki mantık `BusTicket.Web.Tests` ile test edilir, arayüz [`demo.md`](demo.md) ile elle denenir.

## Geliştirme ortamı

- **`http` profilinde HTTPS uyarısı.** API `http` profiliyle çalışınca logda "Failed to determine the https port for redirect" uyarısı görünür. Bu beklenen bir durumdur (Faz 0).
- **Geliştirme sertifikası.** `https` profili için `dotnet dev-certs https --trust` bir kez çalıştırılmalıdır. Tarayıcı doğrulamaları bu projede `http` profiliyle yapıldı, sertifikaya kullanıcı adına güvenilmedi.
- **Tek seferlik kırmızı test.** Faz 5'in sonunda bir koşuda bir entegrasyon testi bir kez başarısız oldu, adı kaydedilemedi. Sonraki fazların bütün tam koşuları yeşil kaldı. Tekrar görülürse adıyla birlikte incelenmelidir.

## Kapsam dışı (PLAN §14)

Ara duraklı güzergâh, koltuk geçici tutma (hold), doluluk ve ciro raporları, gerçek ödeme, e-posta ve SMS bildirimi, e-posta doğrulaması, bilet doğrulama ve QR tarama ucu, TC kimlik numarası, çoklu dil, mobil istemci.
