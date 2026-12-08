# Hoca gözüyle değerlendirme

Bu belge projeyi bir dersin hocası gibi inceler: iyi ve zayıf yönleri, yapılan testler, önerilen not ve iyileştirme önerileri. İnceleme 8 Aralık 2026'da, Faz 12'nin sonunda (`phase-12` etiketi) yapıldı. Kodda değişiklik yapılmadı. İnceleme sırasında yazılan iki test betiği repoya eklendi (`tests/scripts`, aşağıda [Testleri yeniden çalıştırmak](#testleri-yeniden-çalıştırmak)).

## Nasıl test edildi

Üç katmanda test yapıldı:

1. **Mevcut test paketi.** Release derlemesi ve 917 testin tamamı.
2. **Mutasyon testi.** Önemli beş kural kaynak kodda bilerek bozuldu, her seferinde testlerin kırmızıya dönüp dönmediğine bakıldı. Bir test paketi kodu yalnızca çalıştırıyorsa bozulmayı fark etmez. Gerçekten doğruluyorsa en az bir test kırılır.
3. **Kara kutu testi.** Çalışan API'ye dışarıdan, gerçek bir istemci gibi 32 HTTP isteği gönderildi. Kodun içine bakılmadan yalnızca cevaplar denetlendi.

## Sonuçlar

### Derleme ve test paketi

| Kontrol | Sonuç |
|---|---|
| Release derlemesi | 0 uyarı, 0 hata |
| Birim testleri | 238/238 geçti |
| Entegrasyon testleri (gerçek HTTP, geçici dosya veritabanı) | 307/307 geçti |
| Web testleri | 372/372 geçti |
| **Toplam** | **917/917, yaklaşık 53 sn** |

### Mutasyon testi

| # | Bozulan kural | Değişiklik | Yakalayan testler |
|---|---|---|---|
| M1 | Write skew | `SeatClaims`: komşu koltuğun `Touch()` çağrısı silindi | `Claiming_a_seat_touches_its_unrequested_neighbour`, `Write_skew_adjacent_seats_with_different_genders_only_the_first_save_succeeds` |
| M2 | Başkasının rezervasyonu | `BookingService`: PNR sorgusundan kullanıcı koşulu silindi | `Passengers_see_only_their_own_bookings` |
| M3 | İade sınırı | `RefundPolicy`: %90 iade sınırı 12 saatten 11 saate çekildi | 3 birim testi, sınırın bir tık öncesini deneyen test dahil |
| M4 | Başkasının bileti | `TicketService`: bilet sorgusundan kullanıcı koşulu silindi | `Another_passengers_ticket_is_not_found` |
| M5 | Yan koltuk cinsiyet kuralı | `SeatSelectionPolicy`: kural hiç tetiklenmeyecek hale getirildi | 3 birim testi ve `Adjacent_seat_of_the_other_gender_is_refused_and_of_the_same_gender_allowed`; paralel satın alma testi iki koşudan birinde |

Beş mutasyonun beşi de yakalandı. Betik iki kez çalıştırıldı, sonuç ikisinde de aynıydı. Her denemeden sonra dosya geri yüklendi, çalışma ağacı temiz kaldı.

Üç gözlem:
- M5'te `Parallel_purchases_of_adjacent_seats_never_seat_different_genders_side_by_side` bir koşuda kırıldı, ötekinde kırılmadı. Paralel testin yan yana iki farklı cinsiyeti yakalayıp yakalamaması isteklerin sırasına bağlıdır. Kuralı her koşuda yakalayan deterministik testler olduğu için bu bir açık değildir, ama paralel testin tek başına güvence vermediğini gösterir.
- M3'ü yalnızca birim testleri yakaladı. Entegrasyon testleri iade oranını sınırın hemen yanında denemiyor. Kural domain'de saf bir fonksiyon olduğu için bu yeterli.
- M4 hem iptal hem PDF yolunu açtı ama yalnızca iptal testi kırıldı. Başkasının bilet PDF'ine 404 dönüldüğünü entegrasyon katmanında ayrıca deneyen bir test eklenebilir. Kara kutu testi B16 bunu denetliyor.

### Sonradan eklenen mutasyon: M6

Bu değerlendirmeden sonra, Faz 13'ün ardından yapılan bilgi grafiği incelemesinde refresh token tekrarı dalını hiçbir mutasyonun denemediği görüldü. Betiğe M6 eklendi (8 Aralık 2026).

| # | Bozulan kural | Değişiklik | Yakalayan testler |
|---|---|---|---|
| M6 | Refresh token tekrarında oturum ailesinin iptali | `AuthService.RefreshAsync`: iptal edilmiş token tekrar gelince çağrılan `RevokeFamilyAsync` satırı yoruma alındı. Tekrar yine 401 ile reddedilir ve güvenlik kaydına yazılır; yalnızca ailenin öteki token'ları açık kalır. | `Reusing_a_rotated_token_revokes_the_whole_family` |

Altı mutasyonun altısı da yakalandı. Koşu yaklaşık üç dakika sürdü, çalışma ağacı temiz kaldı.

- M6'yı tek bir test yakalıyor: meşru halef token'ın da 401 aldığını denetleyen satır. Eşzamanlı rotasyon testleri `RevokedAtUtc` eşzamanlılık belirtecini sınadığı için bu mutasyonda yeşil kaldı. Kara kutu testi B31 aynı davranışı dışarıdan denetliyor.
- Aynı `RevokeFamilyAsync` çağrısı pasif kullanıcı dalında da geçiyor. Mutasyon noktası doğru satırı seçmek için üstündeki yorum satırıyla birlikte eşleşir. Betik bu yüzden birden çok satıra yayılan noktaları dosyanın kendi satır sonlarıyla arıyor.

### Kara kutu testi

Temiz bir demo veritabanıyla çalışan API'de 32 kontrolün 32'si geçti. Aynı veritabanında arka arkaya yapılan iki koşu da geçti.

| Grup | Kontroller | Sonuç |
|---|---|---|
| Açık yüzey | B01–B08: sağlık, hatalı parametre ve sayfa boyutu 400, olmayan sefer 404, girişsiz 401, güvenlik başlıkları, CORS, web sayfasının CSP'si | 8/8 |
| Giriş ve roller | B09–B14: demo girişleri, imzası bozulmuş JWT 401, yolcuya firma ucu 403, firma yöneticisine bilet 403, başka firmanın seferi ve iptali 404 | 6/6 |
| Yalnızca kendi verisi | B15–B18: başkasının PNR'ı, bilet PDF'i ve bilet iptali 404 (sahibine 200), SQL enjeksiyonu denemesi 500 vermez | 4/4 |
| Satın alma kuralları | B19–B23: yan koltuk cinsiyet kuralı 422, Idempotency-Key olmadan 400, altı yolcu 400, 400 karakterlik ad 400, bozuk JSON 400 ve iç ayrıntı sızmaz | 5/5 |
| Yarış ve tekrar | B24–B27: aynı koltuğa 20 eşzamanlı istekte 1×201, 19×409, 0×5xx; koltuk tek ve dolu; aynı anahtar ve gövdeyle aynı PNR ve `Idempotent-Replayed`; aynı anahtar farklı gövdeyle 422 | 4/4 |
| Ödeme ve iptal | B28–B30: reddedilen ödeme 402, sağlayıcı hatası 502, ikisinde de koltuk boşa döner; bilet iptali 200 (%90 iade), ikinci iptal 409 | 3/3 |
| Oturum | B31–B32: refresh token rotasyonu, eski token tekrar kullanılınca bütün ailenin iptali; giriş ucunda hız sınırı 429 | 2/2 |

Betiğin ilk sürümünde üç kontrol, uygulamadan değil betiğin kendi hatasından kaldı: bilet kimliği yanlış alandan okunuyordu (`id` yerine `ticketId`), web sunucusu kapalıydı ve betik sabit koltuk numaraları kullandığı için ikinci koşuda dolu koltuklara denk geliyordu. Aynı hata yüzünden B17 boş kimlikle yanlışlıkla geçmişti. Repodaki sürüm boş koltukları kendisi bulur, kimlik okunamazsa kontrolü kaldırır ve kendi açtığı rezervasyonu iptal ederek arkasını toplar.

## İyi yönler

1. **Mimari disiplin.** Katmanlar doğru: Domain hiçbir pakete bağlı değil, Web yalnızca Contracts'ı görüyor. Controller'lar ince, iş kuralı yok. Koltuk, cinsiyet ve iade kuralları domain'de veritabanından bağımsız saf fonksiyonlar. Bu yüzden birim testleri hızlı ve kesin.
2. **Eşzamanlılık bilerek çözülmüş.** Aynı koltuğun iki kez satılması `Version` alanıyla engelleniyor. Daha ince bir sorun olan write skew (yan yana iki koltuğa aynı anda farklı cinsiyetten iki yolcu) fark edilmiş ve komşu koltuğun sürümü artırılarak kapatılmış. Hem adım adım ilerleyen deterministik bir test hem de paralel yük testi var. Ders projelerinde nadir görülür.
3. **Ödeme akışı dayanıklı.** Koltuğu ayırma, ödeme ve onay ayrı adımlar. Aynı istek tekrar gelirse aynı sonuç dönüyor, farklı gövdeyle gelirse reddediliyor. Onay başarısız olursa para iade ediliyor, takılı kalan rezervasyonları süpürücü kapatıyor. 402 (ödeme reddi) ile 502 (sağlayıcı hatası) doğru ayrılmış.
4. **Güvenlik bilinçli.** Başkasının kaynağı 403 değil 404 dönüyor, varlığı da sızmıyor. Refresh token her kullanımda değişiyor, eskisi tekrar gelirse bütün aile iptal ediliyor. Giriş uçlarında hız sınırı ve hesap kilitleme, web'de CSP, API'de sıkı CORS var. Sırlar repoda değil. İşlem kayıtları parola ve token yazmıyor.
5. **Teknik özen.** Para veritabanında kuruş olarak, zaman UTC olarak tutuluyor, arayüz Türkiye saatini gösteriyor. Uyarılar hata sayılıyor, paket sürümleri tek yerden yönetiliyor. Hata cevapları sabit İngilizce kodlu `ProblemDetails`, Türkçe metin istemcide eşleniyor. Test adları okunduğunda kuralın kendisini anlatıyor (örneğin `One_tick_before_the_boundary_is_already_the_lower_rate`).
6. **Belgeleme ve süreç.** 13 faz raporunun her birinde bir isteğin uçtan uca izi, kararların nedenleri, varsayımlar ve bilinen eksikler var. Mimari, domain modeli, demo senaryosu ve bilinen eksikler ayrı belgelerde. Git geçmişi 82 anlamlı commit ve faz etiketlerinden oluşuyor.

## Zayıf yönler

1. **Kapsam kayması.** Faz 9–12 plan dışı: videolu açılış, 3B Türkiye haritası, gün şeridi. Bunlar projeyi güzelleştiriyor ama çekirdeğe bir şey katmıyor. Videolar ve durağan kareleri git geçmişinde yaklaşık 5,9 MB tutuyor. Demo verisi 2.338 sefere çıktı, demo verisi testleri 15 saniyeden 24 saniyeye uzadı. Jüri "Bu süre neden çekirdeğe, örneğin arayüz testlerine harcanmadı?" diye sorabilir.
2. **Arayüz testleri eksik.** Web testleri bileşenlerin dışındaki mantığı iyi kapsıyor. Ama tarayıcıda uçtan uca otomatik test yok, satın alma ve iptal akışı elle `demo.md` ile doğrulanıyor. Bu PLAN §11'in kararı, yine de en zayıf halka.
3. **Ölçüm yok.** Sürekli entegrasyon (CI) yok, testler yalnızca geliştiricinin makinesinde çalışıyor. Kod kapsamı ölçülmüyor. Mutasyon testi bu inceleme sırasında elle yapıldı.
4. **Büyük dosyalar.** `wwwroot/css/app.css` 3.603 satırlık tek dosya. `BookingService` 444 satır, harita bileşeni `RouteExplorer` 381 satır. Okunması ve değiştirilmesi zorlaşıyor.
5. **Clean Architecture'dan ödün.** Application katmanı EF Core paketine bağlı (`IApplicationDbContext` içindeki `DbSet`'ler). Generic repository'ye göre daha sade ve bilinçli bir karar. Ama savunmada gerekçesi hazır olmalı.
6. **Güvenlik ödünleşimleri.**
   - Refresh token `localStorage`'da (plan kararı). Bir XSS açığında çalınabilir. CSP satır içi betiği yasakladığı için risk düşük ama sıfır değil.
   - 15 dakikalık access token o süre içinde iptal edilemiyor.
   - Hesap kilitleme kötüye kullanılabilir: e-postayı bilen biri beş hatalı denemeyle hesabı on dakika kilitleyebilir.
   - Hız sınırı IP'ye göre. Bir proxy arkasında bütün kullanıcılar tek IP gibi görünür.
   - CSP `index.html` içinde `<meta>` etiketiyle veriliyor. Tarayıcılar `frame-ancestors` kuralını meta etiketinde uygulamaz, bu yüzden sayfa başka bir sitede çerçeve içine alınabilir (clickjacking). API adresi de CSP'ye gömülü.
7. **Ölçeklenme.** SQLite aynı anda tek yazıcıya izin veriyor, süpürücü tek örnek için tasarlandı. `GET /api/trips/connections` her istekte bütün gelecek seferleri tarıyor. Ders projesi için kabul edilebilir, belgelenmiş de.

## Önerilen not: 91/100

| Ölçüt | Puan | Kesinti nedeni |
|---|---|---|
| Mimari ve kod kalitesi | 18/20 | Büyük dosyalar, Application'ın EF Core bağımlılığı |
| İş kuralları ve doğruluk | 19/20 | Kayda değer bir eksik bulunmadı |
| Güvenlik | 13/15 | Refresh token saklama, CSP'nin başlık yerine meta etiketinde olması |
| Test | 18/20 | Arayüz testi, CI ve kapsam ölçümü yok |
| Arayüz | 9/10 | Kalabalık haritada bazı etiketler noktaya dönüyor, harita klavyeyle kullanılmıyor |
| Belgeleme ve süreç | 14/15 | Plan dışı kapsam büyümesi |

## Savunmada sorulabilecek sorular

| Soru | Cevabın bulunduğu yer |
|---|---|
| Write skew nedir, `Touch()` onu neden önler? | `docs/phase-4.md`, `SeatClaims` |
| Aynı Idempotency-Key farklı bir gövdeyle gelirse ne olur, neden 422? | `docs/phase-4.md`, PLAN §6 |
| Ödeme alındı ama onay kaydedilemedi: para ne olur? | `docs/phase-4.md`, telafi iadesi ve süpürücü |
| Refresh token çalınırsa ne olur? | `docs/phase-1.md`, token ailesi |
| Başkasının bileti neden 403 değil 404? | `CLAUDE.md` güvenlik kuralı, `docs/phase-6.md` |
| SQLite'tan PostgreSQL'e geçmek için neleri değiştirirsiniz? | `CLAUDE.md`'deki SQLite kuralları: elle artırılan `Version` alanı, kuruş dönüştürücüsü, WAL ve `BEGIN IMMEDIATE` |
| Application neden EF Core'a bağlı, repository neden yok? | `docs/architecture.md` |

## Öneriler

Öncelik sırasıyla:

1. **CI hattı.** Her commit'te `dotnet build` ve `dotnet test` çalıştıran bir GitHub Actions iş akışı, kapsam raporuyla birlikte. Kara kutu betiği de API'yi başlatıp bu hatta koşabilir.
2. **Uçtan uca arayüz testi.** Satın alma ve iptal için birkaç Playwright testi. En az emekle en büyük boşluğu kapatır.
3. **CSP'yi başlık olarak vermek.** Uygulama yayına alınırken barındıran sunucu CSP'yi `frame-ancestors 'none'` ile HTTP başlığı olarak göndermeli. API adresi de yapılandırmadan gelmeli.
4. **Refresh token'ı HttpOnly çereze taşımak.** Bir BFF (backend for frontend) ile token JavaScript'in erişemeyeceği bir çerezde tutulabilir. Bu plan kararını değiştirir, önce tartışılmalı.
5. **Dosyaları bölmek.** `app.css` bileşenlere ait `.razor.css` dosyalarına, `BookingService` ayırma, ödeme ve onay adımlarına göre parçalanabilir.
6. **Medya ve demo verisi.** Videolar Git LFS'e taşınabilir. Demo verisine küçük ve büyük iki profil eklenirse testler hızlanır.
7. **Bir entegrasyon testi.** Başkasının bilet PDF'inin 404 döndüğünü entegrasyon katmanında deneyen bir test (mutasyon M4'ün açığı).

## Testleri yeniden çalıştırmak

Bütün komutlar repo kökünden PowerShell'de çalışır.

**Test paketi:**

```powershell
dotnet test
```

**Kara kutu testi.** API demo verisiyle `http` profilinde çalışıyor olmalı. Web arayüzü de çalışıyorsa B08 onun CSP'sini denetler, çalışmıyorsa B08 atlanır. Betik veri yazar (bir rezervasyon açıp iptal eder) ve son kontrolde giriş hız sınırını bir dakikalığına doldurur. Bu yüzden yalnızca bu bilgisayardaki API'ye karşı çalışır. Demo parolasını sırasıyla `-DemoPassword` parametresinden, `BUSTICKET_DEMO_PASSWORD` ortam değişkeninden ya da API projesinin user-secrets'ındaki `Seed:Demo:Password` anahtarından okur, ekrana yazmaz.

```powershell
.\tests\scripts\Invoke-BlackBoxTests.ps1
```

**Mutasyon testi.** Birkaç dakika sürer. Önce bozulmamış kodla testlerin yeşil olduğunu doğrular, sonra altı mutasyonu sırayla dener ve her dosyayı bayt bayt geri yükler. Derleme çıktısı `artifacts/mutation` klasörüne gider, normal `bin` ve `obj` klasörlerine dokunulmaz. Bozduğu dosyalarda kaydedilmemiş değişiklik varsa çalışmaz. API `dotnet run` ya da `dotnet watch` ile çalışırken başlatılmamalıdır, yoksa API bozulmuş kodla derlenebilir.

```powershell
.\tests\scripts\Invoke-MutationTests.ps1
```

İki betik de bir kontrol kalırsa 1, hepsi geçerse 0 çıkış koduyla biter. Böylece bir CI hattında kullanılabilirler.
