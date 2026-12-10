# Aktarmalı Seferler — Bağımsız inceleme

11 Aralık 2026 · `feat/connecting-trips-navigation`

## Git kapsamı ve ekip sahipliği

HEAD, `main` ve `origin/main` aynı `fed63ca4f0f53628dcd63b09848a7f279cea22c6` revizyonunda. Commit ve indeks farkı boştu. Çalışma ağacındaki tek kaynak farkı, `src/BusTicket.Web/Layout/MainLayout.razor:22–23` içinde `AuthorizeView` öncesine eklenen iki satırlık `MudButton`. İnceleme başında izlenmeyen tek dosya `docs/phases/connecting-trips-navigation/developer.md` idi. `git diff --check HEAD` başarılı oldu.

`MainLayout.razor` ortak UI dosyası. Aşama A planı menü entegrasyonunu ayrı bir ekip kararı olarak tanımlıyor. Bu görevde onaylanan değişiklik üst çubuktaki tek bağlantıyla sınırlı. Dosya sahibinin ayrı onayı kayıtlardan doğrulanamadı. Direkt arama, mevcut menü dalları, rezervasyon, ödeme, yönetim ve aktarmalı arama algoritması için kaynak farkı bulunmadı. [Ekip sahipliği ve plan](../connecting-trips/plan.md)

## Gezinme ve direkt arama

Chrome `159.0.8154.58`, Playwright Core `1.66.0` ve izole Release uygulamalarıyla aşağıdaki sonuçlar alındı. Mobil genişlikler dokunmatik ekran emülasyonuyla denendi. İki Web sürümü aynı geçici SQLite veritabanını kullanan demo verili API’ye bağlandı.

| Kontrol | Bağımsız gözlem |
| --- | --- |
| Anonim yolcu, 320 / 390 / 600 / 1440 px | Erişilebilir adı **Aktarmalı Seferler** olan tek bağlantı her genişlikte ekran içindeydi. Tıklama `/aktarmali-seferler` rotasını ve **Aktarmalı seferler** başlığını açtı. Marka, **Üye ol** ve **Giriş yap** bağlantıları çalıştı. |
| Oturum açmış yolcu, aynı genişlikler | Demo yolcu form üzerinden giriş yaptı (`POST /api/auth/login` → `200`). **Biletlerim** açıldı ve bu sayfanın üst çubuğundan tek aktarmalı sefer bağlantısı beklenen rotaya gitti. |
| Mobil yerleşim | 320 ve 390 px’de 20 px simge görünür, erişilebilir ad mevcut ve bağlantının tıklama alanı 64 px genişliğindeydi. 600 ve 1440 px’de etiket görünürdü. Dört genişlikte belge yatay taşmadı. |
| Direkt arama, baz ve inceleme sürümü, 390 / 1440 px | Her iki sürümde Ankara seçeneği tıklandı, varış İstanbul ve tarih 12 Aralık seçildi. `/seferler?kalkis=6&varis=34&tarih=2026-12-12` açıldı, gerçek API `200` verdi ve üç sefer kartı işlendi. Ankara → Ankara denemesinde form mevcut aynı şehir uyarısını verdi ve ana sayfada kaldı. |

## Ankara tıklama zaman aşımı

**CT-NAV-02 · P2 · Engellemeyen ortam bulgusu · Kategori 3.** Açık geliştirme süreçlerinde, 390 px Chrome oturumunda `http://localhost:5090/` üzerinde **Nereden** alanına Ankara yazıp `getByRole('option', { name: 'Ankara', exact: true }).click({ timeout: 10000 })` çağırınca geliştiricinin bildirdiği belirti tekrarlandı. Tarayıcı `net::ERR_FAILED`, CORS başlığının eksik olduğunu belirten konsol hatası ve şehir formunda “Sunucuya ulaşılamıyor” uyarısını gösterdi. Ankara seçeneği sayısı sıfırdı. Tıklama 10.000 ms sonra zaman aşımına uğradı.

Yönlendirmeyi takip etmeyen `curl.exe` çağrısında `http://localhost:5080/api/cities`, `Access-Control-Allow-Origin` başlığı olmadan `307` verdi ve HTTPS API’ye yönlendirdi. `src/BusTicket.Api/Program.cs:39–40` HTTPS yönlendirmesini CORS’tan önce çalıştırıyor. `SearchForm.razor:69–84` şehirleri API’den yüklüyor, hata durumunda uyarı gösteriyor ve boş liste üzerinde filtreleme yapıyor. Bu kaynaklar baz revizyonla aynı.

Aynı açık sistemde `https://localhost:7090/` üzerinden `/api/cities` `200` ile 81 il döndürdü. Ankara ve İstanbul tıklandı, `/seferler` açıldı ve API üç sefer döndürdü. İzole yalnız HTTP ortamında da aynı akış baz ve inceleme sürümlerinde tamamlandı. Ankara tıklaması bazda 351–378 ms, inceleme sürümünde 339–357 ms sürdü. Gözlenen zaman aşımının nedeni çift protokollü geliştirme kurulumuna HTTP üzerinden erişilmesiydi. Geliştiricinin ilk oturumunun URL’si ve ağ kaydı bulunmadığından o oturumun birebir nedeni teyit edilemedi. Hedefli tekrar kontrolünde 390 px’de iki Web adresini aynı seçiciyle karşılaştırıp ilk şehir isteğinin durumunu inceleyin.

## Engelleyici kontrol

**CT-NAV-01 · P2 · Uyarısız Release derleme koşulu sağlanmadı.** `Directory.Build.props:9` uyarıları hata sayıyor, `README.md:47` uyarısız derlemeyi şart koşuyor. Temiz baz ve inceleme kopyalarında `dotnet build BusTicket.slnx -c Release -v:q` aynı dokuz NuGet denetim hatasıyla durdu. `NU1902` ve `NU1903` çıktıları `Microsoft.AspNetCore.Identity.EntityFrameworkCore` ve `Microsoft.Extensions.Identity.Core` 10.0.15 (`GHSA-47j5-f64q-w7xc`), `Microsoft.Extensions.Validation` 10.0.15 (`GHSA-rqwp-67g9-2w53`) ve `Microsoft.Bcl.Cryptography` 10.0.2 (`GHSA-jhxf-6qff-p2jg`) paketlerini gösterdi. Paket ve derleme ayarları Git farkında yok. Geliştiricinin 0 uyarı ve 0 hata sonucu temiz geri yüklemede tekrarlanamadı. Tarayıcı ve hedefli testler için denetim çıktıları geçici derlemede uyarı olarak bırakıldı. Kabul koşulunu yeniden sınamak için temiz kopyada standart Release komutunu ek parametre olmadan çalıştırın.

Kapsamdaki yolcu davranışları doğrulandı. Açık kabul koşulu uyarısız Release derlemesi. Yönetici, rezervasyon ve ödeme akışları kaynak farkı üzerinden incelendi. Geliştiricinin bildirdiği 749 testin tamamı bu incelemede tekrar çalıştırılmadı.

## Komutlar ve kanıt

| Komut | Sonuç |
| --- | --- |
| `git status --short --branch --untracked-files=all`, `git rev-parse HEAD main origin/main`, `git diff --name-status origin/main...HEAD`, `git diff --cached --stat`, `git diff --numstat HEAD`, `git ls-files --others --exclude-standard`, `git diff --check HEAD` | Tek kaynak dosyasında `2` ekleme ve `0` silme. İndeks ve commit farkları boş. Boşluk denetimi başarılı. |
| `git archive --format=zip --output=$zip HEAD` | Geçici `base` ve `candidate` kopyaları arşivden çıkarıldı. İnceleme kopyasına çalışma ağacındaki `MainLayout.razor` aktarıldı. İkisinin SHA-256 özeti eşleşti. |
| `dotnet build BusTicket.slnx -c Release -v:q` | Baz ve inceleme kopyalarının her birinde 9 hata. |
| `dotnet build BusTicket.slnx -c Release -v:q '-p:WarningsNotAsErrors=NU1902%3BNU1903'` | Geçici inceleme kopyasında 18 uyarı, 0 hata. Baz Web projesi `dotnet build src/BusTicket.Web/BusTicket.Web.csproj -c Release -v:q '-p:WarningsNotAsErrors=NU1902%3BNU1903'` ile derlendi. |
| `dotnet test --project tests/BusTicket.IntegrationTests -c Release --no-build --filter-class '*CitiesTests'` | 1 geçti, 0 başarısız, 0 atlandı. |
| `dotnet test --project tests/BusTicket.IntegrationTests -c Release --no-build --filter-class '*TripSearchTests'` | 28 geçti, 0 başarısız, 0 atlandı. |
| `curl.exe -sS -D - -o NUL -H 'Origin: http://localhost:5090' http://localhost:5080/api/cities` | `307`, `Location: https://localhost:7080/api/cities`, CORS başlığı yok. |
| `curl.exe -sS -D - -o NUL -H 'Origin: https://localhost:7090' https://localhost:7080/api/cities` | `200`, `Access-Control-Allow-Origin: https://localhost:7090`. |
| `node existing-profile.cjs` | Açık geliştirme süreçlerine salt okuma. HTTP’de tıklama zaman aşımı, HTTPS’de direkt arama başarılı. |
| `node run-browser.cjs`, ardından `$env:BT_NAV_BOUNDARY = '1'` ile `node run-browser.cjs` | İzole Release karşılaştırması ve 320/600 px kontrolleri başarılı. |

Tarayıcı betikleri `%TEMP%\bt-navigation-review-6e4a3767` içinde. Fixture için API `51180`, baz Web `51181`, inceleme Web `51182` portlarında çalıştı. İki geçici Web kopyasında `appsettings.Development.json` ve HTML’nin `connect-src` API portu `51180` olarak ayarlandı. Her Web kopyası `dotnet build src/BusTicket.Web/BusTicket.Web.csproj -c Release -v:q --no-restore '-p:WarningsNotAsErrors=NU1902%3BNU1903'` ile yeniden derlendi. Gerçek API istekleri ve tarayıcı güvenlik kontrolleri kullanıldı. Geçici süreçler kapatıldı. Kullanıcının açık geliştirme süreçleri ve veritabanları korundu.

BLOCKED — VERIFICATION INCOMPLETE
