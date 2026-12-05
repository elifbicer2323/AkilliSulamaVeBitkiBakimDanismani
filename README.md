# 🌱 Akıllı Sulama ve Bitki Bakım Danışmanı

Kullanıcı parsellerini ve bitkilerini kaydeder; sistem **toprak türü, mevsim ve hava durumuna** göre
sulama ve gübreleme planı çıkarır, takvime koyar, zamanı gelince **uyarır** ve **su tasarrufunu raporlar**.

> Bingöl Üniversitesi · Bilgisayar Programcılığı · Bilgisayar Uygulamaları I dönem projesi
> Geliştiren: **Elif Biçer** (251161013)

## Özellikler
- 🔐 Kayıt / giriş, roller (Çiftçi, Yönetici), 5 hatalı girişte 15 dk kilit
- 🗺️ Parsel ve bitki yönetimi (her kullanıcı yalnızca kendi verisini görür)
- 💧 Kural tabanlı sulama ve gübreleme planı (toprak + mevsim)
- 🌦️ Hava durumu entegrasyonu: yağışta sulamayı erteleme, sıcakta suyu artırma
- 🤖 Yapay zekâ (Google Gemini) ile kişisel bakım önerisi + çıktı doğrulama + kural tabanlı yedek
- 🔔 Uyarı ve hatırlatma modülü (arka plan zamanlayıcısı, bildirim tercihleri)
- 📊 Geçmiş ve bakım raporu (su tasarrufu, grafik, dönemsel özet, CSV dışa aktarma)
- 🧪 23 otomatik test (birim + entegrasyon)

## Kullanılan teknolojiler
C# · ASP.NET Core MVC (.NET 10) · Entity Framework Core 10 · SQL Server · Bootstrap · Chart.js · xUnit

## Proje yapısı
```
AkilliSulama/
├── AkilliSulama.Entities   → Tablo sınıfları (Kullanici, Parsel, Bitki, SulamaPlani, Uyari, ...)
├── AkilliSulama.Data       → DbContext, migration'lar, repository'ler
├── AkilliSulama.Business   → İş kuralları, plan hesabı, hava/AI servisleri, rapor
├── AkilliSulama.Web        → Controller'lar, sayfalar (View), Program.cs
└── AkilliSulama.Tests      → Birim ve entegrasyon testleri
```
Bağımlılık yönü: **Web → Business → Data → Entities**

## Kurulum

### 1. Gereksinimler
- Windows 10/11
- [Visual Studio 2026](https://visualstudio.microsoft.com/) (ASP.NET ve web geliştirme iş yükü) veya .NET 10 SDK
- SQL Server Express (veya LocalDB)
- Git

### 2. Projeyi indir
```
git clone https://github.com/elifbicer2323/AkilliSulamaVeBitkiBakimDanismani.git
```
`AkilliSulama/AkilliSulama.slnx` dosyasını Visual Studio ile aç.

### 3. Veritabanı bağlantısı
`AkilliSulama.Web/appsettings.json` içindeki `ConnectionStrings:AkilliSulamaDb` değerini kendi SQL Server adına göre düzenle:
```json
"AkilliSulamaDb": "Server=.\\SQLEXPRESS;Database=AkilliSulamaDb;Trusted_Connection=True;TrustServerCertificate=True"
```

### 4. API anahtarları (isteğe bağlı)
Anahtarlar **depoda yoktur**. Geliştirme ortamında **User Secrets** ile verilir
(AkilliSulama.Web'e sağ tık → *Manage User Secrets*):
```json
{
  "HavaDurumu": { "ApiKey": "OPENWEATHER_ANAHTARIN" },
  "YapayZeka":  { "ApiKey": "GEMINI_ANAHTARIN" }
}
```
- OpenWeatherMap anahtarı: https://openweathermap.org → *My API keys*
- Gemini anahtarı: https://aistudio.google.com/apikey

Anahtarlar verilmezse uygulama yine çalışır: hava durumu kullanılmaz, AI önerisi yerine kural tabanlı öneri gösterilir.

### 5. Veritabanını oluştur
Visual Studio → *Tools → NuGet Package Manager → Package Manager Console*:
```
Update-Database -Project AkilliSulama.Data -StartupProject AkilliSulama.Web
```
Bu komut tabloları ve örnek (sentetik) verileri oluşturur.

### 6. Çalıştır
**AkilliSulama.Web**'i başlangıç projesi yap ve **F5** (veya ▶ https).

### Demo hesapları (sentetik)
| E-posta | Şifre | Rol |
|---|---|---|
| test@ornek.com | Test123! | Yönetici |
| deneme@ornek.com | Deneme123! | Çiftçi |

## Testleri çalıştırma
Visual Studio → *Test → Test Explorer → Run All Tests* veya:
```
dotnet test AkilliSulama/AkilliSulama.Tests
```

## Ortam değişkenleri (dağıtım)
Yayın ortamında (exe / sunucu) User Secrets çalışmaz; aynı ayarlar ortam değişkeniyle verilir
(`:` yerine `__` kullanılır):

| Değişken | Açıklama |
|---|---|
| `ConnectionStrings__AkilliSulamaDb` | Veritabanı bağlantı cümlesi |
| `HavaDurumu__ApiKey` | OpenWeatherMap anahtarı |
| `YapayZeka__ApiKey` | Google Gemini anahtarı |

Örnek (PowerShell, exe'yi çalıştırmadan önce):
```
$env:HavaDurumu__ApiKey="..."
$env:YapayZeka__ApiKey="..."
.\AkilliSulama.Web.exe
```

## Güvenlik ve KVKK
Şifreler PBKDF2-SHA256 + salt ile saklanır · sahiplik kontrolü · CSRF koruması · HttpOnly/Secure çerez ·
API anahtarları depoda değil · örnek veriler sentetiktir. Ayrıntı: `GUVENLIK_NOTU.md`, uygulamada *Gizlilik (KVKK)* sayfası.

## Belgeler
- `TEKNIK_DOKUMANTASYON.md` – mimari, modüller, veri modeli, dış API'ler
- `TEST_RAPORU.md` – test sonuçları ve düzeltilen hatalar
- `AI_KULLANIM_GUNLUGU.md` – yapay zekâ kullanım günlüğü

## Bilinen sınırlamalar
- Hava tahmini en fazla 5 gün ileriyi kapsar.
- Arka plan uyarı zamanlayıcısı yalnızca uygulama açıkken çalışır.