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

> Proje faz faz geliştiriliyor. Şu an tamamlanan: **Faz 0 — İskelet**.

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

3. Derleyin. Derleme uyarısız olmalıdır, çünkü her uyarı derlemeyi kırar:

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

JWT imza anahtarı ve ilk `PlatformAdmin` parolası gibi sırlar **repoya yazılmaz**. Geliştirmede .NET user-secrets, diğer ortamlarda ortam değişkenleri kullanılır. API projesinde user-secrets zaten etkin (`UserSecretsId`). Gerekli anahtar adları ilgili fazda (Faz 1) bu bölüme eklenecek.

Bir sır eklemek:

```powershell
dotnet user-secrets set "<Bolum>:<Anahtar>" "<deger>" --project src/BusTicket.Api
```

Kayıtlı sırları listelemek:

```powershell
dotnet user-secrets list --project src/BusTicket.Api
```

Aynı değeri ortam değişkeniyle vermek için `:` yerine çift alt çizgi (`__`) kullanılır. Bu yalnızca açık olan PowerShell oturumunda geçerlidir:

```powershell
$env:Bolum__Anahtar = "<deger>"
```

## Proje yapısı

```
src/
  BusTicket.Domain          entity'ler, enum'lar, saf iş kuralları (paket bağımlılığı yok)
  BusTicket.Application     use-case servisleri, DTO'lar, arayüzler, hata modeli
  BusTicket.Infrastructure  EF Core + SQLite, (ileride) Identity, JWT, sahte ödeme, audit, arka plan işleri
  BusTicket.Api             controller'lar, hata yönetimi, CORS, Swagger, health
  BusTicket.Web             Blazor WebAssembly (standalone, MudBlazor)
tests/
  BusTicket.UnitTests
  BusTicket.IntegrationTests
docs/                       mimari, domain modeli, faz raporları
```
