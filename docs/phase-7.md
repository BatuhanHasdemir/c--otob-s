# Faz 7 — Yönetici arayüzü ve audit

**Durum:** tamamlandı.

- `dotnet build`: 0 uyarı, 0 hata.
- `dotnet test`: 669/669 yeşil (222 birim, 246 entegrasyon, 201 Web). Faz 6'ya göre +22 birim, +16 entegrasyon, +92 Web.

## Faz başında alınan kararlar

| Konu | Karar |
|---|---|
| Audit kaydının `CompanyId`'si | **Verinin firması.** Kayıt, işlemi yapanın değil, değişen verinin firmasına yazılır. Yolcunun satın alması, iptali ve iadesi seferin firmasının kayıtlarında görünür. İşlemi yapanın firması seçilseydi yolcu işlemleri hiçbir firmaya görünmezdi, çünkü yolcunun firması yoktur. |
| Kişisel veri | **Audit'e hiç yazılmaz.** Yolcu adı, e-posta ve ad soyad kayıtlarda yoktur. İşlemi yapan yalnızca `UserId` ile tutulur. Okunurken, okuyanın bilmeye yetkili olduğu kişilerin e-postası canlı olarak bulunup gösterilir. |

## Ne yapıldı

**Sunucu (audit)**

- **Domain:** `AuditLog` (`Domain/Audit/AuditLog.cs`). Yalnızca `Record(...)` ile oluşturulur. Zaman UTC olmak zorundadır; eylem, entity adı ve kimlik zorunludur. IP adresi en fazla 45 karakterdir. Değiştiren ya da silen bir metot yoktur.
- **Contracts** (`Contracts/Audit/AuditContracts.cs`):
  - `AuditNames`: entity adları, eylemler (`Created`, `Updated`, `Deleted`), güvenlik olayları (`RefreshTokenReuseDetected`, `AccountLockedOut`) ve yapay özellikler (`SeatCount`, `SeatLayout`, `Role`).
  - `AuditLogQuery` / `AdminAuditLogQuery`: İstanbul günü olarak tarih aralığı, entity, tek kaydın kimliği, sayfa. Ters aralık ve bilinmeyen entity `400` döner.
  - `AuditLogDto`, `AuditActorDto`, `AuditChangeDto`.
- **Application** (`Application/Audit`):
  - `AuditLogService`: sorgu, sayfalama, kayıtların okunur adları (firma ve tip adı, plaka, güzergâh, PNR, yönetici e-postası).
  - `AuditViewer`: kimin kimi görebileceği.
  - `AuditLogMapping`: işlemi yapan, değişiklik JSON'unun okunması, plakanın biçimlenmesi.
  - `ISecurityAuditLog`: güvenlik olaylarının arayüzü.
  - `AuthService`: refresh token yeniden kullanılınca güvenlik kaydı yazar.
  - `IIdentityService.DescribeUsersAsync`: e-posta, rol ve firma bilgisi.
- **Infrastructure** (`Infrastructure/Audit`):
  - `AuditSaveChangesInterceptor`: her `SaveChanges` içinde kayıtları ekler.
  - `AuditPolicy`: neyin hangi özelliklerle yazılacağı.
  - `AuditCompanyResolver`: kaydın firmasını bulur.
  - `SecurityAuditLog`.
  - `AuditLogConfiguration` ve `AddAuditLogs` migration'ı: tablo, üç index ve iki tetikleyici.
  - `IdentityService`: hesap kilitlenince güvenlik kaydı yazar.
- **API** (`Controllers/AuditLogControllers.cs`):
  - `GET /api/company/audit-logs` (`CompanyAdmin`): yalnızca kendi firmasının kayıtları.
  - `GET /api/admin/audit-logs` (`PlatformAdmin`): bütün kayıtlar, isteğe bağlı firma filtresiyle.
  - İki uç da önbelleğe alınmaz. Yazan, değiştiren ya da silen bir uç yoktur.

**Web (yönetici arayüzü)**

- **Firma paneli** (`Pages/CompanyPanel`, yalnızca `CompanyAdmin`):

  | Adres | Sayfa |
  |---|---|
  | `/firma/seferler` | Seferler: İstanbul tarihine göre filtre, satılan/toplam koltuk, durum. Düzenle ve sil yalnızca satılmamış, kalkmamış planlı seferde. **İptal et** satılmış seferde de kalkışa kadar. Her seferin kayıt geçmişine bağlantı |
  | `/firma/seferler/yeni`, `/firma/seferler/{id}` | Tek sefer oluşturma ve düzenleme. Düzenlenemeyen seferde form kilitli, nedeni yazılı |
  | `/firma/seferler/toplu` | Toplu sefer: tarih aralığı, haftanın günleri, "N sefer oluşturulacak." ön izlemesi |
  | `/firma/otobusler` | Otobüs ekleme, düzenleme, pasifleştirme, silme |
  | `/firma/otobus-tipleri`, `/firma/otobus-tipleri/yeni`, `/firma/otobus-tipleri/{id}` | Otobüs tipleri ve koltuk düzeni editörü |
  | `/firma/kayitlar` | Firmanın işlem kayıtları. `?kayit=Trip&id=…` ile tek kaydın geçmişi |

- **Platform paneli** (`Pages/PlatformPanel`, yalnızca `PlatformAdmin`):

  | Adres | Sayfa |
  |---|---|
  | `/yonetim/firmalar` | Firmalar ve yeni firma |
  | `/yonetim/firmalar/{id}` | Ad değiştirme, aktifleştirme/pasifleştirme (onaylı), yönetici ekleme ve pasifleştirme, kayıt geçmişi bağlantıları |
  | `/yonetim/kayitlar` | Bütün firmaların kayıtları, firma filtresi ve IP sütunu |

- **Bileşenler:**
  - `PanelNav`: bölüm sekmeleri, `aria-current`.
  - `SeatLayoutGrid`: düzen ızgarası, her hücre etiketli bir düğme.
  - `TripFields`: şehir, otobüs, saat, süre ve fiyat alanları.
  - `AuditLogList`: filtreler, tablo, sayfalama, tek kaydın geçmişi.
- **Mantık düz sınıflarda** (`Management/`):
  - `SeatLayoutEditor`: editörün durumu ve kuralları.
  - `TripForm`, `BulkTripForm`, `CompanyTripRules`: sefer formları, düğme kuralları, onay ve sonuç metinleri.
  - `ManagementForms`: otobüs tipi, otobüs, firma ve yönetici formları.
  - `AuditText`: kayıtların Türkçe metni.
  - `Layout/PanelLinks`: panel menüsü.
  - `Ui/CitySearch`: şehir arama. Yolcu arama formu da artık bunu kullanıyor.
- **API istemcisi:** `BusTicketApi.Management.cs` (otobüs tipi, otobüs, sefer, toplu sefer, sefer iptali, firma, yönetici, audit) ve `QueryString`.
- **Menü:** `AuthorizeView` ile rolüne göre **Firma paneli** ya da **Yönetim**. Ana sayfada yöneticiye paneline giden bir not çıkar. Rolüne açık olmayan sayfada "Bu sayfa hesabınızın rolüne açık değil." yazar.

## Uçtan uca iz: firma yöneticisi otobüs tipi oluşturuyor ve kaydını görüyor

1. **Editör.** `BusTypeEdit.razor` (`/firma/otobus-tipleri/yeni`) açılınca 13 sıralı bir 2+1 düzen hazır gelir: `SeatLayoutEditor.FromPreset`.
   - Hücre tıklamaları `SeatLayoutGrid` → `SeatLayoutEditor.ToggleSeat` / `ClickInPairMode` ile gider.
   - **Otomatik eşle** `PairNeighbours`, **Numaraları sırala** `Renumber` çağırır.
   - `Problems()` boş değilse **Kaydet** devre dışıdır (koltuk yok ya da 80'den fazla).
2. **İstek.** `SaveAsync` → `new SaveBusTypeRequest(name, _editor.ToRequestSeats())` → `BusTicketApi.CreateBusTypeAsync` → `SendAsync<BusTypeDto>(POST, "api/company/bus-types")` → `AuthMessageHandler` (Bearer, `401` olursa token yenilenir ve istek bir kez tekrarlanır).
3. **Sunucu.** `CompanyBusTypesController` (`CompanyAdmin` politikası; yönetici ve firması her istekte aktif mi diye bakılır) → `BusTypeService.CreateAsync`:
   - `BusType.Create(currentUser.RequireCompanyId(), …)`. Firma token'dan gelir. Koltuk düzeni domain'de `SeatLayout.EnsureValid` ile yeniden doğrulanır.
   - Ad tekilliği denetlenir → `db.SaveChangesAsync`.
4. **Audit, aynı `SaveChanges` içinde.** `AuditSaveChangesInterceptor.SavingChangesAsync`:
   1. `DetectChanges` → değişen entity'ler okunur. Bir `AuditLog` değiştirilmek ya da silinmek isteniyorsa istisna fırlatılır.
   2. `AuditPolicy.Collect`:
      - `BusType` için `Created` taslağı, yalnızca izin listesindeki `Name` ile.
      - 41 `BusTypeSeat` satırı ayrı kayıt olmaz. Taslağa `SeatCount: 41` ve sıkıştırılmış düzen (`"1:1.1-2 2:1.2-1 …"`) olarak eklenir.
   3. `AuditCompanyResolver.ResolveAsync`: `BusType` firmasını doğrudan taşır.
   4. `AuditLog.Record(now, currentUser.UserId, companyId, "Created", "BusType", id, json, currentUser.IpAddress)` aynı context'e eklenir.

   Otobüs tipi ve audit kaydı tek transaction'da commit edilir. Biri başarısız olursa ikisi de yazılmaz.
5. **Cevap.** `201` + `BusTypeDto`. Bildirimde "Otobüs tipi oluşturuldu." yazar ve liste açılır.
6. **Kaydın okunması.** `CompanyAuditLogs.razor` (`/firma/kayitlar?kayit=BusType`) → `AuditLogList` → `BusTicketApi.GetCompanyAuditLogsAsync` → `GET /api/company/audit-logs?entity=BusType&page=1&size=50` → `CompanyAuditLogsController.List` → `AuditLogService.ListForCompanyAsync`:
   1. Firma token'dan alınır (`RequireCompanyId`). Sorguda firma parametresi kabul edilmez.
   2. `AuditLogs` firma, tarih (İstanbul günü → UTC aralığı) ve entity ile süzülür, `Id` azalan sırada sayfalanır.
   3. Okunur adlar o anki verilerden bulunur: tip adı, plaka (`PlateNumbers.Format`), güzergâh ve kalkış, PNR.
   4. İşlemi yapan `AuditViewer` kurallarıyla eşlenir: firma yöneticisi kendi firmasının yöneticilerinin e-postasını görür. Yolcuların ne kimliği ne e-postası görünür. IP yalnızca platform yöneticisine gider.
   5. `ChangesJson` → `AuditLogMapping.ParseChanges` → `ForDisplay` (plaka biçimi) → `PagedResult<AuditLogDto>`.
7. **Gösterim.** `AuditText` sabit İngilizce adları Türkçeye çevirir: "Otobüs tipi · Oluşturuldu", "Koltuk sayısı: 41".
   - Değerler okunur hale getirilir: şehir kimliği şehir adı olur, UTC zaman İstanbul saatine çevrilir, para ₺ ile yazılır, durum Türkçe gösterilir.
   - Düzen "10 sıra, 5 sütun, 20 çift" özetiyle gösterilir, tıklanınca tamamı açılır.
   - Bulunamayan kimlik kısa kimlik olarak gösterilir (`#` + son 8 karakter).

**Platform tarafı kısaca:** `CompanyDetail.razor` → **Pasifleştir** → onay → `POST /api/admin/companies/{id}/admins/{userId}/deactivate`. Identity kullanıcısının `IsActive` alanı değişir. Interceptor bunu firmanın kaydı olarak yazar: "Kullanıcı · Güncellendi · Durum: Aktif → Pasif". Platform kayıtlarında bu satır IP ve işlemi yapan platform yöneticisinin e-postasıyla görünür.

## Kararlar ve nedenleri

- **Kaydı servisler değil interceptor yazar.** Her `SaveChanges` kendi kaydını taşır. Yeni bir servis audit çağrısını unutamaz. Değişiklik geri alınırsa kayıt da geri alınır (`A_change_that_fails_to_save_leaves_no_record`). PLAN §9 "aynı `SaveChanges` içinde" diyor.
- **Her entity için izin listesi.** Yazılacak özellikler `AuditPolicy`'de tek tek sayılır. Sonradan eklenen bir alan, biri karar verene kadar kayda girmez. Kara liste olsaydı, ileride eklenen kişisel ya da gizli bir alan sessizce audit'e akardı. Listede yolcu adı, e-posta, ad soyad, parola hash'i, security stamp, token ve istek hash'leri yoktur.
- **Koltuk satırları ve rol bağlantıları kendi kaydını almaz.** Bir otobüs tipini düzenlemek bütün koltuk satırlarını yeniden yazar, satır başına kayıt onlarca anlamsız satır demekti. Bunun yerine tipin kaydına koltuk sayısı ve düzenin önceki/sonraki hali yazılır, yalnızca düzen gerçekten değiştiyse. Identity'nin `AspNetUserRoles` satırları da kullanıcının `Role` özelliği olarak yazılır.
- **Ekleme-only üç katmanda.**
  1. Güncelleyen ya da silen bir HTTP ucu yok.
  2. Interceptor değiştirilmek ya da silinmek istenen `AuditLog` görürse istisna fırlatır.
  3. SQLite tetikleyicileri (`TR_AuditLogs_NoUpdate`, `TR_AuditLogs_NoDelete`) ham SQL'i de durdurur, `ExecuteUpdate`/`ExecuteDelete` dahil.
- **Okunur adlar kayıtta değil, okurken bulunur.** Kişisel veri kayda girmediği için yönetici e-postası, firma adı ve plaka listelenirken o anki veriden alınır. Kimin neyi göreceğine `AuditViewer` karar verir. Firmanın adı değişirse eski kayıtlarda da yeni ad görünür. Silinmiş bir kaydın adı yoktur, son değerleri değişikliklerde durur.
- **Güvenlik olaylarını tespit eden servis yazar.** Hesap kilitlenmesi ve refresh token'ın yeniden kullanılması bir entity değişikliği değildir, interceptor bunları göremez. `SecurityAuditLog` kaydı kendi `SaveChanges`'iyle yazar ve `CancellationToken.None` kullanır. İstemci bağlantıyı kesse bile kayıt yazılır.
- **Arayüz mantığı düz sınıflarda.** Editör, form doğrulaması, düğme kuralları ve Türkçe metinler bileşen dışında, tarayıcısız test edilir (PLAN §11'de Blazor için otomatik arayüz testi yok).
  - Web projesi yalnızca Contracts'a bağlıdır.
  - Web.Tests ayrıca Domain'e referans verir. Böylece editörün ürettiği her düzen, sunucunun kullandığı `SeatLayout.Validate` ile denetlenir.
- **Panellerdeki rol kontrolü yalnızca arayüz için.** `[Authorize(Roles = …)]` ve menüdeki `AuthorizeView` yanlış sayfaya girmeyi önler. Asıl kontrol sunucudadır: firma her zaman token'dan alınır, başka firmanın kaydı `404` döner.
- **Türkçe metin istemcide.** API sabit İngilizce adlar ve kültürden bağımsız değerler gönderir, `AuditText` bunları Türkçeye çevirir. Hata kodlarında `ErrorMessages` aynı şekilde çalışıyor.
- **Kısa kimlik son 8 karakter.** Kimlikler sürüm 7 GUID'dir ve ilk karakterleri zaman damgasıdır. Yakın zamanda oluşturulan otobüs ile otobüs tipi tarayıcı doğrulamasında aynı `#01a2388d` ile göründü. Son 8 karakter rastgeledir ve kayıtları ayırt eder.

## Eklenen paketler

Yok. Web.Tests'e yeni bir proje referansı (Domain) eklendi, paket eklenmedi.

## Testler

| Proje | Test sınıfı | Kanıtladığı |
|---|---|---|
| UnitTests | `AuditLogRecordTests` | Kayıt verileni aynen tutuyor. Zaman UTC olmak zorunda. Eylem, entity, kimlik ve değişiklik zorunlu. Uzun IP adresi kesiliyor, boş IP `null` oluyor |
| UnitTests | `AuditLogMappingTests` | Değişiklikler kültürden bağımsız metin olarak, kayıt sırasıyla okunuyor. Beklenmeyen JSON boş liste oluyor. Kullanıcı yoksa işlemi yapan sistem ya da anonim istek. Yolcunun adı hiç kimseye gösterilmiyor, kimliğini yalnızca platform yöneticisi görüyor. Firma yöneticisi kendi firmasına ve platforma, platform yöneticisi yalnızca platforma adıyla görünüyor. Silinmiş kullanıcı "bilinmeyen". Plaka biçimli, diğer değerler olduğu gibi. Filtredeki kimlik, kayıttaki biçimiyle eşleşecek şekilde düzenleniyor |
| UnitTests | `AuditLogQueryTests` | Her audit entity'si geçerli filtre, diğerleri reddediliyor. Ters tarih aralığı reddediliyor |
| IntegrationTests | `AuditLogTests` | Firma yöneticisinin değişiklikleri işlemi yapanla ve değerlerle yazılıyor. Koltuk düzeni tek kayıtta, yalnızca değiştiğinde. **Satın alma seferin firmasına, yolcunun kişisel verisi olmadan yazılıyor.** İptal ve iadeler firmaya yazılıyor. Firma yalnızca kendi kayıtlarını görüyor. Yönetici hesapları gizli alan olmadan yazılıyor ve yalnızca bilmeye yetkili olana adıyla gösteriliyor. Kilitlenme bir kez, refresh token'ın yeniden kullanılması da kayda geçiyor. Arka plan işi "sistem" olarak yazılıyor. **Kayıtlar ham SQL'le de değiştirilemiyor ve silinemiyor.** Kaydedilemeyen değişiklik kayıt bırakmıyor. Platform yöneticisi firma, entity ve İstanbul gününe göre süzüyor, en yeni önce sayfalanıyor. Geçersiz sorgu `400`. Yolcu iki uçta, firma yöneticisi platform ucunda `403`, anonim `401`. Silme isteği `405` |
| Web.Tests | `SeatLayoutEditorTests` | 2+1 ve 2+2 hazır düzenler, 80 koltuk sınırı. En küçük boş numara. Silinen koltuğun eşi serbest kalıyor. Yalnızca aynı sıradaki bitişik koltuklar eşleniyor. Eşli koltuğa tıklamak eşi kaldırıyor. Yeni eş eskisini serbest bırakıyor. Otomatik eşleme soldan ikişer. Numaralama sıra sıra. Izgara küçülünce dışarıda kalan koltuklar siliniyor. Kayıtlı düzen aynen yükleniyor. **2000 adımlık rastgele düzenlemenin her adımında sunucu doğrulaması geçiyor** |
| Web.Tests | `TripFormTests`, `CompanyTripRulesTests` | Mevcut sefer Türkiye saatiyle düzenlenip değişmeden geri gönderiliyor. Gece yarısına yakın UTC kalkış Türkiye'de ertesi gün. Aynı şehir ve imkânsız süre gönderilmeden reddediliyor. Toplu seferde gün sayısı ve günlerin pazartesiden başlayan sırası. Düzenle/sil yalnızca satılmamış, gelecekteki seferde. İptal kalkışa kadar. Onay ve sonuç metinleri |
| Web.Tests | `AuditTextTests` | Her entity, eylem ve sunucunun yazdığı her özelliğin Türkçe adı var. Değerler adlara, Türkçe tarihe, paraya, duruma ve düzen özetine çevriliyor. İşlemi yapan ve kayıt etiketi. Aynı anda oluşturulan kayıtların kısa kimlikleri farklı |
| Web.Tests | `QueryStringTests`, `PanelLinksTests`, `CitySearchTests`, `ManagementApiTests` | Boş parametre atlanıyor, değerler kaçışlanıyor, tarih ve sayı kültürden bağımsız. Firma filtresi yalnızca verilince gidiyor. Panel menüsünde doğru sekme seçili. Şehir aramasında baştan eşleşen önce, Türkçe harf isteğe bağlı. İstemci doğru adreslere doğru gövdeyle gidiyor, ret kodunu `ApiException.Code` olarak taşıyor |

**Testin gerçekten başarısız olabildiğinin kanıtı (§11 yöntemi):**
- **Kişisel veri:** `AuditPolicy`'deki bilet izin listesine geçici olarak `Ticket.PassengerName` eklendi. `A_purchase_is_recorded_under_the_trip_company_without_the_passengers_personal_data` kırmızı oldu: kayıtta `PassengerName` göründü. Liste geri alınınca yeşile döndü.
- **Editör:** `SeatLayoutEditor.Remove` içindeki `Unpair(seat)` geçici olarak kaldırıldı. 3 editör testi kırmızı oldu, rastgele 2000 adımlık test de dahil: silinen koltuğun eşi var olmayan bir koltuğu göstermeye devam etti. Satır geri konunca yeşile döndü.
- **Kısa kimlik:** `Records_made_at_the_same_moment_have_different_short_ids` aynı milisaniyede iki sürüm 7 kimlik üretir. Eski uygulama ilk 8 karakteri, yani zaman damgasını alıyordu. Bu yüzden test eski kodla geçemez. Bu durum elle çalıştırılarak değil, kimlik yapısından gösterildi.

**Tarayıcıda elle doğrulama.** API (5080) ve Web, Claude'un yerleşik tarayıcısında, Faz 5'ten kalan demo veritabanıyla çalıştırıldı. Açık demo oturumuna dokunmamak için Web ayrıca 5091 portunda açıldı.
- **Firma yöneticisi:**
  - Otobüs tipi editörü: 2+2 düzen, 10 sıra. Son sıranın koridoruna koltuk eklendi. Elle eşleme ve yeniden numaralama sonrası kaydedildi, 41 koltuk.
  - Otobüs `06 dgr 241` olarak eklendi, "06 DGR 241" göründü. Seferi olan otobüsü silme Türkçe mesajla reddedildi.
  - Tek sefer oluşturuldu. Çarşamba ve Cuma toplu seferi önizlemedeki gibi 9 sefer oluşturdu. Bir sefer iptal edildi.
  - Kayıtlarda Türkçe değerler, işlemi yapanın e-postası, şehir adları, ₺ ve İstanbul saati göründü. `?kayit=Bus` filtresi çalıştı.
  - API yeniden başlatıldıktan sonra oturum sessizce yenilendi.
- **Platform yöneticisi:**
  - Firma oluşturuldu. Aynı ad büyük/küçük harf farkıyla reddedildi.
  - Firmaya yönetici eklendi ve pasifleştirildi. Firmanın adı değiştirildi.
  - Kayıtlarda firmanın oluşturulması ve ad değişikliği göründü. Kullanıcının oluşturulması, rol ataması ve pasifleştirilmesi üç ayrı satır olarak geldi. IP ve firma sütunları doluydu.
- **Doğrulamada bulunup düzeltilenler:**
  - Kayıtlarda plaka sıkıştırılmış haliyle (`06DGR241`) görünüyordu. Artık sunucu okurken biçimliyor.
  - Otobüs ile otobüs tipi aynı kısa kimlikle görünüyordu. Kısa kimlik artık son 8 karakter.
  - Koltuk düzeni uzun ham metindi. Artık özet olarak gösteriliyor, tamamı açılır ayrıntıda.
  - Pasifleştirme metinleri oturumların "kısa süre içinde" kapanacağını söylüyordu. Oysa `CompanyAdmin` politikası her istekte yöneticinin ve firmanın aktifliğine bakıyor. Metin "hemen geçersiz olur" olarak düzeltildi.
- Konsolda uygulama hatası yok.

## Varsayımlar

1. **Audit kapsamı PLAN §9'daki liste:** Company, BusType (koltuklarıyla), Bus, Trip, Booking, Ticket, Refund, kullanıcı (rol, firma, aktiflik). `Payment` ve refresh token yazılmaz. Ödemenin sonucu rezervasyonun durumunda, iade de `Refund`'da görünür.
2. **`Booking.UserId` kayda girmez.** Rezervasyonu kimin yaptığı işlemi yapan sütunundan zaten bellidir. Yolcuyu bilete bağlayan bir kimlik ise kişisel veriye köprü olurdu.
3. **IP adresi yalnızca platform yöneticisine gösterilir.** Firma yöneticisi yolcuların IP'sini görmez.
4. **İşlemi yapanın gösterimi:**
   - Platform yöneticisi herkesin kimliğini, yöneticilerin e-postasını görür.
   - Firma yöneticisi yalnızca kendi firmasının yöneticilerini adıyla görür.
   - Yolcunun e-postası hiç kimseye gösterilmez.
   - Kullanıcısız kayıt istek içinden geldiyse "Oturum açılmamış istek", istek dışından (arka plan işi, açılıştaki seed) geldiyse "Sistem" olarak görünür. Örneğin üye olma kaydı "Oturum açılmamış istek" görünür.
5. **Rol ataması ayrı bir `Updated` kaydıdır.** Identity, kullanıcıyı ve rolünü ayrı `SaveChanges` çağrılarıyla yazıyor. Yönetici oluşturulunca önce "Oluşturuldu", sonra "Rol: — → Firma yöneticisi" görünür.
6. **Okunur adlar canlıdır.** Firmanın adı değişince eski kayıtlarda da yeni ad görünür. Değerin kendisi (`Ad: Doğrulama Turizm → Doğrulama Turizm AŞ`) değişikliklerde kalır.
7. **Tarih filtresi İstanbul günüdür,** iki uç da dahil. Sayfa boyutu varsayılan 50.
8. **Koltuk düzeni metni** `numara:sıra.sütun-yanKoltuk` biçimindedir (örnek: `"1:1.1 2:1.3-3 3:1.4-2"`). Arayüz bunu "N sıra, M sütun, K çift" olarak özetler.
9. **Editör kuralları:**
   - Yan yana koltuklar aynı sırada ve bitişik sütunlardadır. Bir koltuğun en fazla bir yan koltuğu vardır.
   - Bir otobüs tipinde en fazla 80 koltuk, 30 sıra ve 9 sütun olur.
   - Yeni koltuk en küçük boş numarayı alır. **Numaraları sırala** önden arkaya, soldan sağa numaralar.
   - 2+1 düzende tekli koltuk 1. sütunda, ikililer 3–4'tedir (README'de anlatılan ve demo verisinde kullanılan düzen).
10. **Otobüs tipi değişikliği yalnızca yeni seferleri etkiler.** Mevcut seferlerin koltukları oluşturuldukları andaki düzenden kopyalanmıştır (Faz 3). Arayüz kaydettikten sonra bunu söyler.
11. **Sefer listesi bugünden başlar** (Türkiye günü), bitişi boştur. Sayfa boyutu 20.
12. **Toplu seferin varsayılanları:** yarından 30 gün sonrasına kadar, her gün, saat 09:00. Ön izleme sayıyı istemcide hesaplar, sunucu aynı aralığı yeniden doğrular.
13. **Firma pasifleştirme ve yönetici pasifleştirme onay ister. Aktifleştirme onaysızdır,** çünkü geri alınabilir ve kimseyi dışarıda bırakmaz.

## Bilinen eksikler ve notlar

- **Tetikleyiciler ileride bir tablo yeniden kurulumunda kaybolabilir.** SQLite'ta bazı şema değişiklikleri EF Core'un tabloyu yeniden oluşturmasını gerektirir. `AuditLogs` için böyle bir migration yazılırsa tetikleyiciler migration'a elle yeniden eklenmelidir.
- **Saklama süresi yok.** Kayıtlar silinemediği için tablo büyür. Arşivleme kapsam dışı.
- **Bekleyen iade için kayıt.** Faz 6'daki gibi, süreç çökerse `Pending` kalan iadeyi tarayan iş yok. Kayıtlarda bu iade "İşleniyor" olarak kalır.
- **Toplu seferde çakışan tarihler arayüzde listelenmiyor.** Sunucu çakışan tarihleri cevapta döndürüyor. Arayüz yalnızca "Otobüsün bu saatlerde başka bir seferi var." diyor.
- **Platform kayıtlarında otobüs kimlikleri kısa kimlik olarak görünür.** Platform yöneticisinin firmaların otobüslerini listeleyen bir ucu yok. Firma kendi kayıtlarında plakaları görür.
- **Dar ekran.** Kayıt tablosu ve sefer listesi dar ekranda yatay kayıyor. Faz 8 cilasında kart görünümüne geçilebilir.
- **Doğrulama verisindeki bozuk karakter.** Faz 6'da da belirtildiği gibi, önceki fazlarda doğrulama için kullandığım geçici PowerShell betikleri bazı test kayıtlarını bozuk karakterle yazdı. Bu bir uygulama hatası değil. Bu fazda arayüzden girilen veriler doğru göründü.
