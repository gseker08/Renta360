# Renta360

Rent a car işletmeleri için kiralama, sözleşme, teslim/iade ve ödeme takip sistemi.
Ana vaat: **"Teslimden iadeye her şey kanıtlı"** — fotoğraflı teslim, imza, iadede hasar karşılaştırma ve PDF sözleşme.

## Yapı

| Proje | Açıklama |
|---|---|
| `src/Renta360.Contracts` | Enum ve DTO'lar (API ile mobil uygulama ortak kullanır) |
| `src/Renta360.Core` | EF Core veri modeli, iş kuralları (fiyat, müsaitlik, teslim/iade, risk skoru) |
| `src/Renta360.Api` | ASP.NET Core Web API (JWT, fotoğraf/imza yükleme, PDF sözleşme, Swagger) |
| `src/Renta360.Mobile` | .NET MAUI uygulaması (Android / iOS) — ofis ve saha personeli için |
| `tests/Renta360.Tests` | xUnit birim ve entegrasyon testleri |

Tüm projeler **.NET 10 (LTS)** hedefler.

## API'yi çalıştırma

```bash
dotnet run --project src/Renta360.Api   # http://localhost:5259 , Swagger: /swagger
dotnet test tests/Renta360.Tests
```

Geliştirme ortamında SQLite (`renta360.db`) otomatik oluşur ve örnek verilerle doldurulur.
Geliştirme kullanıcıları (şifre `Renta360!`):

| E-posta | Rol |
|---|---|
| admin@renta360.local | Yönetici |
| ofis@renta360.local | Ofis (kiralama oluşturur, düzenler) |
| saha@renta360.local | Saha (teslim, iade, fotoğraf, tahsilat) |

### Veritabanı değişiklikleri (migration)

API açılırken bekleyen migration'ları kendisi uygular. Migration'dan önce oluşmuş veritabanları da
veri kaybı olmadan yükseltilir. Modeli değiştirdiğinizde iki sağlayıcı için de migration ekleyin:

```bash
dotnet tool install -g dotnet-ef
cd src/Renta360.Core
dotnet ef migrations add <Ad> -c AppDbContext -o Data/Migrations/Sqlite
dotnet ef migrations add <Ad> -c SqlServerAppDbContext -o Data/Migrations/SqlServer
```

### Kullanıcılar

Yönetici, `/api/users` uçlarıyla kullanıcı ekler, rolünü değiştirir, pasife alır ve şifresini sıfırlar.
Herkes kendi şifresini `/api/auth/change-password` ile değiştirir. Pasife alma, rol ve şifre değişikliği
kullanıcının açık oturumlarını kapatır.

### Üretim ayarları

`appsettings.json` yerine ortam değişkeni veya gizli ayar kullanın:

- `Jwt__SigningKey` — en az 32 karakter rastgele anahtar (zorunlu)
- `InitialAdmin__Email`, `InitialAdmin__Password` — ilk yönetici hesabı
- `DatabaseProvider=SqlServer` ve `ConnectionStrings__SqlServer` — SQL Server kullanmak için
- `Storage__Root` — fotoğraf/imza dosyalarının saklanacağı klasör
- `Company__*` — sözleşme PDF'inde görünen firma bilgileri

PDF için QuestPDF Community lisansı kullanılır (yıllık cirosu 1M USD altındaki firmalar için ücretsiz).

## Mobil uygulamayı çalıştırma

1. .NET 10 SDK, Visual Studio 2026 (veya 2022 17.14+) ve **.NET MAUI** iş yükünü kurun.
2. `Renta360.sln`'i açın, önce `Renta360.Api`'yi çalıştırın.
3. `Renta360.Mobile`'ı başlangıç projesi yapıp Android emülatöründe çalıştırın.
4. Uygulama varsayılan olarak `http://10.0.2.2:5259` adresine bağlanır (emülatörden bilgisayardaki API).
   Bağlantı zaman aşımına düşerse (Windows güvenlik duvarı vb.) `adb reverse tcp:5259 tcp:5259` çalıştırıp
   **Ayarlar → Sunucu adresi** alanını `http://localhost:5259` yapın.
5. Gerçek telefonda denemek için telefon ve bilgisayar aynı ağda olmalı. API'yi
   `dotnet run --project src/Renta360.Api --launch-profile "lan (telefon testi)"` ile başlatın,
   Windows güvenlik duvarında 5259 portuna izin verin ve **Sunucu adresi** alanına `http://<bilgisayarın IP'si>:5259` yazın.
   Şifresiz HTTP yalnızca **Debug** derlemede açıktır; Release derleme HTTPS adres ister.

> Not: MAUI iş yükü olmayan bir makinede `dotnet build Renta360.sln` mobil projede hata verir;
> o durumda API ve testleri proje yoluyla derleyin.

### Ekranlar

- **Bugün:** teslim edilecek / iade alınacak / gecikenler, belge süresi yaklaşan araçlar
- **Kiralamalar:** durum sekmeleri, detay, ödeme/depozito, sözleşme PDF paylaşımı, WhatsApp
- **Yeni kiralama:** müşteri → tarih ve müsait araç → fiyat; "Rezerve et" veya "Şimdi teslim et"
- **Teslim sihirbazı:** kimlik/ehliyet kontrolü → 9 açı fotoğraf (+ mevcut hasarlar) → km/yakıt → müşteri imzası
- **İade:** teslim ve iade fotoğrafları yan yana, yeni hasar işaretleme, km/yakıt, ek ücretler
- **Araçlar / Müşteriler:** liste, detay, düzenleme, bakım kayıtları, müşteri risk skoru
- **Ayarlar:** şifre değiştirme, sunucu adresi; yöneticiler için kullanıcı ekleme, rol ve pasife alma

### Tasarım

- Renkler ve stiller `Resources/Styles/Styles.xaml`, kod tarafındaki karşılıkları `Controls/Palette.cs` içindedir; ikisi birlikte değişir.
- Yazı tipi Archivo (SIL OFL, `Resources/Archivo-OFL.txt`). Kalınlık `FontAttributes` ile değil, `FontFamily` ile seçilir.
- Plaka, araç çizimi, doluluk şeridi, alt menü gibi ortak parçalar `Controls/` klasöründedir.
