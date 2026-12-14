# Aktarmalı Seferler — Developer teslimi

`feat/connecting-trips-navigation` dalı başlangıçta temizdi. HEAD ve yerel main aynı commit'teydi (`fed63ca4`). Stage A rotası `ConnectingTrips.razor` içinde mevcut.

## Değişiklik ve ekip koordinasyonu

- `src/BusTicket.Web/Layout/MainLayout.razor` paylaşılan dosyadır. Üst çubukta tema düğmesinden sonra, oturum koşulunun dışında, “Aktarmalı Seferler” adlı tek bir MudButton eklendi. Hedef `/aktarmali-seferler`. Mobil görünüm mevcut `appbar-action` simge stilini kullanır.
- `docs/phases/connecting-trips-navigation/developer.md` bu teslim kaydıdır. Birleştirme öncesinde ortak UI dosyasının sahibiyle üst çubuktaki iki satırlık eklemeyi karşılaştırın.

## Tek tur doğrulama

| Kontrol | Sonuç | Kanıt |
|---|---|---|
| Git durumu, kapsam ve `git diff --check` | PASS | Beklenen dalda yalnızca ortak bileşen ve yeni rapor dizini göründü. İzlenen dosyanın farkı iki ek satırdı. Boşluk kontrolü çıkış kodu 0. |
| `dotnet build BusTicket.slnx -c Release -v:q` | PASS | 0 uyarı, 0 hata. |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | PASS | 749 geçti, 0 başarısız, 0 atlandı. |
| Anonim Chrome, 1440 ve 390 piksel | PASS | Her iki genişlikte de erişilebilir adıyla bulunan bağlantı ekran içindeydi. Tıklama beklenen rotayı ve “Aktarmalı seferler” başlığını açtı. |
| Oturum açmış yolcu | PASS (kaynak), SKIP (tarayıcı) | Bağlantı AuthorizeView dışında koşulsuz oluşturuluyor. Tarayıcıda yalnızca anonim oturum kullanıldı. |
| Ana sayfadan direkt sefer araması | FAIL | Mobil tarayıcıda “Nereden” alanına Ankara girildi. Ankara seçeneğini tıklama adımı 10.000 ms içinde tamamlanamadı. Varış seçimine ve /seferler sonucuna ulaşılamadı. |

Reviewer için açık kontrol, şehir seçenekleri yüklenen bir oturumda direkt sefer aramasını uçtan uca doğrulamaktır. Zaman aşımının nedeni belirlenmedi. Tek doğrulama turundan sonra uygulama değişikliği yapılmadı.
