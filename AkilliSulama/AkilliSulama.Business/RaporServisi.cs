using System.Globalization;
using AkilliSulama.Data;
using AkilliSulama.Entities;
using Microsoft.EntityFrameworkCore;

namespace AkilliSulama.Business;

// Grafik için günlük su miktarları
public record GunlukSu(DateTime Gun, decimal Planlanan, decimal Gerceklesen);

// Tablo için bitki bazında özet
public record BitkiOzeti(string BitkiAd, string ParselAd, int SulamaSayisi, int AtlananSayisi,
                         decimal ToplamSu, decimal Tasarruf);

// Rapor sayfasının bütün verisi
public record RaporOzeti(
    int GunSayisi, DateTime Baslangic, DateTime Bitis,
    decimal ToplamSu, decimal PlanlananSu, decimal Tasarruf, decimal TasarrufYuzde,
    int SulamaSayisi, int GubrelemeSayisi, int AtlananSayisi,
    int PlanlananIsSayisi, int KayitliIsSayisi, int EksikKayitSayisi, decimal UyumYuzde,
    List<GunlukSu> Gunluk, List<BitkiOzeti> Bitkiler, List<SulamaKaydi> Kayitlar, string OzetMetni);

public class RaporServisi
{
    private static readonly string[] GecerliTurler = { "Sulama", "Gübreleme", "Atlandı" };
    private readonly KayitRepository _repo;

    public RaporServisi(KayitRepository repo) => _repo = repo;

    // ===== GEÇMİŞ KAYIT: takvimdeki bir işi "yapıldı" veya "atlandı" olarak kaydeder =====
    public async Task<IslemSonucu> KaydetAsync(int kullaniciId, int planId, DateTime tarih, string tur, decimal? gerceklesen)
    {
        if (!GecerliTurler.Contains(tur))
            return IslemSonucu.Hata("Geçersiz kayıt türü.");

        // SAHİPLİK
        var plan = await _repo.KullanicininPlaniAsync(planId, kullaniciId);
        if (plan is null) return IslemSonucu.Hata("Plan bulunamadı veya size ait değil.");

        // KURAL: Gelecekteki bir iş "yapıldı" olarak kaydedilemez
        if (tarih.Date > DateTime.Today)
            return IslemSonucu.Hata("Gelecekteki bir iş kaydedilemez.");
        if (tarih.Date < plan.BaslangicTarihi.Date)
            return IslemSonucu.Hata("Plan başlangıcından önceki bir gün kaydedilemez.");

        decimal planlanan = tur == "Gübreleme" ? (plan.GubreMiktariGram ?? 0) : plan.SuMiktari;
        decimal miktar = tur == "Atlandı" ? 0 : (gerceklesen ?? planlanan);

        // DOĞRULAMA: Yanlış veri raporu bozar (negatif veya planın 3 katından fazla olamaz)
        if (miktar < 0 || miktar > planlanan * 3)
            return IslemSonucu.Hata($"Miktar 0 ile {planlanan * 3:0.#} arasında olmalı.");

        // KURAL: Aynı gün aynı iş iki kez sayılmaz; aynı gün hem "sulandı" hem "atlandı" olamaz
        var gunKayitlari = await _repo.GunKayitlariAsync(planId, tarih);
        bool cakisma = tur == "Gübreleme"
            ? gunKayitlari.Any(k => k.Tur == "Gübreleme")
            : gunKayitlari.Any(k => k.Tur is "Sulama" or "Atlandı");
        if (cakisma) return IslemSonucu.Hata("Bu iş o gün için zaten kaydedilmiş.");

        _repo.Ekle(new SulamaKaydi
        {
            SulamaPlaniId = planId,
            Tarih = tarih.Date,
            Tur = tur,
            PlanlananMiktar = planlanan,
            GerceklesenMiktar = miktar,
            Not = tur == "Atlandı" ? "Yağış nedeniyle atlandı" : null,
            KayitZamani = DateTime.Now
        });

        try { await _repo.KaydetAsync(); }
        catch (DbUpdateException) { return IslemSonucu.Hata("Bu iş o gün için zaten kaydedilmiş."); }

        return IslemSonucu.Tamam(tur == "Atlandı"
            ? $"{plan.Bitki.Ad}: sulama yağış nedeniyle atlandı, {planlanan:0.#} L su tasarruf edildi."
            : $"{plan.Bitki.Ad}: {tur.ToLower()} kaydedildi ({miktar:0.#} {(tur == "Gübreleme" ? "g" : "L")}).");
    }

    // ===== RAPOR: seçilen dönemin özeti, tasarruf, grafik verisi ve eksik kayıt kontrolü =====
    public async Task<RaporOzeti> RaporAsync(int kullaniciId, int gunSayisi)
    {
        var bitis = DateTime.Today;
        var bas = bitis.AddDays(-(gunSayisi - 1));
        var kayitlar = await _repo.KullanicininKayitlariAsync(kullaniciId, bas, bitis);

        // Su metrikleri (gübre gram olduğu için suya katılmaz)
        var suKayitlari = kayitlar.Where(k => k.Tur is "Sulama" or "Atlandı").ToList();
        decimal planlananSu = suKayitlari.Sum(k => k.PlanlananMiktar);
        decimal toplamSu = suKayitlari.Sum(k => k.GerceklesenMiktar);
        decimal tasarruf = planlananSu - toplamSu;
        decimal tasarrufYuzde = planlananSu > 0 ? Math.Round(tasarruf / planlananSu * 100, 1) : 0;

        int sulama = kayitlar.Count(k => k.Tur == "Sulama");
        int gubre = kayitlar.Count(k => k.Tur == "Gübreleme");
        int atlanan = kayitlar.Count(k => k.Tur == "Atlandı");

        // EKSİK VERİ KONTROLÜ: planlanan işlerden kaç tanesi hiç kaydedilmemiş?
        var planlar = await _repo.KullanicininAktifPlanlariAsync(kullaniciId);
        var beklenen = planlar
            .SelectMany(p => PlanHesaplayici.TakvimUret(p, p.Bitki.Ad, p.Bitki.Parsel.Ad, bas, bitis))
            .ToList();
        int kayitli = beklenen.Count(o => kayitlar.Any(k =>
            k.SulamaPlaniId == o.PlanId && k.Tarih == o.Tarih.Date &&
            (o.Tur == "Gübreleme" ? k.Tur == "Gübreleme" : k.Tur is "Sulama" or "Atlandı")));
        int eksik = beklenen.Count - kayitli;
        decimal uyum = beklenen.Count > 0 ? Math.Round((decimal)kayitli / beklenen.Count * 100, 1) : 100;

        // Grafik: her gün için planlanan ve gerçekleşen su (kayıt olmayan gün = 0)
        var gunluk = Enumerable.Range(0, gunSayisi)
            .Select(i => bas.AddDays(i))
            .Select(g => new GunlukSu(g,
                suKayitlari.Where(k => k.Tarih == g).Sum(k => k.PlanlananMiktar),
                suKayitlari.Where(k => k.Tarih == g).Sum(k => k.GerceklesenMiktar)))
            .ToList();

        // Bitki bazında özet
        var bitkiler = suKayitlari
            .GroupBy(k => new { Bitki = k.SulamaPlani.Bitki.Ad, Parsel = k.SulamaPlani.Bitki.Parsel.Ad })
            .Select(g => new BitkiOzeti(g.Key.Bitki, g.Key.Parsel,
                g.Count(k => k.Tur == "Sulama"),
                g.Count(k => k.Tur == "Atlandı"),
                g.Sum(k => k.GerceklesenMiktar),
                g.Sum(k => k.PlanlananMiktar - k.GerceklesenMiktar)))
            .OrderByDescending(b => b.ToplamSu)
            .ToList();

        // Dönemsel özet metni
        var tr = new CultureInfo("tr-TR");
        string ozet = kayitlar.Count == 0
            ? $"Son {gunSayisi} günde hiç kayıt yok."
            : $"Son {gunSayisi} günde {sulama} sulama ile toplam {toplamSu.ToString("0.#", tr)} L su kullanıldı. " +
              $"Yağış nedeniyle {atlanan} sulama atlandı. Plana göre {tasarruf.ToString("0.#", tr)} L " +
              $"(%{tasarrufYuzde.ToString("0.#", tr)}) su tasarruf edildi.";
        if (eksik > 0)
            ozet += $" Dikkat: planlanan {beklenen.Count} işin {eksik} tanesi kaydedilmemiş, gerçek kullanım daha yüksek olabilir.";

        return new RaporOzeti(gunSayisi, bas, bitis, toplamSu, planlananSu, tasarruf, tasarrufYuzde,
            sulama, gubre, atlanan, beklenen.Count, kayitli, eksik, uyum, gunluk, bitkiler, kayitlar, ozet);
    }

    // ===== DEMO: son 30 günün örnek (sentetik) geçmişini oluşturur — sadece Yönetici =====
    public async Task<int> OrnekGecmisOlusturAsync(int kullaniciId, int gunSayisi = 30)
    {
        var planlar = await _repo.KullanicininAktifPlanlariAsync(kullaniciId);
        var bitis = DateTime.Today.AddDays(-1);
        var bas = DateTime.Today.AddDays(-gunSayisi);
        var mevcut = await _repo.KullanicininKayitlariAsync(kullaniciId, bas, bitis);
        int eklenen = 0;

        foreach (var p in planlar)
        {
            var rastgele = new Random(p.SulamaPlaniId);   // aynı plan için hep aynı örnek veri
            foreach (var o in PlanHesaplayici.TakvimUret(p, p.Bitki.Ad, p.Bitki.Parsel.Ad, bas, bitis))
            {
                double zar = rastgele.NextDouble();
                if (zar < 0.08) continue;                // %8 kayıt eksik bırakılır (gerçekçi olsun)

                string tur = o.Tur == "Gübreleme" ? "Gübreleme" : (zar < 0.23 ? "Atlandı" : "Sulama");
                if (mevcut.Any(k => k.SulamaPlaniId == p.SulamaPlaniId && k.Tarih == o.Tarih.Date &&
                                    (tur == "Gübreleme" ? k.Tur == "Gübreleme" : k.Tur != "Gübreleme")))
                    continue;

                decimal planlanan = tur == "Gübreleme" ? (p.GubreMiktariGram ?? 0) : p.SuMiktari;
                decimal gercek = tur == "Atlandı" ? 0
                    : Math.Round(planlanan * (decimal)(0.85 + rastgele.NextDouble() * 0.2), 1);

                _repo.Ekle(new SulamaKaydi
                {
                    SulamaPlaniId = p.SulamaPlaniId,
                    Tarih = o.Tarih.Date,
                    Tur = tur,
                    PlanlananMiktar = planlanan,
                    GerceklesenMiktar = gercek,
                    Not = "Örnek (sentetik) veri",
                    KayitZamani = DateTime.Now
                });
                eklenen++;
            }
        }
        if (eklenen > 0) await _repo.KaydetAsync();
        return eklenen;
    }
}