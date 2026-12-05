# Kese — Dijital Cüzdan API'si

[![CI](https://github.com/bahardmr08/kese-api/actions/workflows/ci.yml/badge.svg)](https://github.com/bahardmr08/kese-api/actions/workflows/ci.yml)

Kullanıcıların kayıt olup giriş yaptığı, cüzdan açıp para yükleyebildiği, birbirine para gönderebildiği ve işlem geçmişini görebildiği bir REST API. Herkes yalnız kendi cüzdanlarını görür.
Amaç, para taşıyan bir sistemin temel kurallarını doğru uygulamak: tutarlar `decimal`, transferler tek transaction içinde, aynı istek iki kez gelirse para iki kez gitmez.

## Teknolojiler

- .NET 10, ASP.NET Core Web API (controller tabanlı)
- Entity Framework Core 10 + SQLite, migration'lar
- OpenAPI + Swagger UI
- JWT Bearer ile kimlik doğrulama; şifreler ASP.NET Core Identity'nin `PasswordHasher`'ı ile (PBKDF2) saklanır
- Hata cevapları ProblemDetails (RFC 9457) biçiminde
- xUnit ile unit, integration ve uçtan uca API testleri (`WebApplicationFactory`)
- GitHub Actions ile CI: her push ve pull request'te derleme ve tüm testler

## Mimari

Clean Architecture; bağımlılıklar yalnız içe doğru:

```
Kese.Api            → HTTP: controller'lar, JWT doğrulaması, hata yakalama, başlangıç ayarları
Kese.Application    → iş akışları (AuthService, WalletService, TransferService), arayüzler, DTO'lar
Kese.Infrastructure → EF Core, SQLite, repository'ler, token üretimi, şifre hash'leme
Kese.Domain         → varlıklar ve iş kuralları (User, Wallet, Transfer); hiçbir katmana bağlı değil
```

## Çalıştırma

```bash
dotnet tool restore

# Token imza anahtarı repoda yok. Geliştirmede user-secrets'a bir kez yazılır:
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)" --project src/Kese.Api

dotnet run --project src/Kese.Api
```

Anahtar yoksa ya da 32 bayttan kısaysa uygulama açılmaz ve sebebini yazar. Geliştirme dışındaki ortamlarda anahtar `Jwt__SigningKey` ortam değişkeniyle verilir.

Swagger arayüzü: http://localhost:5192/swagger — önce `register` ve `login`, sonra dönen `accessToken`'ı **Authorize** düğmesine yapıştırın.
Veritabanı (`kese.db`) geliştirme ortamında ilk açılışta kendiliğinden oluşur. Kullanıcılardan önce (4. adımdan önce) oluşturulmuş bir yerel `kese.db` varsa silin: o sürümdeki cüzdanların sahibi olmadığı için yeni şemaya taşınamazlar.

## Testler

```bash
dotnet test
```

Üç katman, her biri bir alttakinin göremediğini sınar:

| Proje | Ne sınar |
|---|---|
| `Kese.UnitTests` | Domain kuralları (tutar, bakiye, para birimi), token üretimi ve şifre hash'leme; veritabanı yok |
| `Kese.IntegrationTests` | Servisler gerçek bir SQLite veritabanıyla: transaction, idempotency, eşzamanlı yazma, sahiplik |
| `Kese.ApiTests` | Uygulamanın tamamı HTTP üzerinden: yönlendirme, JWT doğrulaması, model doğrulama, hata kodları, başlıklar, JSON biçimi |

API testleri uygulamayı `WebApplicationFactory` ile bellekte, production'daki `Program.cs`'le başlatır; her test sınıfı geçici bir SQLite dosyası ve yalnız testlere ait bir imza anahtarı kullanır. Bu yüzden CI'da hiçbir gizli bilgi gerekmez ve geliştiricinin `kese.db`'sine dokunulmaz.

Testlerin hatayı gerçekten yakaladığı, uygulama bilerek bozularak denendi. Örnekler: varsayılan "token zorunlu" kuralı kaldırılınca, başkasının cüzdanından para çıkışına izin verilince, `Version` kontrolü kapatılınca (100 TL'lik cüzdandan aynı anda gönderilen 30'ar TL'lik 10 transferin onu da başarılı oluyor) ya da imzasız token kabul edilince ilgili testler kırmızıya döner.

## Uç noktalar

`register` ve `login` dışındaki her uç nokta `Authorization: Bearer <token>` başlığı ister.

| Metot | Yol | Açıklama |
|---|---|---|
| POST | `/api/auth/register` | Kayıt (`email`, `password`: en az 8 karakter) |
| POST | `/api/auth/login` | Giriş; `accessToken` (60 dakika geçerli) döner |
| GET | `/api/auth/me` | Giriş yapmış kullanıcı |
| POST | `/api/wallets` | Cüzdan aç (`ownerName`, `currency`: TRY, USD, EUR) |
| GET | `/api/wallets` | Kendi cüzdanlarını listele |
| GET | `/api/wallets/{id}` | Tek cüzdan |
| POST | `/api/wallets/{id}/deposit` | Para yükle (`amount`) |
| POST | `/api/wallets/{id}/withdraw` | Para çek (`amount`); bakiye yetmezse 400 |
| GET | `/api/wallets/{id}/transactions?page=1&pageSize=20` | İşlem geçmişi, en yeniden eskiye |
| POST | `/api/transfers` | Kendi cüzdanından herhangi bir cüzdana transfer (`fromWalletId`, `toWalletId`, `amount`); `Idempotency-Key` başlığı zorunlu |
| GET | `/api/transfers/{id}` | Gönderdiğin ya da aldığın bir transfer |

## İş kuralları

- Tutar sıfırdan büyük olmalı ve en fazla 2 ondalık basamak taşıyabilir (`10.005` reddedilir).
- Bakiye hiçbir zaman eksiye düşmez; başarısız bir işlem bakiyeye de geçmişe de dokunmaz.
- Her bakiye değişikliği bir işlem kaydı üretir ve ikisi aynı veritabanı transaction'ında yazılır.
- Her işlem kaydı, işlemden sonraki bakiyeyi (`balanceAfter`) taşır; geçmiş bakiyenin nasıl oluştuğunu açıklar.
- Transfer yalnız aynı para birimindeki iki farklı cüzdan arasında yapılır; para yalnız kendi cüzdanından çıkar, herhangi bir cüzdana gidebilir.

## Transfer: transaction, idempotency, eşzamanlılık

**Tek transaction.** Bir transfer dört şey yazar: iki bakiye, iki işlem kaydı (`TransferOut` / `TransferIn`) ve transfer kaydı. Hepsi tek `SaveChanges` çağrısında, yani tek veritabanı transaction'ında yazılır; ya hepsi kaydedilir ya hiçbiri.

**Idempotency.** Ağ koptuğunda istemci isteği tekrar gönderebilir. Para iki kez gitmesin diye her transfer bir `Idempotency-Key` başlığı taşır:

- Yeni transfer için yeni bir anahtar (ör. GUID), tekrar denemede aynı anahtar gönderilir.
- Aynı anahtar aynı istekle tekrar gelirse ilk sonuç döner, para yeniden hareket etmez; cevapta `Idempotent-Replayed: true` başlığı olur.
- Aynı anahtar farklı bir istekle gelirse 422 döner.
- Asıl güvence veritabanındaki benzersiz indekstir: iki istek aynı anda kontrolü geçse bile ikincisi kaydedilemez.
- Yalnız başarılı transferler hatırlanır; bakiye yetmediği için reddedilen bir anahtar, bakiye yüklendikten sonra tekrar kullanılabilir.

**Eşzamanlılık.** İki istek aynı cüzdanın bakiyesini aynı anda okuyup değiştirmeye çalışırsa (ör. 100 TL'den aynı anda iki kez 80 TL çekmek) ikisi de başarılı olamaz. Her cüzdanın bir `Version` sütunu var ve güncelleme `WHERE Version = <okunan>` ile yapılır (optimistic concurrency). Geç kalan istek hiçbir şey kaydetmeden 409 alır ve güvenle tekrar denenebilir; transferde aynı `Idempotency-Key` ile.

## Kimlik doğrulama ve yetki

- **Kayıt ve giriş:** Şifre hiçbir yerde düz metin olarak durmaz; her şifre için rastgele tuz (salt) kullanan, bilerek yavaş bir hash (PBKDF2) saklanır. Hazır, denenmiş bir hasher kullanıldı; kriptografi elle yazılmadı.
- **Yanlış e-posta ile yanlış şifre aynı cevabı alır** (401, aynı mesaj). Kullanıcı yoksa da sahte bir hash ile aynı kontrol yapılır, böylece cevap süresinden de hangi e-postaların kayıtlı olduğu anlaşılmaz.
- **Token:** Giriş 60 dakika geçerli, imzalı bir JWT döner. İçinde kullanıcının kimliği (`sub`) var; API her istekte imzayı, süreyi, issuer ve audience'ı kontrol eder. İmzasız token'lar (`alg: none`) reddedilir, imzalı olanlarda yalnız HMAC-SHA256 kabul edilir. Bunlar iki ayrı ayardır (`RequireSignedTokens`, `ValidAlgorithms`) ve testlerle ayrı ayrı sınanır.
- **Varsayılan olarak kapalı:** Her uç nokta token ister; açık olanlar (`register`, `login`) tek tek `[AllowAnonymous]` ile işaretlenir. Yeni bir uç nokta yanlışlıkla açık kalamaz.
- **Başkasının cüzdanı 404 döner, 403 değil:** 403 "böyle bir cüzdan var ama senin değil" demek olurdu.
- **Idempotency key'ler kullanıcı başına:** İki farklı kullanıcının aynı anahtarı göndermesi birbirini etkilemez.
- **İmza anahtarı repoda yok:** geliştirmede user-secrets, diğer ortamlarda ortam değişkeni.

Bilerek kapsam dışında bırakılanlar: refresh token, token iptali (logout), giriş denemelerine hız sınırı (rate limiting).

## Hata kodları

| Kod | Ne zaman |
|---|---|
| 400 | Geçersiz istek ya da iş kuralı ihlali (eksik alan, geçersiz tutar, yetersiz bakiye, farklı para birimi) |
| 401 | Token yok, geçersiz ya da süresi dolmuş; ya da giriş bilgileri yanlış |
| 404 | Cüzdan ya da transfer bulunamadı (ya da başka bir kullanıcıya ait) |
| 409 | E-posta zaten kayıtlı; ya da aynı cüzdan / aynı anahtar başka bir istekle aynı anda değişti (hiçbir şey kaydedilmedi, tekrar denenebilir) |
| 422 | `Idempotency-Key` daha önce farklı bir transfer için kullanılmış |

## Yol haritası

- [x] Cüzdan açma ve listeleme, katmanlı yapı, Swagger
- [x] Para yükleme ve çekme, işlem geçmişi, unit testler
- [x] Cüzdanlar arası transfer: transaction, idempotency key, eşzamanlı istekler
- [x] JWT ile kimlik doğrulama: herkes yalnız kendi cüzdanını görür
- [x] Uçtan uca API testleri (`WebApplicationFactory`) ve GitHub Actions ile CI
