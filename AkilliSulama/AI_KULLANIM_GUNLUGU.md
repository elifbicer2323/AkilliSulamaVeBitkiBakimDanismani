# Yapay Zekâ Kullanım Günlüğü

Bu projede yapay zekâyı (Claude) bir öğretmen/rehber gibi kullandım: adımları anlattı, örnek kod verdi, hataları birlikte çözdük. Her kodu projeye eklerken ne işe yaradığını sordum ve anladım.

| Hafta | Ne için kullandım | Ne öğrendim / ben ne yaptım |
|---|---|---|
| 3 | Kurulum, GitHub deposu, katmanlı proje yapısı | 4 katmanı (Web, Business, Data, Entities) kendim oluşturdum ve referansları bağladım. ER diyagramını ve mimari şemayı draw.io'da çizdim. |
| 4 | Entity Framework Core, DbContext, migration | Tablolar, ilişkiler (1-N), kısıtlar (CHECK, FK) ve indeksleri öğrendim. Kısıtları SSMS'te kendim test ettim. |
| 5 | Parola hash'leme, giriş/kayıt, rol kontrolü | Parolanın neden hash'lendiğini, tuzun (salt) ne işe yaradığını öğrendim. Çiftçi/Yönetici rollerini test ettim. |
| 6 | Parsel ve bitki modülü, iş kuralları | Sahiplik kontrolünü (başkasının parselini görememe) test ettim, 404 sonucunu gördüm. |
| 7 | Sulama/gübreleme planı ve takvim | Kural tabanlı hesabı (toprak, mevsim) ve su miktarı formülünü öğrendim. Yanlış saat kuralını test ettim. |
| 8 | Entegrasyon, ana sayfa, belgeler | Modülleri ana sayfada birleştirdim, sürümü etiketledim. |

## Yapay zekâdan gelen ama düzelttiğim hatalar
- Visual Studio'da ana sayfa kodunu yanlış Index.cshtml dosyasına (Parsel klasörü) yapıştırdım, fark edip düzelttim.
- Bir kayıt satırını `return` ifadesinin altına ekledim; çalışmayacağını öğrenip yerini düzelttim.
- Migration'ı kaydetmeden çalıştırdığım için hata aldım; dosyaları kaydedip yeniden migration ekledim.

## Kurallar
- Gerçek kişi verisi kullanılmadı, tüm örnek veriler sentetiktir (KVKK).
- Anlamadığım hiçbir kodu projeye eklemedim.
- 
## Hafta 10 – Yapay Zekâ Bileşeni: Kişisel Bakım Önerisi

**Kullanılan model:** Google Gemini (`gemini-flash-lite-latest`), REST API, ücretsiz katman
**Amaç:** Bitki, toprak, mevsim, aktif plan ve hava tahmini verisine göre kişisel bakım önerisi üretmek.

**İstem (prompt) tasarımı – sistem talimatı:**
- Sadece verilen verileri kullan, veri uydurma.
- Su miktarı kural tabanlı değerin %50–150'si arasında olmalı.
- Sulama aralığı 1–7 gün, sulama saati 05:00–10:00 veya 17:00–21:00.
- Yağış bekleniyorsa dikkate al, gerekçede belirt.
- Cevabı SADECE JSON formatında ver: ozet, suLitre, kacGundeBir, sulamaSaati, gerekceler, bakimIpuclari.

**Kullanıcı mesajı (veri):** Bitki adı/türü/adedi, ekim tarihi, güneş ihtiyacı, parsel ve toprak türü,
bugünün tarihi, kural tabanlı öneri, aktif plan ve 5 günlük hava tahmini (yağış, en yüksek sıcaklık).

**Örnek çıktı (27.11.2026, Domates – Arka Bahçe):**
"Önümüzdeki günlerde yağış beklendiği için sulama planı güncellenmiştir." → 4 günde bir, 15 L, saat 08:00.
Doğrulamayı geçti (15 L, 30 L'nin %50'si; saat izinli aralıkta).

**Çıktı doğrulama ve hata yönetimi:**
- AI çıktısı körlemesine kullanılmıyor: JSON formatı, özet, su aralığı, sulama aralığı, saat ve gerekçe kodla kontrol ediliyor.
- Doğrulama geçmezse, API hata verirse veya zaman aşımı olursa kural tabanlı öneri gösteriliyor ve nedeni yazılıyor.

**Karşılaşılan sorun:** İlk denenen `gemini-4-hydrogen` modeli uzun "düşündüğü" için zaman aşımına düştü
(sistem doğru şekilde kural tabanlı yedeğe geçti). Daha hafif `gemini-flash-lite-latest` modeline geçilerek çözüldü.

**Şeffaflık/etik:** Ekranda önerinin yapay zekâ tarafından üretildiği belirtiliyor; modele gönderilen istem
ve ham cevap kullanıcıya açık. Modele sadece sentetik (test) veri gönderiliyor, kişisel veri yok (KVKK).
API anahtarı User Secrets'ta, depoda değil.