# B3 düzeltme 01 · Geliştirici teslimi · 12 Aralık 2026

Dal `feat/connecting-trips-purchase` · **Derleme PASS · Test FAIL · B3 kabulü beklemede**

## Değişen dosyalar ve düzeltme

- `tests/BusTicket.IntegrationTests/Tickets/ConnectingRefundTests.cs`
- `docs/phases/connecting-trips-purchase/b3-remediation-01-developer.md` (bu rapor)

Önceki 121:81 ve 167:95 konumlarında `leg.Booking.Pnr` okunurken nullable `Booking` için CS8602 oluşuyordu. Önceki `leg.Booking!.Seat(1)` ifadesi yalnız o erişimde uyarıyı bastırıyordu. Her iki testte de bilet kimliğini okumadan önce aynı kontroller eklendi.

```csharp
Assert.NotNull(leg.Booking);
Assert.NotNull(leg.Booking.Pnr);
var id = leg.Booking.Seat(1).TicketId;
```

İlk testte `GetBookingAsync` artık `leg.Booking.Pnr!` yerine doğrulanan `leg.Booking.Pnr` değerini kullanıyor. İkinci koltuğun aktif kalması ve yabancı yolcunun her iki PNR sorgusuna 404 alması kontrolleri korundu. Üretim kodu ve önceki B3 raporu değiştirilmedi.

## Tek doğrulama turu

| Komut | Komut çıkış kodu | Sonuç |
| --- | ---: | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | PASS · 0 uyarı, 0 hata · 4,24 sn |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 1 | FAIL · 799 toplam, 798 başarılı, 1 başarısız, 0 atlanan · 27,382 sn |

UnitTests ve Web.Tests geçti. IntegrationTests için Microsoft.Testing.Platform çıkış kodu 2 bildirdi. Dış komutun çıkış kodu 1 idi.

## Tek çalışma zamanı hatası

`BusTicket.IntegrationTests.Persistence.ConnectingMigrationTests.Upgrade_preserves_direct_sale_refund_relationships_and_filtered_unique_index`

`ConnectingMigrationTests.cs:29` üzerinden çağrılan `TicketTestHelpers.CancelTicketAsync` içinde (`TicketTestHelpers.cs:16`) bilet iptali HTTP 200 yerine HTTP 500 döndürdü.

```text
Assert.Equal() Failure: Values differ
Expected: OK
Actual:   InternalServerError
```

## Kalan kabul ölçütleri ve bağımsız inceleme

`ConnectingRefundTests` için hata bildirilmedi. Doğrudan satışın iade ilişkileri ve filtreli benzersiz indeksin yükseltmede korunması bu koşuda doğrulanamadı. Tam çözüm test kapısı açık kaldı. HTTP 500'ün nedeni araştırılmadı. Düzeltme ve yeniden doğrulama ayrı bir Developer oturumuna bırakıldı.

Bağımsız incelemeye devir beklemede. Sağlayıcı operasyonları, tahsisler, firma bazlı audit kayıtları ve yönetim yanıtının bağımsız karşılaştırması henüz yapılmadı. Yeni rol başlatılmadı.
