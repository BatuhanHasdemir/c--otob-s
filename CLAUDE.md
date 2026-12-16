# BusTicket — Claude Code çalışma kuralları

Bu dosya her oturumda otomatik okunur. Ayrıntılı spesifikasyon `PLAN.md` içindedir; o dosya projenin **sözleşmesidir** ve ben onaylamadan düzenlenmez.

## Proje

Otobüs bileti rezervasyon sistemi (C# dersi projesi). ASP.NET Core Web API + Blazor WebAssembly (ayrı frontend), Clean Architecture, EF Core + SQLite. Çok firma, 3 rol (`Passenger`, `CompanyAdmin`, `PlatformAdmin`). Geliştirme ortamı: Windows + PowerShell (bash'e özgü komut/betik yazma; README'deki komutlar PowerShell'de çalışmalı).

## Çalışma anlaşması (faz faz)

1. Faz başında `PLAN.md`'deki ilgili faz bölümünü ve bağlantılı kuralları oku. Önce 5–10 satırla mimariyi/akışı ve **nedenini** açıkla, sonra klasör yapısını, sonra kodu yaz.
2. Yalnızca istenen fazı yap. Faz bitince: build uyarısız + tüm testler yeşil → `docs/phase-N.md` yaz → bu dosyadaki "Faz durumu"nu güncelle → kısa özet ver → **DUR**. Ben "Faz N+1'e başla" demeden sonraki faza geçme.
3. `docs/phase-N.md` içeriği: ne yapıldı; **bir akışın uçtan uca izi** (istek → controller → servis → domain → DB → cevap; dosya ve sınıf adlarıyla); kararların nedenleri; faz sırasında yaptığın varsayımlar; bilinen eksikler.
4. Planda olmayan ve mimariyi, veri modelini, güvenliği ya da kapsamı etkileyen bir karar çıkarsa **tek başına karar verme**: 2–3 seçeneği artı/eksileriyle sun ve bana sor (`AskUserQuestion`). Kozmetik ya da küçük teknik ayrıntılarda makul varsayılanı seç ve faz raporunda "Varsayımlar" başlığı altında listele. `PLAN.md` §13'teki açık kararlar zamanı gelince bana sorulur.
5. Kapsam dışına çıkma (`PLAN.md` §14). Planda eksik ya da yanlış gördüğün bir madde varsa uygulamadan önce bana söyle.
6. Git: ilk fazda `git init`; anlamlı küçük commit'ler; faz sonunda `phase-N` etiketi. Commit mesajları İngilizce.

## Teknik kurallar (her fazda geçerli)

- **Mimari:** Domain ← Application ← (Infrastructure, Api). Web yalnızca HTTP ile API'ye konuşur. Domain hiçbir pakete bağımlı olmaz. İş kuralı controller'da ya da Blazor'da olmaz.
- **Veri erişimi:** Application servisleri `IApplicationDbContext` kullanır; generic Repository yok. MediatR/AutoMapper yok, elle mapping. Domain'de EF attribute'ü yok; konfigürasyon Fluent API ile Infrastructure'da.
- **Dil:** kod, yorum, commit İngilizce; arayüz metinleri, `README.md` ve `docs/*.md` Türkçe. Hata gövdesi `ProblemDetails`; `extensions.code` sabit İngilizce hata kodu, Türkçe metin Blazor'da koddan eşlenir.
- **HTTP durumları:** 400 doğrulama, 401, 403, 404, 409 durum/eşzamanlılık çakışması, 422 iş kuralı ihlali, 402 ödeme reddi, 502 gateway hatası. İş kuralı ihlalleri ve çakışmalar asla 500 dönmez.
- **API:** Controller tabanlı, Swagger açık. Doğrulama: DTO'larda DataAnnotations + serviste iş kuralı kontrolü (ek paket yok).
- **Zaman ve para:** DB'de UTC `DateTime` (`Kind=Utc`), arayüzde Europe/Istanbul. Para domain'de `decimal` (TRY), DB'de kuruş (`long`) — EF value converter ile (SQLite `decimal` üzerinde ORDER BY/SUM çevirmez).
- **SQLite:** rowversion yok → `Version` alanı elle artırılır (concurrency token). WAL + busy timeout. Entegrasyon testlerinde in-memory değil geçici dosya DB (in-memory tek bağlantı olduğundan yarışı gizler).
- **Güvenlik:** sırlar (JWT anahtarı, seed parolası) repoda olmaz; user-secrets/ortam değişkeni. Parola, token, `paymentToken` asla loglanmaz. İstemci tarafı yetki kontrolü yalnızca UX'tir; sunucu her zaman doğrular. Başkasına ait kaynak 404 döner.
- **Test:** her faz kendi testleriyle biter. Birim (Domain/Application) + entegrasyon (`WebApplicationFactory`, gerçek HTTP). Davranışı değiştirirsen ilgili testi güncelle. Bir testin gerçekten başarısız olabildiğini kanıtlaman gereken yerlerde (örn. write skew) `PLAN.md` §11'deki yöntemi uygula.
- **Bağımlılıklar:** `Directory.Packages.props` ile merkezi sürüm yönetimi; `Nullable` açık; derleme uyarısız. Yeni paketi eklemeden önce gerekliliğini ve lisansını kontrol et; faz raporunda listele.

## Faz durumu

Bir faz bitince kutuyu işaretle ve "Mevcut faz"ı güncelle.

- [x] Faz 0 — İskelet (`docs/phase-0.md`, etiket `phase-0`)
- [x] Faz 1 — Kimlik (`docs/phase-1.md`, etiket `phase-1`)
- [x] Faz 2 — Firma ve filo (`docs/phase-2.md`, etiket `phase-2`)
- [x] Faz 3 — Sefer (`docs/phase-3.md`, etiket `phase-3`)
- [x] Faz 4 — Satın alma (`docs/phase-4.md`, etiket `phase-4`)
- [x] Faz 5 — Blazor yolcu akışı (`docs/phase-5.md`, etiket `phase-5`)
- [x] Faz 6 — İptal/iade (`docs/phase-6.md`, etiket `phase-6`)
- [x] Faz 7 — Yönetici arayüzü ve audit (`docs/phase-7.md`, etiket `phase-7`)
- [x] Faz 8 — Cila (`docs/phase-8.md`, etiket `phase-8`)
- [x] Faz 9 — Görsel yenileme (`docs/phase-9.md`, etiket `phase-9`; plan dışı, sonradan istendi; 2. turda aydınlık tema, karanlık seçici ve fotoğraflı hero; 3. turda tam ekran videolu hero, sabah lagün-beyaz-pembe ve gece siyah-mor-altın paleti, "Hesap oluştur"; 4. turda yavaşlatılmış gece videosu ve hero ile birleşen, kaydırınca cama dönen üst çubuk; 5. turda gerçek zamanlı, sakin yeni gece videosu; 6. turda her temada sırayla geçen üç video; 7. turda dolu koltuklar açık ton yerine yolcunun renginde: kadın pembe, erkek mavi, renkleri kontrastla denetleyen testlerle)
- [x] Faz 10 — Sefer tarihleri (`docs/phase-10.md`, etiket `phase-10`; plan dışı, sonradan istendi; `GET api/trips/dates` ve arama kutusunda gün şeridi; 2. turda "Sonraki 30 gün" ve her cihazda oklar)
- [x] Faz 11 — 3B Türkiye haritası ve indirimli seferler (`docs/phase-11.md`, etiket `phase-11`; plan dışı, sonradan istendi; `Trip.ListPrice`, `GET api/trips/routes` ve `GET api/trips/offers`, ana sayfada eğik il haritası ve firmaların haftalık fiyat listesi)
- [x] Faz 12 — Arama kutusu (`docs/phase-12.md`, etiket `phase-12`; plan dışı, sonradan istendi; `GET api/trips/connections`, il listelerinde yalnızca seferi olan iller, görünür ×, takvimli tarih alanı, Bugün/Yarın ve "Sefer ara"; 2. turda 81 ilin her birine bölgesel hatlarla sefer, rotalar yüklenemezse boş il listesi ve haritada kalkışa yeniden tıklayınca seçimin kalkması)
- [x] Faz 13 — Akıcı arayüz ve premium giriş (`docs/phase-13.md`, etiket `phase-13`; plan dışı, sonradan istendi; filmli çerçeveli giriş/kayıt, göz düğmeli parola alanı ve parola listesi, geniş ekranda yatay koltuk haritası ve iki sütunlu ödeme, sayfa ve liste girişleri, ana sayfada kaydırmaya bağlı hareket, temanın düğmeden çember hâlinde açılması)
- [x] Faz 14 — Firma özeti (`docs/phase-14.md`, etiket `phase-14`; plan dışı, sonradan istendi; `GET api/company/summary` ve `/firma` özeti: haftanın sayıları, son 7 günün satış ve iadeleri, bugün ve yarın kalkacaklar, dikkat isteyenler, hızlı işlemler ve son kayıtlar; firma yöneticisi ana sayfa yerine buraya gelir, yolcu görünümü özetin altında katlanmış; ana sayfadaki kaydıran yönetici uyarıları kaldırıldı ve oturum yüklenirken üst çubuk sabit; 2. turda üst çubuktaki Firma paneli ve Yönetim menüleri kaldırıldı, sekmeler sayfada kaldı, logo yöneticiyi kendi paneline götürür)
- [x] Faz 15 — Ana sayfanın alt bölümleri (`docs/phase-15.md`, etiket `phase-15`; plan dışı, sonradan istendi; obilet'in ana sayfasından yalnızca otobüs için uyarlandı; `GET api/trips/highlights` ve `GET api/refund-policy`; indirimli seferlerden fırsat kartları, neden BusTicket, firmalar, popüler seferler, canlı sayılar, en sık kalkılan iller, hesap bandı, sıkça sorulan sorular, fotoğraflı rota önerileri ve yolcu sayfalarında alt bilgi)
- [x] Faz 16 — Panellerde hareket (`docs/phase-16.md`, etiket `phase-16`; plan dışı, sonradan istendi; firma ve yönetim panellerinde sekmeler arasında kayan vurgu, kısa sayfa ve satır girişleri, sonradan eklenen satırın tek başına gelmesi, firma özetinde sırayla gelen kartlar, dolan doluluk çubukları, değişince yerine kayan sayılar ve dönen yenile simgesi, düzenlenen otobüsün satırının ve formunun işaretlenmesi)
- [x] Faz 17 — Çizgili düzen (`docs/phase-17.md`, etiket `phase-17`; plan dışı, sonradan istendi; bütün sitede bölüm kartları yerine birbirine değen çizgiler: kalın çizgiyle açılan bloklar, ince çizgili satırlar, üst ve alt çizgiye değen sütun ayırıcıları, kalkışlar, son işlemler, adımlar, rotalar ve seferi olan günler için duraklı hatlar, alt çizgili ve kayan panel sekmeleri; e-bilet, fırsat kuponu, rota fotoğrafları, arama kutusu ve harita kart olarak kaldı)
- [x] Faz 18 — Renk çeşitliliği (`docs/phase-18.md`, etiket `phase-18`; plan dışı, sonradan istendi; her temada ayrı değerleri olan altı yolculuk rengi; ana sayfanın her bölümüne bir ton ve başlığın üstünde o renkte kısa bir hat; sırayla renklenen simgeler, adımlar, il çipleri, fırsat kuponları ve rota önerileri; sıcak ve serin iki bant, iki renk arasında geçen canlı sayılar, menekşeden pembeye hesap bandı ve alt bilgide altı rengin şeridi; düğmelerin renkleri değişmedi; 2. turda firma rengi altı renkten biri oldu ve arama satırlarının ve sefer şeridinin rota çizgisini boyar, hafta sonu günleri mercan, sefer sayfasının başlıklarında renkli hatlar)
- [x] Faz 19 — Aktarmalı yolculuk görünümü (`docs/phase-19.md`, etiket `phase-19`; plan dışı, sonradan istendi; arkadaşın eklediği aktarmalı yolculuk sayfaları sitenin diline getirildi: kalkış, aktarma ve varış tek bir rota çizgisinin durakları, ayaklar firmalarının renginde, aktarma halkalı bir durak; çizgili arama satırları, geniş ekranda haritalar solda, yolcular ve ödeme sağda iki sütunlu satın alma, renkli başlık hatları ve sayfa girişleri; kapsamlı CSS `app.css`'e taşındı)
- [x] Faz 20 — Aktarmalı arama (`docs/phase-20.md`, etiket `phase-20`; plan dışı, sonradan istendi; ayrı "Aktarmalı Seferler" sekmesi ve `/aktarmali-seferler` sayfası kaldırıldı; seçilen gün güzergâhta hiç doğrudan sefer yoksa (dolular da sayılır) normal arama aktarmalı seferleri listeler: `GET api/journeys`, gün şeridinde ve takvimde menekşe aktarmalı günler (`TripDateDto.Kind`), il listelerinde "aktarmalı" etiketli iller (`RouteConnectionDto.ConnectingDestinationCityIds`); `date=9999-12-31` artık 400; 2. turda aktarmada en uzun bekleme 6 saatten 24 saat 29 dakikaya çıktı: akşam varıp ertesi gün devam eden yolculuklar da listelenir (İstanbul → Ankara → Kırşehir) ve her gün kalkan devam seferi tam bir kez yakalanır)

Mevcut faz: Faz 20 tamamlandı; planlanan sekiz faz ve sonradan eklenen görsel yenileme, sefer tarihleri, Türkiye haritası, indirimli seferler, yeni arama kutusu, akıcı arayüz, firma özeti, ana sayfanın alt bölümleri, panellerdeki hareket, çizgili düzen, renk çeşitliliği, aktarmalı yolculuk görünümü ve aktarmalı arama bitti
