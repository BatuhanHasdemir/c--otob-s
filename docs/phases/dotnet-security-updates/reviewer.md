# BusTicket — .NET 10 güvenlik güncellemeleri bağımsız incelemesi

11 Aralık 2026 · `fix/dotnet-security-updates`

## Git kapsamı

`HEAD`, yerel `main` ve `origin/main` aynı `fed63ca4f0f53628dcd63b09848a7f279cea22c6` revizyonunda. Commit ve indeks farkları boştu. İnceleme başında çalışma ağacındaki tek izlenen fark `Directory.Packages.props` dosyasında 7 ekleme ve 5 silmeydi. İzlenmeyen tek dosya [geliştirici teslimi](developer.md) idi. Kapsama uygulama kodu, HTTP ve proje sözleşmeleri, testler, SQLite dosyaları, migration’lar veya ekip arkadaşlarına ait özellikler girmedi. Gezinme dalıyla merkezi paket, derleme ve proje dosyaları arasında fark bulunmadı. Uygulanabilir `AGENTS.md` bulunmadı.

Baz ve aday kopyalar `git archive --format=zip -o $archive HEAD` ile geçici dizine çıkarıldı. Adaya çalışma ağacındaki merkezi paket dosyası aktarıldı. Dosyanın Git blob kimliği iki konumda da `1cc865c96cfecababdb8fa0e0555faef2184db9d` olarak doğrulandı. `git diff --check HEAD` başarılı oldu.

## NuGet güvenlik denetimi

Baz kopyada `dotnet restore BusTicket.slnx --no-http-cache` çıkış kodu 1 ile durdu. 4 NU1902 ve 5 NU1903 olmak üzere önceki CT-NAV-01 bulgusundaki dokuz hata yeniden oluştu. Adayda `dotnet restore BusTicket.slnx --force --no-http-cache` dokuz projeyi başarıyla geri yükledi. Ardından `dotnet package list --project BusTicket.slnx --vulnerable --include-transitive --no-restore --format json` çıkış kodu 0 ile nuget.org kaynağından dokuz projenin hiçbirinde açık bildirmedi.

| Baz geri yükleme hatası | Adayda çözümlenen sürüm | Microsoft bildirimi |
| --- | --- | --- |
| NU1902 · Identity.EntityFrameworkCore ve Identity.Core 10.0.15 | İkisi de 10.0.16 | [GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc) |
| NU1903 · Microsoft.Extensions.Validation 10.0.15 | 10.0.16 | [GHSA-rqwp-67g9-2w53](https://github.com/advisories/GHSA-rqwp-67g9-2w53) |
| NU1903 · Microsoft.Bcl.Cryptography 10.0.2 | 10.0.16 | [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) |

Dokuz projenin Release MSBuild değerlendirmesinde `TreatWarningsAsErrors=true`, `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=low` ve sıfır `NuGetAuditSuppress` öğesi görüldü. Etkin uyarı ayarları NU1902 veya NU1903 için istisna içermiyordu. Baz ve aday `project.assets.json` kayıtlarının denetim ve uyarı ayarları eşleşti. [NuGet denetim varsayılanları](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages)

## Çözümlenen bağımlılık grafiği

- **Doğrudan başvurular.** Infrastructure, Identity.EntityFrameworkCore 10.0.16’yı kullanıyor. Application, EF Core, DependencyInjection.Abstractions, Logging.Abstractions ve Options için 10.0.16’yı çözümlüyor.
- **Identity.** `dotnet nuget why tests/BusTicket.IntegrationTests/BusTicket.IntegrationTests.csproj Microsoft.Extensions.Identity.Core`, Identity.EntityFrameworkCore → Identity.Stores → Identity.Core zincirinin tamamında 10.0.16’yı gösterdi. API ve Infrastructure’ın NuGet grafiklerinde Stores ve Core bulunmuyor. Bu projelerdeki `Microsoft.AspNetCore.App` paylaşılan çerçevesinin yerel 10.0.16 kurulumunda her iki DLL’nin ürün sürümü de 10.0.16 olarak doğrulandı.
- **JWT.** `dotnet nuget why src/BusTicket.Infrastructure/BusTicket.Infrastructure.csproj Microsoft.Bcl.Cryptography`, JwtBearer → OpenIdConnect üzerinden Protocols ve JWT/JsonWebTokens kollarının Tokens üzerinden Cryptography 10.0.16’da birleştiğini gösterdi. API ve IntegrationTests varlık dosyalarında da aynı yama çözümlendi.
- **Blazor.** `dotnet nuget why`, `src/BusTicket.Web/BusTicket.Web.csproj` ve `tests/BusTicket.Web.Tests/BusTicket.Web.Tests.csproj` için `Microsoft.Extensions.Validation` sorgusunda WebAssembly ve MudBlazor → Components.Web → Components.Forms → Validation 10.0.16 yollarını gösterdi. Web varlık dosyasında hem `net10.0` hem `net10.0/browser-wasm` hedefi 10.0.16’yı çözümlüyor.

Dokuz projenin on hedefi karşılaştırıldı. Paket kimliği eklenmedi veya çıkarılmadı. Sürümü değişen 25 paket kimliğinin tamamı, değiştirilen yedi merkezi bildirimin kendisi veya çözümlenen grafikteki alt bağımlılığı. Paket bildirimlerinde Identity.EntityFrameworkCore’dan başlayan Relational zinciri EF Core 10.0.16’yı, Relational veya Identity.Stores üzerinden gelen Logging zinciri Logging.Abstractions 10.0.16’yı, Validation ise DI.Abstractions ve Options 10.0.16’yı gerektiriyor. SQLite ve EF Design 10.0.15’in Relational alt sınırı 10.0.15. Her ikisi de grafikte Relational 10.0.16 ile çözümlendi.

## Release derlemesi ve davranış

| Bağımsız kontrol | Sonuç |
| --- | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | Temiz aday kopyada çıkış kodu 0, **0 uyarı, 0 hata**. Uyarı bastırma parametresi kullanılmadı. |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | **749 geçti, 0 başarısız, 0 atlandı**. Birim, HTTP entegrasyon ve Web test projeleri çalıştı. |
| `dotnet publish src/BusTicket.Web/BusTicket.Web.csproj -c Release --no-restore -o ../web-publish -v:q` | Çıkış kodu 0. Üretilen statik çıktıda `Microsoft.Extensions.Validation.wasm` var. Web grafiğinin Mono browser-wasm runtime paketi 10.0.16. |
| `node browser-check/check-login.cjs` | Chrome 159.0.8154.58, yerel geçici sunucuda yayımlanan WebAssembly çıktısını çalıştırdı. Validation modülü HTTP 200 ile yüklendi. Boş giriş formu iki doğrulama mesajı gösterdi ve istek göndermedi. Dolu form beklenen JSON ile bir POST gönderdi. Test sunucusunun 401 yanıtı mevcut Türkçe hata mesajına dönüştü. Tarayıcı hatası görülmedi. |

Tam test paketi, depo fazının tüm testlerin geçmesi koşulu ve EF Core/Relational 10.0.16 ile SQLite 10.0.15 bileşiminin birden fazla iş akışını etkilemesi nedeniyle çalıştırıldı. İncelenen testler kayıt ve JWT claim sözleşmesini, hatalı veya süresi geçmiş token’ın reddini, yenileme rotasyonunu ve aynı koltuk için eşzamanlı satışta tek başarılı işlem kaldığını doğruluyor. Entegrasyon testleri gerçek API işlem hattı ve kendilerine ait geçici SQLite dosyalarını kullandı. Teste ayrılan TEMP/TMP dizininde çalışma sonunda DB, WAL veya SHM dosyası kalmadı. Tarayıcı betiği ve çıktılar `%TEMP%\BusTicket-dotnet-review-f233cf15928346fe8554e5e800668636` altında.

## Runtime gereksinimleri ve bulgular

Engelleyici depo bulgusu yok. Adayın `BusTicket.Api.runtimeconfig.json` dosyası `Microsoft.NETCore.App` ve `Microsoft.AspNetCore.App` için 10.0.0 taban sürümünü bildiriyor. Framework-dependent API, çalıştığı ortamın paylaşılan runtime’ına bağlı. Paket denetimi ve kurulu runtime envanteri ayrı kanıtlar gerektiriyor. Microsoft’un 8 Aralık güvenlik servisi her iki paylaşılan runtime için 10.0.16’yı yayımladı. [Microsoft Aralık 2026 servis duyurusu](https://devblogs.microsoft.com/dotnet/dotnet-and-dotnet-framework-december-2026-servicing-updates/)

- **DOTNET-RT-01 · P2 · Dağıtım doğrulaması açık.** Beklenen, API’nin dağıtım ortamında iki paylaşılan runtime’ın da en az 10.0.16 olması. Depoda dağıtım profili veya imaj tanımı ve inceleme kapsamında hedef ortam envanteri bulunmadı. Dağıtım ortamının güncelleme gereksinimi bu nedenle kesinleştirilemedi. 10.0.15 veya daha eski bir 10.0.x runtime kullanılıyorsa servis güncellemesi hâlâ gerekli. Hedefli kontrol, API’yi çalıştıran host veya imaj içinde `dotnet --list-runtimes` çıktısında her iki sürümü doğrulamak. Self-contained bir dağıtım kullanılıyorsa 10.0.16 veya sonrası runtime ile üretilen dağıtım çıktısı doğrulanmalı. Bu açık madde dağıtım ortamına ait.
- **DOTNET-RT-02 · P3 · Yerel envanter farkı.** Geliştirici tesliminde 10.0.15 bildirildi. `dotnet --info` ve `dotnet --list-runtimes` yerel x64 çalıştırıcıda SDK 10.0.405 ve hem `Microsoft.NETCore.App` hem `Microsoft.AspNetCore.App` 10.0.16 gösterdi. Yerel x64 BusTicket çalıştırıcısı için 10.0.16 kurulumu gerekmiyor. Ortam kaydı yenilenirse aynı envanter komutlarıyla doğrulanabilir. İnceleme sırasında makine genelinde SDK veya runtime değişikliği yapılmadı.

APPROVED — READY FOR USER DECISION
