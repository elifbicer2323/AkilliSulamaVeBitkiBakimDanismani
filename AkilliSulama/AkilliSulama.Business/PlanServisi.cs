using System.Globalization;
using AkilliSulama.Data;
using AkilliSulama.Entities;

namespace AkilliSulama.Business;

// Bitki planı sayfası için gereken her şey (+ hava durumu mesajı)
public record PlanOnizleme(Bitki Bitki, SulamaPlani? MevcutPlan, PlanOnerisi Oneri, List<TakvimOlayi> Takvim, string? HavaMesaji = null);

public class PlanServisi
{
    private readonly BitkiRepository _bitkiRepo;
    private readonly PlanRepository _planRepo;
    private readonly IHavaDurumuServisi _hava;
    private readonly HavaDurumuAyarlari _havaAyar;

    // Takvim sayfasında gösterilecek hava durumu mesajı (örn. "alınamadı")
    public string? SonHavaMesaji { get; private set; }

    public PlanServisi(BitkiRepository bitkiRepo, PlanRepository planRepo,
                       IHavaDurumuServisi hava, HavaDurumuAyarlari havaAyar)
    {
        _bitkiRepo = bitkiRepo;
        _planRepo = planRepo;
        _hava = hava;
        _havaAyar = havaAyar;
    }

    public async Task<PlanOnizleme?> BitkiPlaniAsync(int bitkiId, int kullaniciId)
    {
        // SAHİPLİK: Bitki bu kullanıcıya ait değilse null
        var bitki = await _bitkiRepo.KullanicininBitkisiAsync(bitkiId, kullaniciId);
        if (bitki is null) return null;

        var mevcut = await _planRepo.AktifPlanAsync(bitkiId);
        var oneri = PlanHesaplayici.Hesapla(bitki.BitkiTuru, bitki.Adet, bitki.Parsel.ToprakTuru, DateTime.Today);
        var takvim = mevcut is null
            ? new List<TakvimOlayi>()
            : PlanHesaplayici.TakvimUret(mevcut, bitki.Ad, bitki.Parsel.Ad, DateTime.Today, DateTime.Today.AddDays(13));

        // HAVA DURUMU: yağış/sıcaklığa göre takvimi güncelle
        var (uyarlanmis, havaMesaji) = await HavayaGoreUyarlaAsync(takvim, bitki.Parsel);

        return new PlanOnizleme(bitki, mevcut, oneri, uyarlanmis, havaMesaji);
    }

    public async Task<IslemSonucu> PlanOlusturAsync(int bitkiId, int kullaniciId, DateTime baslangic, TimeOnly saat)
    {
        var bitki = await _bitkiRepo.KullanicininBitkisiAsync(bitkiId, kullaniciId);
        if (bitki is null) return IslemSonucu.Hata("Bitki bulunamadı veya size ait değil.");

        // İŞ KURALLARI
        if (baslangic.Date < DateTime.Today)
            return IslemSonucu.Hata("Plan başlangıcı geçmişte olamaz.");
        if (baslangic.Date < bitki.EkimTarihi.Date)
            return IslemSonucu.Hata("Plan, ekim tarihinden önce başlayamaz.");
        if (baslangic.Date > DateTime.Today.AddDays(60))
            return IslemSonucu.Hata("Plan en fazla 60 gün sonrası için kurulabilir.");

        bool sabah = saat >= new TimeOnly(5, 0) && saat <= new TimeOnly(10, 0);
        bool aksam = saat >= new TimeOnly(17, 0) && saat <= new TimeOnly(21, 0);
        if (!sabah && !aksam)
            return IslemSonucu.Hata("Sulama saati 05:00-10:00 veya 17:00-21:00 arasında olmalı (gün ortasında su buharlaşır, yapraklar yanabilir).");

        var oneri = PlanHesaplayici.Hesapla(bitki.BitkiTuru, bitki.Adet, bitki.Parsel.ToprakTuru, baslangic);

        // KURAL: Bir bitkinin tek aktif planı olur.
        // Eskiyi pasifleştir + yeniyi ekle -> TEK SaveChanges = tek işlem (transaction)
        var eski = await _planRepo.AktifPlanAsync(bitkiId);
        if (eski is not null) eski.AktifMi = false;

        _planRepo.Ekle(new SulamaPlani
        {
            BitkiId = bitkiId,
            KacGundeBir = oneri.SulamaAraligiGun,
            SuMiktari = oneri.SuMiktariLitre,
            SulamaSaati = saat,
            GubreAraligiGun = oneri.GubreAraligiGun,
            GubreMiktariGram = oneri.GubreMiktariGram,
            BaslangicTarihi = baslangic.Date,
            AktifMi = true,
            Aciklama = string.Join("\n", oneri.UygulananKurallar)
        });
        await _planRepo.KaydetAsync();

        return IslemSonucu.Tamam($"{bitki.Ad} için plan oluşturuldu: {oneri.SulamaAraligiGun} günde bir {oneri.SuMiktariLitre} L su.");
    }

    public async Task<IslemSonucu> PlaniDurdurAsync(int bitkiId, int kullaniciId)
    {
        var bitki = await _bitkiRepo.KullanicininBitkisiAsync(bitkiId, kullaniciId);
        if (bitki is null) return IslemSonucu.Hata("Bitki bulunamadı veya size ait değil.");

        var plan = await _planRepo.AktifPlanAsync(bitkiId);
        if (plan is null) return IslemSonucu.Hata("Bu bitkinin aktif planı yok.");

        plan.AktifMi = false;
        await _planRepo.KaydetAsync();
        return IslemSonucu.Tamam("Plan durduruldu.");
    }

    // Kullanıcının bütün bitkileri için önümüzdeki günlerin takvimi (hava durumuna göre güncellenmiş)
    public async Task<List<TakvimOlayi>> KullaniciTakvimiAsync(int kullaniciId, int gunSayisi = 7)
    {
        var planlar = await _planRepo.KullanicininAktifPlanlariAsync(kullaniciId);
        var bugun = DateTime.Today;
        var sonuc = new List<TakvimOlayi>();
        var mesajlar = new List<string>();

        // Her parsel için API'yi BİR KEZ çağır (gereksiz istek yok -> rate limit'e takılmayız)
        foreach (var grup in planlar.GroupBy(p => p.Bitki.ParselId))
        {
            var parsel = grup.First().Bitki.Parsel;
            var olaylar = grup
                .SelectMany(p => PlanHesaplayici.TakvimUret(p, p.Bitki.Ad, p.Bitki.Parsel.Ad, bugun, bugun.AddDays(gunSayisi - 1)))
                .ToList();

            var (uyarlanmis, mesaj) = await HavayaGoreUyarlaAsync(olaylar, parsel);
            sonuc.AddRange(uyarlanmis);
            if (mesaj is not null) mesajlar.Add(mesaj);
        }

        SonHavaMesaji = mesajlar.Count > 0 ? string.Join(" ", mesajlar.Distinct()) : null;

        return sonuc
            .OrderBy(o => o.Tarih).ThenBy(o => o.Saat).ThenBy(o => o.BitkiAd)
            .ToList();
    }

    // API'den tahmini al, takvime uygula. API başarısızsa takvim DEĞİŞMEZ (hata yönetimi)
    private async Task<(List<TakvimOlayi> Takvim, string? Mesaj)> HavayaGoreUyarlaAsync(List<TakvimOlayi> olaylar, Parsel parsel)
    {
        if (olaylar.Count == 0) return (olaylar, null);

        object? e = parsel.Enlem, b = parsel.Boylam;
        if (e is null || b is null)
            return (olaylar, $"{parsel.Ad}: konum girilmemiş, hava durumu kullanılamadı.");

        double enlem = Convert.ToDouble(e, CultureInfo.InvariantCulture);
        double boylam = Convert.ToDouble(b, CultureInfo.InvariantCulture);

        var tahmin = await _hava.TahminGetirAsync(enlem, boylam);
        if (tahmin is null)
            return (olaylar, "Hava durumu şu an alınamadı; standart (kural tabanlı) plan gösteriliyor.");

        var gunluk = tahmin.ToDictionary(h => h.Gun);
        var uyarlanmis = PlanHesaplayici.HavayaGoreUyarla(olaylar, gunluk, _havaAyar.YagisEsigiMm, _havaAyar.SicakEsigiC);
        return (uyarlanmis, null);
    }
}