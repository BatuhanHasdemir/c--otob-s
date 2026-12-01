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

> Proje faz faz geliştiriliyor. Tamamlanan fazlar: **Faz 0 — İskelet**, **Faz 1 — Kimlik**.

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

Tüm uçların ayrıntısı Development ortamında Swagger arayüzündedir (https://localhost:7080/swagger).

| Uç | Kim | Açıklama |
|---|---|---|
| `POST /api/auth/register` | Herkes | Yolcu (`Passenger`) hesabı açar ve oturum başlatır (201) |
| `POST /api/auth/login` | Herkes | E-posta + parola ile giriş. 5 hatalı denemede hesap 10 dk kilitlenir |
| `POST /api/auth/refresh` | Herkes (refresh token ile) | Token'ları yeniler. Eski refresh token geçersiz olur |
| `POST /api/auth/logout` | Herkes (refresh token ile) | Oturumu sonlandırır (204) |
| `POST /api/auth/change-password` | Giriş yapmış kullanıcı | Parolayı değiştirir, tüm oturumları kapatır, yeni oturum döner |

- Access token 15 dakika, refresh token 14 gün geçerlidir.
- Kimlik uçlarında IP başına dakikada 10 istek sınırı vardır. Sınır aşılırsa 429 döner.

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
