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
Kese.Application    → iş akışları (WalletService), repository arayüzleri, DTO'lar
Kese.Infrastructure → EF Core, SQLite, repository uygulamaları
Kese.Domain         → varlıklar ve iş kuralları (Wallet); hiçbir katmana bağlı değil
```

## Çalıştırma

```bash
dotnet tool restore
dotnet run --project src/Kese.Api
```

Swagger arayüzü: http://localhost:5192/swagger
Veritabanı (`kese.db`) geliştirme ortamında ilk açılışta kendiliğinden oluşur.

Testler:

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

## İş kuralları

- Tutar sıfırdan büyük olmalı ve en fazla 2 ondalık basamak taşıyabilir (`10.005` reddedilir).
- Bakiye hiçbir zaman eksiye düşmez; başarısız bir işlem bakiyeye de geçmişe de dokunmaz.
- Her bakiye değişikliği bir işlem kaydı üretir ve ikisi aynı veritabanı transaction'ında yazılır.
- Her işlem kaydı, işlemden sonraki bakiyeyi (`balanceAfter`) taşır; geçmiş bakiyenin nasıl oluştuğunu açıklar.

## Yol haritası

- [x] Cüzdan açma ve listeleme, katmanlı yapı, Swagger
- [x] Para yükleme ve çekme, işlem geçmişi, unit testler
- [ ] Cüzdanlar arası transfer: transaction, idempotency key, eşzamanlı istekler
- [ ] JWT ile kimlik doğrulama: herkes yalnız kendi cüzdanını görür
- [ ] Integration testler ve GitHub Actions ile CI
