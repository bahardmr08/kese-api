# Kese — Dijital Cüzdan API'si

Kullanıcıların cüzdan açıp para yükleyebildiği, birbirine para gönderebildiği ve işlem geçmişini görebildiği bir REST API.
Amaç, para taşıyan bir sistemin temel kurallarını doğru uygulamak: tutarlar `decimal`, transferler tek transaction içinde, aynı istek iki kez gelirse para iki kez gitmez.

## Teknolojiler

- .NET 10, ASP.NET Core Web API (controller tabanlı)
- Entity Framework Core 10 + SQLite, migration'lar
- OpenAPI + Swagger UI
- Hata cevapları ProblemDetails (RFC 9457) biçiminde

## Mimari

Clean Architecture; bağımlılıklar yalnız içe doğru:

```
Kese.Api            → HTTP: controller'lar, hata yakalama, başlangıç ayarları
Kese.Application    → iş akışları (WalletService, TransferService), repository arayüzleri, DTO'lar
Kese.Infrastructure → EF Core, SQLite, repository uygulamaları
Kese.Domain         → varlıklar ve iş kuralları (Wallet, Transfer); hiçbir katmana bağlı değil
```

## Çalıştırma

```bash
dotnet tool restore
dotnet run --project src/Kese.Api
```

Swagger arayüzü: http://localhost:5192/swagger
Veritabanı (`kese.db`) geliştirme ortamında ilk açılışta kendiliğinden oluşur.

Testler (unit testler domain kurallarını, integration testler gerçek bir SQLite veritabanı üzerinde transaction, eşzamanlılık ve idempotency'yi sınar):

```bash
dotnet test
```

## Uç noktalar

| Metot | Yol | Açıklama |
|---|---|---|
| POST | `/api/wallets` | Cüzdan aç (`ownerName`, `currency`: TRY, USD, EUR) |
| GET | `/api/wallets` | Cüzdanları listele |
| GET | `/api/wallets/{id}` | Tek cüzdan |
| POST | `/api/wallets/{id}/deposit` | Para yükle (`amount`) |
| POST | `/api/wallets/{id}/withdraw` | Para çek (`amount`); bakiye yetmezse 400 |
| GET | `/api/wallets/{id}/transactions?page=1&pageSize=20` | İşlem geçmişi, en yeniden eskiye |
| POST | `/api/transfers` | Transfer (`fromWalletId`, `toWalletId`, `amount`); `Idempotency-Key` başlığı zorunlu |
| GET | `/api/transfers/{id}` | Tek transfer |

## İş kuralları

- Tutar sıfırdan büyük olmalı ve en fazla 2 ondalık basamak taşıyabilir (`10.005` reddedilir).
- Bakiye hiçbir zaman eksiye düşmez; başarısız bir işlem bakiyeye de geçmişe de dokunmaz.
- Her bakiye değişikliği bir işlem kaydı üretir ve ikisi aynı veritabanı transaction'ında yazılır.
- Her işlem kaydı, işlemden sonraki bakiyeyi (`balanceAfter`) taşır; geçmiş bakiyenin nasıl oluştuğunu açıklar.
- Transfer yalnız aynı para birimindeki iki farklı cüzdan arasında yapılır.

## Transfer: transaction, idempotency, eşzamanlılık

**Tek transaction.** Bir transfer dört şey yazar: iki bakiye, iki işlem kaydı (`TransferOut` / `TransferIn`) ve transfer kaydı. Hepsi tek `SaveChanges` çağrısında, yani tek veritabanı transaction'ında yazılır; ya hepsi kaydedilir ya hiçbiri.

**Idempotency.** Ağ koptuğunda istemci isteği tekrar gönderebilir. Para iki kez gitmesin diye her transfer bir `Idempotency-Key` başlığı taşır:

- Yeni transfer için yeni bir anahtar (ör. GUID), tekrar denemede aynı anahtar gönderilir.
- Aynı anahtar aynı istekle tekrar gelirse ilk sonuç döner, para yeniden hareket etmez; cevapta `Idempotent-Replayed: true` başlığı olur.
- Aynı anahtar farklı bir istekle gelirse 422 döner.
- Asıl güvence veritabanındaki benzersiz indekstir: iki istek aynı anda kontrolü geçse bile ikincisi kaydedilemez.
- Yalnız başarılı transferler hatırlanır; bakiye yetmediği için reddedilen bir anahtar, bakiye yüklendikten sonra tekrar kullanılabilir.

**Eşzamanlılık.** İki istek aynı cüzdanın bakiyesini aynı anda okuyup değiştirmeye çalışırsa (ör. 100 TL'den aynı anda iki kez 80 TL çekmek) ikisi de başarılı olamaz. Her cüzdanın bir `Version` sütunu var ve güncelleme `WHERE Version = <okunan>` ile yapılır (optimistic concurrency). Geç kalan istek hiçbir şey kaydetmeden 409 alır ve güvenle tekrar denenebilir; transferde aynı `Idempotency-Key` ile.

## Hata kodları

| Kod | Ne zaman |
|---|---|
| 400 | Geçersiz istek ya da iş kuralı ihlali (eksik alan, geçersiz tutar, yetersiz bakiye, farklı para birimi) |
| 404 | Cüzdan ya da transfer bulunamadı |
| 409 | Aynı cüzdan ya da aynı anahtar başka bir istekle aynı anda değişti; hiçbir şey kaydedilmedi, tekrar denenebilir |
| 422 | `Idempotency-Key` daha önce farklı bir transfer için kullanılmış |

## Yol haritası

- [x] Cüzdan açma ve listeleme, katmanlı yapı, Swagger
- [x] Para yükleme ve çekme, işlem geçmişi, unit testler
- [x] Cüzdanlar arası transfer: transaction, idempotency key, eşzamanlı istekler
- [ ] JWT ile kimlik doğrulama: herkes yalnız kendi cüzdanını görür
- [ ] Integration testler ve GitHub Actions ile CI
