# .NET 10 güvenlik güncellemesi — geliştirici teslimi

## Kök neden ve paket kararları

Navigasyon dalındaki Reviewer raporunun CT-NAV-01 bulgusunda, temiz main ve navigasyon derlemelerinde NuGet denetimi dokuz NU1902/NU1903 hatası üretti. Düzenlemeden önce proje referansları, mevcut çözümleme grafiği (dotnet nuget why) ve NuGet paket bildirimleri incelendi.

| Başlangıç yolu | Merkezi sürüm değişikliği |
| --- | --- |
| Infrastructure → Microsoft.AspNetCore.Identity.EntityFrameworkCore → Microsoft.Extensions.Identity.Stores → Microsoft.Extensions.Identity.Core | Doğrudan Identity.EntityFrameworkCore 10.0.15 → 10.0.16. Stores ve Core aynı yamaya geçişli olarak yükselir. |
| Web → Microsoft.AspNetCore.Components.WebAssembly veya MudBlazor → Microsoft.AspNetCore.Components.Web → Microsoft.AspNetCore.Components.Forms → Microsoft.Extensions.Validation | Validation 10.0.15 → 10.0.16, merkezi geçişli sabitleme. Web.Tests bu yolu Web üzerinden devralır. |
| Infrastructure → Microsoft.AspNetCore.Authentication.JwtBearer → Microsoft.IdentityModel.Protocols.OpenIdConnect → Microsoft.IdentityModel.Protocols veya System.IdentityModel.Tokens.Jwt → Microsoft.IdentityModel.Tokens → Microsoft.Bcl.Cryptography | Cryptography 10.0.2 → 10.0.16, merkezi geçişli sabitleme. JWT kolu JsonWebTokens üzerinden de Tokens paketine ulaşır. |

Directory.Packages.props içinde Microsoft.EntityFrameworkCore, Microsoft.Extensions.DependencyInjection.Abstractions, Microsoft.Extensions.Logging.Abstractions ve Microsoft.Extensions.Options sürümleri de 10.0.15 → 10.0.16 oldu. Identity'nin Relational ve Logging bağımlılıkları ile Validation'ın Options ve DI bağımlılıkları bu alt sınırları gerektiriyor. Mevcut merkezi sürüm yönetimi kullanıldı.

## Tek geçişte doğrulama

| Kontrol | Sonuç |
| --- | --- |
| dotnet restore BusTicket.slnx -p:NuGetAudit=true -p:NuGetAuditMode=all | PASS · 9 proje |
| dotnet build BusTicket.slnx -c Release -v:q | PASS · 0 uyarı, 0 hata |
| dotnet test --solution BusTicket.slnx -c Release --no-build | PASS · 749 geçti, 0 başarısız, 0 atlandı |
| dotnet package list --project BusTicket.slnx --vulnerable --include-transitive --no-restore | PASS · nuget.org dokuz projenin hiçbirinde açık bildirmedi |
| Git farkı, kapsam ve boşluk kontrolü | PASS · merkezi paket dosyası ve bu rapor |
| dotnet --list-runtimes | PASS · envanter aşağıda |

## Runtime ve bağımsız inceleme

Yerel Microsoft.AspNetCore.App sürümü 10.0.15. Microsoft.NETCore.App sürümleri 8.0.14, 10.0.5, 10.0.7 ve 10.0.15. Microsoft.WindowsDesktop.App sürümleri 10.0.5, 10.0.7 ve 10.0.15. Yerel .NET 10 ve ASP.NET Core paylaşılan runtime'ları için en az 10.0.16 kurulumu açık. Dağıtım ortamının runtime sürümü doğrulanmalı. [Microsoft Aralık 2026 servis güncellemesi](https://devblogs.microsoft.com/dotnet/dotnet-and-dotnet-framework-december-2026-servicing-updates/)

Başlangıçta tek çalışma ağacı temizdi ve istenen fix/dotnet-security-updates dalı main ile aynı fed63ca commit'indeydi. Bu çalışma ağacı kullanıldı. Navigasyon dalı ile main arasında merkezi paket veya proje dosyası farkı görülmedi. Reviewer, merkezi sürüm farkını ve temiz kopyada Release sonuçlarını bağımsız olarak doğrulayabilir. Runtime kurulumu ortam sahibine aittir.
