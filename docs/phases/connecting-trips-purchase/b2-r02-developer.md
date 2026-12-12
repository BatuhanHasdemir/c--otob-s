# B2-R02 · Satın alma durumunu salt okunur sorgulama

12 Aralık 2026 · `feat/connecting-trips-purchase` · Taban `5a6494743cda42b29d1fc596df4e263221a6eb60`. Proje sahibi mimari, ürün ve ortak dosya kararlarını onayladı. Teslim yalnız [B2-R02](b2-reviewer.md) kapsamındadır.

## Kök neden ve düzeltme

Detay için kullanılan EF Core `BeginTransactionAsync` SQLite üzerinde `BEGIN IMMEDIATE` açıyordu. By-key de kimlik aramasından sonra aynı metodu çağırıyordu. Başka bir yazıcı kilidi tutarken iki GET de zaman aşımıyla `409 concurrency_conflict` verebiliyordu.

Her iki GET artık aynı kapsamlı AppDbContext bağlantısında `BeginTransaction(deferred: true)` ve EF Core `UseTransactionAsync` kullanıyor. İlk SELECT kullanıcıyla birlikte kimliği veya anahtarı filtreliyor ve WAL görüntüsünü sabitliyor. Ayaklar, PNR üzerinden sahipliği denetlenen rezervasyonlar, biletler, iadeler ve ödeme operasyonları aynı görüntüden okunuyor. DTO tamamlandıktan sonra EF bağlantısı işlemden ayrılıyor, işlem commit edilmeden kapatılıyor ve bağlantı serbest bırakılıyor.

GET yolunda kayıt değişikliği, SaveChanges veya simülatör çağrısı yok. POST son durum okumasında da bu yolu kullanıyor. Ayırma, tahsilat, kesinleştirme, kurtarma ve iade yazma işlemleri ile anahtar tekrar denetimleri değişmedi. Passenger politikası, no-store, DTO ve terminal durum eşlemeleri korundu.

## Değişen dosyalar

- `src/BusTicket.Application/Abstractions/IApplicationDbContext.cs` — tutarlı okuma sözleşmesi.
- `src/BusTicket.Infrastructure/Persistence/AppDbContext.cs` — ertelenmiş SQLite işlemi ve EF bağlantı yönetimi.
- `src/BusTicket.Application/Bookings/ConnectingPurchaseService.cs` — iki sahiplikli sorgunun ortak okuma yolu.
- `tests/BusTicket.IntegrationTests/Bookings/ConnectingPurchaseTests.cs` — bir kilit testi ve dört eşzamanlılık vakası.
- `docs/phases/connecting-trips-purchase/b2-r02-developer.md` — bu teslim.

## Tek geçiş doğrulaması

| Komut | Çıkış | Sonuç |
| --- | ---: | --- |
| `dotnet build BusTicket.slnx -c Release -v:q` | 0 | PASS · 0 uyarı, 0 hata |
| `dotnet test --solution BusTicket.slnx -c Release --no-build` | 0 | 804 toplam · 804 PASS · 0 FAIL · 0 SKIP |

Beş yeni vaka ve mevcut B1–B3 oluşturma, idempotency, terminal sonuç, yeniden başlatma ve kurtarma testleri tam çözüm koşusunda geçti. Ek koşu yapılmadı.

- **Kilitli yazıcı · PASS.** İzole dosyada WAL doğrulandı. İki ayak, dört bilet ve 1.600 TL içeren satışın POST yanıtı 201 oldu. Ayrı bağlantı `BeginTransaction(deferred: false)` ile BEGIN IMMEDIATE tutarken toplamı değiştirdi. Commit öncesinde detay ve by-key 200 ve no-store döndürdü. Her iki JSON gövdesi de satışın özgün yanıtıyla birebir eşleşti. Yazıcının değişikliği geri alındı. Aynı bağlantının `PRAGMA data_version` değeri değişmedi. Simülatörde yalnız ilk satışın bir tahsilat çağrısı ve sıfır iade çağrısı vardı.
- **Erişim · PASS.** Her iki uçta yabancı yolcu ve bulunmayan kimlik veya anahtar 404, oturumsuz istek 401, firma yöneticisi 403 aldı.
- **Eşzamanlı onay ve iade · 4 PASS.** Her uç için EF komut bariyeri üst kayıt okunduktan sonra ayak sorgusunu veya ilk ayağın biletleri okunduktan sonra iade sorgusunu durdurdu. Ayrı HTTP isteği aynı anahtarla bekleyen satışı onayladı veya ilk bileti iptal edip iadeyi tamamladı. Bariyer açılınca ilk GET önceki JSON gövdesini eksiksiz döndürdü. Sonraki GET onaylı satış ve dört bileti ya da iptal edilen biletin başarılı iadesini gösterdi. Zamanlamaya dayalı bekleme kullanılmadı.

## Riskler ve bağımsız inceleme devri

Ertelenmiş işlem SQLite düzeyinde yazmayı yasaklamaz. Okuma yoluna ileride yazma eklenirse kilit yükseltme riski oluşur. Görüntü ilk SELECT anına aittir. Sonraki commit bir sonraki istekte görünür. Uzun süreli WAL yükü ölçülmedi.

Engellenen kabul ölçütü yok. B2-R03, B3-R01, B3-R02 ve B4 kapsam dışı kaldı. Bağımsız Reviewer için odak noktaları kilit tutulurken iki GET, sorgular arasındaki commit sırasında görüntü bütünlüğü ve POST yazma kilitlerinin korunmasıdır. Bağımsız inceleme başlatılmadı ve kabul kararı verilmedi.
