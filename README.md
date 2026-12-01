# BusTicket

Otobüs bileti rezervasyon sistemi (C# dersi projesi).

- **Backend:** ASP.NET Core Web API, Clean Architecture, EF Core + SQLite.
- **Frontend:** Ayrı bir Blazor WebAssembly uygulaması (MudBlazor).
- **Kapsam:** Birden çok firma ve üç rol (`Passenger`, `CompanyAdmin`, `PlatformAdmin`).

Belgeler:

- [`PLAN.md`](PLAN.md): projenin sözleşmesi, onaylanmış kararlar
- [`docs/architecture.md`](docs/architecture.md): katmanlar ve nedenleri
- [`docs/domain-model.md`](docs/domain-model.md): ER diyagramı
- `docs/phase-N.md`: her fazın raporu

> Proje faz faz geliştiriliyor. Tamamlanan fazlar: **Faz 0 — İskelet**, **Faz 1 — Kimlik**, **Faz 2 — Firma ve filo**, **Faz 3 — Sefer**.

## Gereksinimler

- Windows + PowerShell (komutlar PowerShell için yazılmıştır)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (10.0.100 veya üstü; `global.json` bunu sabitler)

```powershell
winget install --id Microsoft.DotNet.SDK.10 --exact
```

## İlk kurulum

Tüm komutlar depo kök klasöründe çalıştırılır.

1. HTTPS geliştirme sertifikasına güvenin. Bu adım bir kez yapılır. Windows bir onay penceresi açar, onu onaylayın:

   ```powershell
   dotnet dev-certs https --trust
   ```

2. Yerel araçları (`dotnet-ef`) geri yükleyin:

   ```powershell
   dotnet tool restore
   ```

3. Sırları ayarlayın: JWT imza anahtarı ve ilk PlatformAdmin hesabı. Ayrıntılar aşağıdaki [Sırlar](#sırlar-user-secrets) bölümünde. **İmza anahtarı olmadan API açılmaz.**

4. Derleyin. Derleme uyarısız olmalıdır, çünkü her uyarı derlemeyi kırar:

   ```powershell
   dotnet build
   ```

## Çalıştırma

API ve Web iki ayrı uygulamadır, iki ayrı PowerShell penceresinde çalıştırın.

**1. API:**

```powershell
dotnet run --project src/BusTicket.Api
```

**2. Web arayüzü:**

```powershell
dotnet run --project src/BusTicket.Web
```

| Uygulama | Adres |
|---|---|
| API Swagger arayüzü (yalnızca Development) | https://localhost:7080/swagger |
| API sağlık kontrolü | https://localhost:7080/health |
| Web arayüzü | https://localhost:7090 |

Web ana sayfasında "API durumu: Çalışıyor" görünüyorsa iki uygulama birbirine bağlanmıştır.

## Veritabanı

- SQLite dosyası `src/BusTicket.Api/App_Data/busticket.db` konumundadır ve git'e girmez.
- API her açılışta bekleyen migration'ları otomatik uygular.
- Veritabanını sıfırlamak için API'yi durdurun ve dosyayı silin:

  ```powershell
  Remove-Item -Recurse -Force src/BusTicket.Api/App_Data
  ```

- Yeni bir migration eklemek için (model değiştiğinde):

  ```powershell
  dotnet ef migrations add <MigrationAdi> --project src/BusTicket.Infrastructure --startup-project src/BusTicket.Api --output-dir Persistence/Migrations
  ```

## Testler

```powershell
dotnet test
```

- **Birim testleri** (`tests/BusTicket.UnitTests`): Domain ve Application katmanını test eder.
- **Entegrasyon testleri** (`tests/BusTicket.IntegrationTests`): API'yi gerçek HTTP hattıyla ve geçici klasördeki gerçek bir SQLite dosyasıyla çalıştırır. In-memory veritabanı kullanılmaz.

## Sırlar (user-secrets)

JWT imza anahtarı ve ilk `PlatformAdmin` parolası gibi sırlar **repoya yazılmaz**. Geliştirmede .NET user-secrets, diğer ortamlarda ortam değişkenleri kullanılır. API projesinde user-secrets zaten etkin (`UserSecretsId`).

| Anahtar | Zorunlu mu? | Açıklama |
|---|---|---|
| `Jwt:SigningKey` | Evet | En az 32 baytlık rastgele değer. Yoksa API açılmaz. |
| `Seed:PlatformAdmin:Email` | Önerilir | İlk PlatformAdmin hesabının e-postası |
| `Seed:PlatformAdmin:Password` | Önerilir | İlk PlatformAdmin parolası, en az 10 karakter |

**1. JWT imza anahtarı.** Rastgele bir anahtar üretip kaydeder, anahtarı ekrana yazmaz:

```powershell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($b)) --project src/BusTicket.Api; Remove-Variable b
```

**2. İlk PlatformAdmin hesabı.** API her açılışta bu e-postayla bir hesap var mı diye bakar. Yoksa hesabı oluşturur. Varsa hesaba dokunmaz, parolasını da değiştirmez. Bu iki ayar boş bırakılırsa PlatformAdmin oluşturulmaz, logda bir uyarı görünür.

```powershell
dotnet user-secrets set "Seed:PlatformAdmin:Email" "admin@ornek.com" --project src/BusTicket.Api
```

Parolayı komut geçmişine düşmemesi için ekrandan okutarak kaydedin:

```powershell
$p = Read-Host "PlatformAdmin parolası"; dotnet user-secrets set "Seed:PlatformAdmin:Password" $p --project src/BusTicket.Api; Remove-Variable p
```

Kayıtlı sırların anahtarlarını görmek için aşağıdaki komutu kullanın. Dikkat: değerleri de ekrana yazar.

```powershell
dotnet user-secrets list --project src/BusTicket.Api
```

Aynı değerleri ortam değişkeniyle vermek için `:` yerine çift alt çizgi (`__`) kullanılır. Örneğin `Jwt__SigningKey`, `Seed__PlatformAdmin__Email`. Bu yalnızca açık olan PowerShell oturumunda geçerlidir.

## API uçları

Tüm uçların ayrıntısı Development ortamında Swagger arayüzündedir (https://localhost:7080/swagger). Korumalı uçları denemek için:

1. `POST /api/auth/login` ile giriş yapın ve cevaptaki `accessToken` değerini kopyalayın.
2. Sağ üstteki **Authorize** düğmesine tıklayıp token'ı yapıştırın. Başına `Bearer` yazmanıza gerek yok.

**Kimlik**

| Uç | Kim | Açıklama |
|---|---|---|
| `POST /api/auth/register` | Herkes | Yolcu (`Passenger`) hesabı açar ve oturum başlatır (201) |
| `POST /api/auth/login` | Herkes | E-posta + parola ile giriş. 5 hatalı denemede hesap 10 dk kilitlenir |
| `POST /api/auth/refresh` | Herkes (refresh token ile) | Token'ları yeniler. Eski refresh token geçersiz olur |
| `POST /api/auth/logout` | Herkes (refresh token ile) | Oturumu sonlandırır (204) |
| `POST /api/auth/change-password` | Giriş yapmış kullanıcı | Parolayı değiştirir, tüm oturumları kapatır, yeni oturum döner |

- Access token 15 dakika, refresh token 14 gün geçerlidir.
- Kimlik uçlarında IP başına dakikada 10 istek sınırı vardır. Sınır aşılırsa 429 döner.

**Platform yönetimi (PlatformAdmin)**

| Uç | Açıklama |
|---|---|
| `GET /api/admin/companies`, `GET /api/admin/companies/{id}` | Firmaları listeler / gösterir |
| `POST /api/admin/companies` | Firma oluşturur. Ad büyük/küçük harf duyarsız tekildir |
| `PUT /api/admin/companies/{id}` | Adı ve aktifliği değiştirir. Pasif firma kapanır: admin'leri giriş yapamaz, oturumları iptal edilir |
| `GET /api/admin/companies/{id}/admins` | Firmanın admin'lerini listeler |
| `POST /api/admin/companies/{id}/admins` | CompanyAdmin hesabı açar. İlk parolayı PlatformAdmin belirler, admin sonra değiştirebilir |
| `POST /api/admin/companies/{id}/admins/{userId}/deactivate` / `activate` | Admin'i pasifleştirir (oturumları hemen kapanır) ya da yeniden etkinleştirir |

**Firma yönetimi (CompanyAdmin, yalnızca kendi firması)**

| Uç | Açıklama |
|---|---|
| `GET/POST /api/company/bus-types`, `GET/PUT/DELETE /api/company/bus-types/{id}` | Otobüs tipleri ve koltuk şablonları. Kullanılan tip silinemez |
| `GET/POST /api/company/buses`, `GET/PUT/DELETE /api/company/buses/{id}` | Otobüsler. Plaka normalize edilir (`34 abc 123` → `34 ABC 123`) ve tüm sistemde tekildir. Seferi olan otobüs silinemez, pasifleştirilir |
| `GET /api/company/trips`, `GET /api/company/trips/{id}` | Firmanın seferleri. İstanbul tarihine göre filtrelenir ve sayfalanır |
| `POST /api/company/trips` | Tek sefer. Kalkış İstanbul tarihi ve saatiyle (`"departureDate": "2027-01-04"`, `"localDepartureTime": "09:30"`), süre dakika olarak girilir |
| `POST /api/company/trips/bulk` | Toplu sefer: seçilen haftanın günlerinde (`["Monday","Friday"]`), en fazla 90 günlük aralıkta. Hepsi ya da hiçbiri: otobüs çakışmasında hiç sefer oluşmaz ve çakışan tarihler döner |
| `PUT /api/company/trips/{id}`, `DELETE /api/company/trips/{id}` | Yalnızca hiç koltuğu alınmamış sefer için. Düzenlemede koltuklar yeni otobüse göre yeniden kopyalanır |

**Herkese açık (giriş gerekmez)**

| Uç | Açıklama |
|---|---|
| `GET /api/cities` | 81 il, Türkçe alfabe sırasıyla. `id` ilin plaka kodudur |
| `GET /api/trips?originCityId=34&destinationCityId=6&date=2027-01-04&page=1&size=20` | Sefer arama. `date` bir İstanbul günüdür. Yalnızca aktif firmaların, kalkışı gelecekte olan seferleri gelir, en erken kalkış önce. `size` en fazla 50 |
| `GET /api/trips/{id}/seats` | Koltuk haritası: koltuk no, satır, sütun, yan koltuk, `Available`/`Unavailable`. Dolu koltukta yalnızca cinsiyet görünür, kişisel veri yoktur |

Saatler API'de UTC olarak döner (`...Z`), arayüz İstanbul saatine çevirir.

Koltuk şablonu bir satır/sütun ızgarasıdır. Koridor boş bırakılan bir sütundur. Örneğin 2+1 düzende tekli koltuk 1. sütunda, koridor 2. sütunda, ikili koltuklar 3. ve 4. sütunlardadır. Yan yana koltuklar birbirini `adjacentSeatNumber` ile karşılıklı göstermelidir.

## Proje yapısı

```
src/
  BusTicket.Domain          entity'ler, enum'lar, saf iş kuralları (paket bağımlılığı yok)
  BusTicket.Application     use-case servisleri, DTO'lar, arayüzler, hata modeli
  BusTicket.Infrastructure  EF Core + SQLite, Identity, JWT, (ileride) sahte ödeme, audit, arka plan işleri
  BusTicket.Api             controller'lar, yetki policy'leri, hata yönetimi, rate limit, CORS, Swagger, health
  BusTicket.Web             Blazor WebAssembly (standalone, MudBlazor)
tests/
  BusTicket.UnitTests
  BusTicket.IntegrationTests
docs/                       mimari, domain modeli, faz raporları
```
