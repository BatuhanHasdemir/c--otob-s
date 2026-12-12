# B4 Remediation 01 · Geliştirici teslimi

12 Aralık 2026 · feat/connecting-trips-purchase · Bağımsız inceleme bekliyor

İki zorunlu kapı geçti. Chromium otomasyonu bütün olarak başarısız oldu. Aşağıdaki kısmi gözlemler ayrı kaydedildi. Önceki B4 değişiklikleri, b4-developer.md ve b4-reviewer.md korundu.

## Bu teslimde değişen dosyalar

- src/BusTicket.Web/Pages/ConnectingCheckout.razor
- src/BusTicket.Web/Pages/BookingDetail.razor
- src/BusTicket.Web/Pages/MyBookings.razor
- src/BusTicket.Web/Components/SeatMap.razor
- src/BusTicket.Web/wwwroot/index.html
- src/BusTicket.Web/wwwroot/js/seat-map.js
- src/BusTicket.Web/Api/ApiException.cs
- src/BusTicket.Web/Purchase/ConnectingCheckout.cs
- tests/BusTicket.Web.Tests/ConnectingCheckoutTests.cs
- tests/BusTicket.Web.Tests/b4-browser.cjs
- docs/phases/connecting-trips-purchase/b4-remediation-01-developer.md

## Tek geçişli kapılar

| Komut | Çıkış | Sonuç |
|---|---:|---|
| dotnet build BusTicket.slnx -c Release -v:q | 0 | PASS · 0 uyarı, 0 hata, 10,97 sn |
| dotnet test --solution BusTicket.slnx -c Release --no-build | 0 | PASS · 828 başarılı, 0 başarısız, 0 atlandı, 39,765 sn. Uyarı ve hata bildirilmedi. |

Unit, Web ve Integration projeleri geçti. Sekiz yeni .NET vakası kaldırılmış bileşen, altı belirsiz ödeme yanıtı ve karma alan ayrıştırması içindir. Mevcut seçim, cinsiyet, teklif, çift gönderim, aynı anahtarla kurtarma ve doğrudan satış testleri tam koşuya dahil. Chromium betiği bu sayılara dahil değildir.

## Chromium, HTTP ve SQLite kanıtı

Development http profilleri 5080 ve 5090 üzerinde dotnet run --project src/BusTicket.Api --launch-profile http -c Release --no-build ve aynı seçeneklerle src/BusTicket.Web kullanıldı. ConnectionStrings__Default ve B4_DB yalnızca %TEMP%/bus-b4r01-72d3f/demo.db dosyasına yönlendirildi. Node 24, playwright-core ve ayrı demo parolası kullanıldı. Sunucular kapatıldı.

### R01 · Oturum

Kimlik bildirimi bileşeni kaldırdıktan sonra önceden yakalanan dinleyici kapalı kaynağı iptal edebiliyordu. EndScope önce referansı ayırıyor, ardından iptal edip kapatıyor. Dispose yinelenebilir, abonelik kaldırılıyor, eski bildirimler ve yeni istekler kapalı kapsamı kullanmıyor. SessionManager ve sunucu iptal akışı değişmedi. .NET testi gerçek bileşen dinleyicisini oturum olayına bağlayıp önce Dispose çağırıyor ve iki oturum döngüsünde çıkışları denetliyor.

Chromium her çıkış öncesi tarayıcı token’ının SHA-256 özetiyle RefreshTokens.TokenHash eşleşmesini ve RevokedAtUtc alanının NULL olduğunu kontrol etti. Her satırda POST /api/auth/logout sayısı 1, yanıt 204, çıkış anında yakalanan bileşen hatası 0.

| Durum | RevokedAtUtc |
|---|---|
| Boş form | 2026-12-12 16:24:31.5981512 |
| 202 sonrası bekletilen detay GET | 2026-12-12 16:25:13.2329541 |
| 402 ve ret görünümü sonrası | 2026-12-12 16:25:26.1029868 |

Aynı sekmede ikinci hesap aynı seferlerde boş ad alanıyla açıldı. İptal edilmiş GET yeniden serbest bırakılırken Playwright durdu. Geç yanıt sonrası tam yalıtım doğrulanmadı.

### R02 · PNR ve PDF

Yardımcı çağrılar ana biletle aynı hata yolundaydı. Yetkili PNR hemen çiziliyor. Doğrudan liste veya grup eşleşmesi doğrulanana kadar iptal kapalı. Başarısız detaylar ayrıca saklanıyor, ilgisiz hata aramayı kesmiyor. Her adım en fazla beş detay okuyor. Biletlerim ilk beş kartı yükleyip devam düğmesi sunuyor. Özet listesi hâlâ tüm geçmişi içeriyor.

Chromium doğrudan satın almada 201 aldı. JVW9NW için liste 503, CVW2AR için ilgili grup 503 iken iptal düğmesi yoktu. PDF dosyaları %PDF- başlıklı ve sırasıyla 43.755 ve 44.001 bayttı. Tekrar deneme iki durumda da ana PNR’yi ikinci kez okumadan iptali açtı. Yapay daha yeni grup 503 verdiğinde CVW2AR eşleşti ve PDF indirildi. Diğer hesabın gerçek PNR’si bulunamadı görünümü verdi, bilet sayısı sıfırdı. Yapay 1 ve 5 kayıtlı geçmişlerde iki liste dahil 3 ve 7 GET ölçüldü. 12 kayıt ölçülemedi.

### R03 · Tek ayak yenilemesi

Ortak Task.WhenAll hatası formu siliyordu. Var olan formda her ayak ayrı yükleniyor. Başarısız harita gizleniyor, özet ve ödeme engelleniyor. Tek ayak tekrarı başarılı olunca seçimler Reload ile doğrulanıyor ve yeniden inceleme gerekiyor. İlk açılışta henüz form yoksa iki harita birlikte gerekiyor.

Chromium’da bir ve beş yolcuyla ikinci GET 503 aldı. Adlar, cinsiyetler ve iki seçim önceki DOM kaydıyla aynı kaldı. Özet kapalıydı. Tekrar sırasında ilk ayağa ek GET gitmedi. Başka hesap ikinci seferde 12’yi gerçekten alınca yenileme ilk 12’yi tuttu ve ikinci seçimi kaldırdı.

### R04 · Hata gövdesi ve ödeme takibi

Türü doğrulanmamış alan mesajları ile doğrudan tamsayı dönüşümü istisna üretiyordu. Okuyucu geçerli alanları koruyor, pozitif Int32 koltukları, 1–2 ayakları ve boş olmayan GUID değerlerini alıyor. Belirsiz gövde veya tanınmayan ret kodu aynı anahtarla sorgulanıyor. Doğrudan satışın karar mekanizması değişmedi. .NET testleri boş, HTML, eksik JSON, dizi, kesir, taşma ve karma türleri kapsıyor.

Chromium’da yapay bozuk 409 sonrası durum düğmesi ve bir by-key GET gözlendi. Kullanıcı tekrarı gerçek 201 Confirmed ile 7.650 TL, CVW2AR ve BYZSSW üretti. İki PDF 44.001 ve 43.352 bayt. İlk ayaktan bir biletin iptali 200 döndü. BYZSSW PDF’si tekrar 43.352 bayt indirildi.

### R05 · Klavye ve bağlam

Ortak düğmelerde yön hareketi ve ayak bilgisi eksikti. Harita içindeki yön tuşları aynı satır veya sütundaki en yakın etkin düğmeye gider. Tab, Space ve Enter yerel davranışını korur. Grup adı ayağı ve etkin yolcuyu, düğme adı seçimin sahibini de içerir.

1360×900 ve 360×800 Chromium DOM’unda iki haritada Tab, Shift+Tab, dört yön, ilk haritada Space ve ikincide Enter çalıştı. Grup ve seçili yolcu etiketleri denetlendi. Masaüstünde boş özette odak ilk ad alanına gitti. Belge genişlikleri 1360 ve 360 px. Haritaların görünür ve içerik genişlikleri masaüstünde 266/218, beş yolculu mobilde 234/191 px idi. Mobilde haritalar dikey sıralandı. Doğrudan seçim Space ile yapıldı. Fiziksel cihaz ve ekran okuyucu ses testi yapılmadı.

## Başarısız tarayıcı adımları ve Reviewer devri

%TEMP%/bus-b4r01-72d3f altında browser.log, remaining.log ve mobile.log tutuldu. Depodaki node tests/BusTicket.Web.Tests/b4-browser.cjs çıkış 1 verdi. Satır 137’de 202 gövdesi Network.getResponseBody ile okunamadı. Kalan kontroller için geçici remaining.cjs çıkış 1 verdi (iptal edilen GET için Route is already handled). mobile.cjs çıkış 1 verdi (12 kayıt aşamasında SessionManager oturumu geri yükleyemedi, giriş ekranında 15 sn zaman aşımı). Nedeni kesinleşmedi. Depodaki betik bu hatalardan sonra değiştirilmedi. Tam tarayıcı geçişi, gecikmiş yanıt sonrası hesap yalıtımı ve beşten büyük geçmişin istek sınırı bağımsız doğrulama bekliyor.

B2-R03, B2-R04, B3-R01 ve B3-R02 kapsam dışında kaldı. Commit, push, merge, dağıtım, başka rol veya kabul işlemi yapılmadı.
