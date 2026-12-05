# Teknik Dokümantasyon – Akıllı Sulama ve Bitki Bakım Danışmanı

## 1. Mimari
Proje **katmanlı mimari** ile geliştirildi. Her katmanın tek bir görevi var; bağımlılık tek yönlü:

```
Kullanıcı (tarayıcı)
      │
AkilliSulama.Web        → Controller + View (MVC), giriş/çerez, arka plan zamanlayıcısı
      │
AkilliSulama.Business   → İş kuralları, plan hesabı, hava/AI servisleri, uyarı, rapor
      │
AkilliSulama.Data       → DbContext (EF Core), repository'ler, migration'lar
      │
AkilliSulama.Entities   → Tablo sınıfları
      │
SQL Server
```
- Servisler **Dependency Injection** ile bağlanır (`AddDataKatmani`, `AddIsKatmani`, `Program.cs`).
- Web katmanı veritabanına doğrudan erişmez; her zaman Business katmanını çağırır.

## 2. Modüller
| Modül | Hafta | Ana sınıflar | Görevi |
|---|---|---|---|
| Kimlik ve güvenlik | 5 | `KimlikServisi`, `SifreHasher`, `HesapController` | Kayıt, giriş, PBKDF2 şifre, kilitleme, roller |
| Parsel ve bitki | 6 | `ParselServisi`, `BitkiServisi` | Parsel/bitki CRUD, sahiplik, iş kuralları |
| Plan ve takvim | 7 | `PlanHesaplayici`, `PlanServisi`, `PlanController` | Kural tabanlı plan, tek aktif plan, takvim |
| Hava durumu | 9 | `HavaDurumuServisi` | 5 günlük tahmin; yağışta erteleme, sıcakta su artışı |
| Yapay zekâ | 10 | `GeminiServisi`, `BakimOnerisiServisi` | İstem, çıktı doğrulama, kural tabanlı yedek |
| Uyarı ve hatırlatma | 11 | `UyariServisi`, `UyariZamanlayici` | 10 dakikada bir uyarı üretimi, bildirim tercihleri |
| Geçmiş ve rapor | 12 | `RaporServisi`, `RaporController` | Geçmiş kayıt, su tasarrufu, grafik, CSV |
| Testler | 13 | `BirimTestleri`, `EntegrasyonTestleri` | 23 otomatik test |

## 3. Veri modeli
| Tablo | Önemli alanlar | İlişki |
|---|---|---|
| Kullanicilar | Eposta (benzersiz), SifreHash, Rol, BasarisizGirisSayisi, KilitBitisZamani | 1-N Parseller, 1-N Uyarilar, 1-1 BildirimTercihi |
| Parseller | Ad, Alan (>0), ToprakTuru, Il, Ilce, Enlem, Boylam | N-1 Kullanici, 1-N Bitkiler (Cascade) |
| BitkiTurleri | OnerilenSulamaAraligiGun, BitkiBasinaSuLitre, GubrelemeAraligiGun, BitkiBasinaGubreGram | 1-N Bitkiler (Restrict) |
| Bitkiler | Ad, Adet (>0), EkimTarihi | N-1 Parsel, N-1 BitkiTuru, 1-N SulamaPlanlari |
| SulamaPlanlari | KacGundeBir, SuMiktari, SulamaSaati, GubreAraligiGun, AktifMi | N-1 Bitki; bitki başına tek aktif plan |
| Uyarilar | Tur, Mesaj, OlayZamani, OkunduMu | N-1 Plan (Cascade), N-1 Kullanici; (Plan, Tur, OlayZamani) benzersiz |
| BildirimTercihleri | SulamaHatirlatma, GubreHatirlatma, YagisUyarisi, KacSaatOnce (1–24) | 1-1 Kullanici |
| SulamaKayitlari | Tarih, Tur, PlanlananMiktar, GerceklesenMiktar | N-1 Plan; (Plan, Tarih, Tur) benzersiz |

Migration'lar: IlkKurulum → KimlikDogrulama → ParselBitkiModulu → GubrelemePlani2 → UyariModulu → GecmisKayit

## 4. Önemli iş kuralları
- Ekim tarihi gelecekte olamaz; m² başına en fazla 10 bitki.
- Plan: toprak (kumlu ×1,2 / killi ×0,9 / saksı ×1,1) ve mevsim (yaz ×1,3 / kış ×0,7) katsayıları; aralık 1–7 gün.
- Sulama saati yalnızca 05:00–10:00 veya 17:00–21:00.
- Yeni plan kurulunca eski plan aynı işlemde (tek SaveChanges) pasif olur.
- Sulama günü ≥ 5 mm yağış → ertelenir; ≥ 32 °C → su %20 artar.
- Aynı uyarı ve aynı geçmiş kaydı iki kez oluşamaz (kod + benzersiz indeks).
- Her sorgu giriş yapan kullanıcıya göre filtrelenir; başkasının verisi "bulunamadı" (404) döner.

## 5. Dış API'ler
| API | Kullanım | Anahtar | Hata durumunda |
|---|---|---|---|
| OpenWeatherMap `GET /data/2.5/forecast` | Parsel konumuna göre 5 günlük, 3 saatlik tahmin | `HavaDurumu:ApiKey` (adres parametresi `appid`) | 5 sn zaman aşımı; plan değişmeden gösterilir, uyarı mesajı çıkar |
| Google Gemini `POST /v1beta/models/{model}:generateContent` | Bakım önerisi (JSON çıktı, temperature 0,2) | `YapayZeka:ApiKey` (başlık `x-goog-api-key`) | 45 sn zaman aşımı; çıktı doğrulanır, geçmezse kural tabanlı öneri |

Anahtarlar kaynak kodda değil; geliştirmede **User Secrets**, yayında **ortam değişkeni** ile verilir.

## 6. Sayfalar (URL'ler)
| Adres | Açıklama | Yetki |
|---|---|---|
| `/` | Ana sayfa, bugünkü işler | Herkes |
| `/Hesap/Giris`, `/Hesap/Kayit` | Giriş ve kayıt | Herkes |
| `/Parsel` | Parsellerim, parsel detay, bitki ekleme | Giriş yapmış |
| `/Plan/Bitki/{id}` | Bitkinin planı, öneri, 14 günlük takvim | Giriş yapmış (sahibi) |
| `/Plan/YapayZekaOnerisi/{id}` | Yapay zekâ bakım önerisi | Giriş yapmış (sahibi) |
| `/Plan/Takvim` | 7 günlük takvim, "Yapıldı" kaydı | Giriş yapmış |
| `/Uyari`, `/Uyari/Tercihler` | Uyarılar ve bildirim tercihleri | Giriş yapmış |
| `/Rapor`, `/Rapor/Csv` | Geçmiş ve bakım raporu, CSV | Giriş yapmış |
| `/Yonetim` | Yönetim sayfası | Yalnızca Yönetici |
| `/Home/Privacy` | Gizlilik ve KVKK | Herkes |