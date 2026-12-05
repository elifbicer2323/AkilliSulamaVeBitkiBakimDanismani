# Test ve Hata Ayıklama Raporu (Hafta 13)

## Test sonuçları
- Test çatısı: xUnit, veritabanı için EF Core InMemory (gerçek SQL Server'a dokunmaz)
- Toplam: **23 test – 23 geçti, 0 başarısız** (yaklaşık 2 sn)

### Birim testleri (BirimTestleri.cs) – 9 test
| Test | Kontrol edilen kural |
|---|---|
| KumluToprak_DahaSikSulanir_SuYuzde20Artar | Kumlu: aralık −1 gün, su ×1,2 |
| KilliToprak_DahaSeyrekSulanir_SuYuzde10Azalir | Killi: aralık +1 gün, su ×0,9 |
| Kis_SuAzalir_GubreAraligiIkiKatinaCikar | Kış: su ×0,7, gübre aralığı ×2 |
| SulamaAraligi_SifiraDusmez_EnAz1GunOlur | Sınır: aralık en az 1 gün |
| SulamaAraligi_7GunuGecmez | Sınır: aralık en fazla 7 gün |
| Yagis5mm_SulamaErtelenir | Sınır: tam 5,0 mm → ertelenir |
| Yagis4_9mm_SulamaErtelenmez | Sınır: 4,9 mm → ertelenmez |
| SicakGun_SuYuzde20Artar | 32°C üstü → su ×1,2 |
| TahminOlmayanGun_Degismez | Tahmin yoksa plan değişmez |

### Entegrasyon testleri (EntegrasyonTestleri.cs) – 14 test
| Test | Kontrol edilen kural |
|---|---|
| YeniPlan_EskiPlaniPasifYapar_TekAktifPlanKalir | Bir bitkinin tek aktif planı olur |
| SulamaSaati_SadeceIzinliAraliktaKabulEdilir (7 durum) | 04:59 ✗, 05:00 ✓, 10:00 ✓, 10:01 ✗, 12:00 ✗, 21:00 ✓, 21:01 ✗ |
| GecmisTarihliPlan_Reddedilir | Plan geçmişte başlayamaz |
| BaskasininBitkisi_PlanKurulamaz | Sahiplik kontrolü |
| AyniIs_AyniGunIkiKezKaydedilemez | Çift kayıt engeli |
| GelecektekiIs_Kaydedilemez | Gelecek tarih kaydedilemez |
| MantiksizMiktar_Reddedilir | Miktar planın 3 katını geçemez |
| AtlananSulama_RapordaTasarrufOlarakGorunur | Uçtan uca: kayıt → rapor |

## Bulunan ve düzeltilen hatalar
| # | Hata | Nasıl ayıklandı | Çözüm |
|---|---|---|---|
| 1 | Yeni servis çalışmıyordu | Hata mesajı servisin kayıtlı olmadığını gösterdi; kayıt dosyası incelendi | `AddScoped` satırı `return services;`'ten önceye alındı |
| 2 | Migration "pending model changes" hatası | Kaydedilmemiş dosyalar fark edildi | Dosyalar kaydedilip yeni migration eklendi |
| 3 | Pkcs güvenlik uyarısı build'i durdurdu | Uyarıdaki paket adı okundu | System.Security.Cryptography.Pkcs paketi güncellendi |
| 4 | Yapay zekâ önerisi hep zaman aşımına düşüyordu | Ekranda "zaman aşımı" yazdı; API tarayıcıdan denendi, anahtar ve internet çalışıyordu, sorun modelin yavaşlığıydı | Daha hafif `gemini-flash-lite-latest` modeline geçildi |
| 5 | Rapor sayfasında kod görünüyordu | Sayfanın içeriği incelendi; controller kodu yanlış dosyaya yapıştırılmıştı | Index.cshtml'e doğru sayfa kodu konuldu |
| 6 | Test paketi yüklenemedi | Hata incelendi; komut .NET 11 için olan 11.0.0 sürümünü kuruyordu | Projeyle aynı sürüm (10.0.13) seçildi |

## Bilinen sınırlamalar
- Hava durumu tahmini en fazla 5 gün ileriyi kapsar.
- Testlerde InMemory veritabanı CHECK kısıtlarını uygulamaz; bu kurallar serviste de kontrol edildiği için testler servis kurallarını doğrular.
- Hedef %100 kapsam değil; kritik iş kuralları ve sınır durumları test edildi.