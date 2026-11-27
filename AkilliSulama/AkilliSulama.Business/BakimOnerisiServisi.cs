using System.Globalization;
using System.Text;
using System.Text.Json;
using AkilliSulama.Data;
using AkilliSulama.Entities;

namespace AkilliSulama.Business;

// Ekranda gösterilecek öneri (yapay zekâ ya da kural tabanlı yedek)
public record BakimOnerisi(
    bool YapayZekaUretti,          // true: AI üretti ve doğrulamayı geçti, false: kural tabanlı yedek
    string Ozet,
    decimal SuLitre,
    int KacGundeBir,
    string SulamaSaati,
    List<string> Gerekceler,
    List<string> BakimIpuclari,
    string? Not,                   // neden yedeğe düşüldüğü vb.
    string Istem,                  // modele gönderilen istem (şeffaflık + AI günlüğü)
    string? HamCikti);             // modelin ham cevabı

public class BakimOnerisiServisi
{
    private readonly BitkiRepository _bitkiRepo;
    private readonly PlanRepository _planRepo;
    private readonly IHavaDurumuServisi _hava;
    private readonly IYapayZekaServisi _ai;

    public BakimOnerisiServisi(BitkiRepository bitkiRepo, PlanRepository planRepo,
                               IHavaDurumuServisi hava, IYapayZekaServisi ai)
    {
        _bitkiRepo = bitkiRepo;
        _planRepo = planRepo;
        _hava = hava;
        _ai = ai;
    }

    // ===== İSTEM (PROMPT) TASARIMI: modelin uyması gereken kurallar =====
    private const string SistemTalimati = """
        Sen bir tarım ve bitki bakım danışmanısın. Sana bir bitkinin verileri verilecek.
        Kurallar:
        1. Sadece verilen verileri kullan, veri uydurma.
        2. suLitre, verilen kural tabanlı su miktarının %50'si ile %150'si arasında olmalı.
        3. kacGundeBir 1 ile 7 arasında bir tam sayı olmalı.
        4. sulamaSaati "SS:dd" formatında olmalı ve 05:00-10:00 veya 17:00-21:00 arasında olmalı.
        5. Önümüzdeki günlerde yağış bekleniyorsa bunu dikkate al ve gerekçede belirt.
        6. Türkçe, kısa ve sade yaz. En fazla 3 gerekçe ve 3 bakım ipucu ver.
        Cevabı SADECE şu JSON formatında ver, başka hiçbir şey yazma:
        {"ozet":"...","suLitre":0,"kacGundeBir":0,"sulamaSaati":"07:00","gerekceler":["..."],"bakimIpuclari":["..."]}
        """;

    public async Task<BakimOnerisi?> OneriUretAsync(int bitkiId, int kullaniciId)
    {
        // SAHİPLİK: başkasının bitkisi için öneri üretilmez
        var bitki = await _bitkiRepo.KullanicininBitkisiAsync(bitkiId, kullaniciId);
        if (bitki is null) return null;

        // ===== 1) VERİ BİRLEŞTİRME =====
        var kural = PlanHesaplayici.Hesapla(bitki.BitkiTuru, bitki.Adet, bitki.Parsel.ToprakTuru, DateTime.Today);
        var mevcut = await _planRepo.AktifPlanAsync(bitkiId);

        List<GunlukHava>? tahmin = null;
        if (bitki.Parsel.Enlem is not null && bitki.Parsel.Boylam is not null)
            tahmin = await _hava.TahminGetirAsync((double)bitki.Parsel.Enlem.Value, (double)bitki.Parsel.Boylam.Value);

        string istem = IstemOlustur(bitki, kural, mevcut, tahmin);

        // ===== 2) ÖNERİ ÜRETİMİ (LLM) =====
        string? ham = await _ai.MetinUretAsync(SistemTalimati, istem);
        if (ham is null)
            return Yedek(bitki, kural, $"Yapay zekâ kullanılamadı: {_ai.SonHata} Kural tabanlı öneri gösteriliyor.", istem, null);

        // ===== 3) ÇIKTI DOĞRULAMA =====
        var (oneri, hata) = Dogrula(ham, kural, istem);
        if (oneri is null)
            return Yedek(bitki, kural, $"Yapay zekâ çıktısı doğrulamayı geçemedi ({hata}). Kural tabanlı öneri gösteriliyor.", istem, ham);

        return oneri;
    }

    // Modelin göreceği veriler: hepsi sistemdeki gerçek kayıtlardan
    private static string IstemOlustur(Bitki b, PlanOnerisi kural, SulamaPlani? mevcut, List<GunlukHava>? tahmin)
    {
        var tr = new CultureInfo("tr-TR");
        var sb = new StringBuilder();
        sb.AppendLine($"Bitki: {b.Ad} ({b.BitkiTuru.Ad}, kategori: {b.BitkiTuru.Kategori})");
        sb.AppendLine($"Adet: {b.Adet}, ekim tarihi: {b.EkimTarihi:dd.MM.yyyy} ({(DateTime.Today - b.EkimTarihi.Date).Days} gün önce)");
        sb.AppendLine($"Güneş ihtiyacı: {b.BitkiTuru.GunesIhtiyaci}");
        sb.AppendLine($"Parsel: {b.Parsel.Ad}, toprak: {b.Parsel.ToprakTuru}, il: {b.Parsel.Il}");
        sb.AppendLine($"Bugün: {DateTime.Today.ToString("dd MMMM yyyy", tr)}");
        sb.AppendLine($"Kural tabanlı öneri: {kural.SulamaAraligiGun} günde bir, her sulamada {kural.SuMiktariLitre} L su, " +
                      $"{kural.GubreAraligiGun} günde bir {kural.GubreMiktariGram} g gübre.");
        sb.AppendLine(mevcut is null
            ? "Aktif plan: yok."
            : $"Aktif plan: {mevcut.KacGundeBir} günde bir {mevcut.SuMiktari} L, saat {mevcut.SulamaSaati:HH\\:mm}.");

        if (tahmin is null || tahmin.Count == 0)
            sb.AppendLine("Hava tahmini: alınamadı.");
        else
        {
            sb.AppendLine("Hava tahmini (gün: yağış, en yüksek sıcaklık):");
            foreach (var g in tahmin)
                sb.AppendLine($"- {g.Gun:dd.MM}: {g.YagisMm} mm, {g.MaxSicaklik}°C");
        }
        return sb.ToString();
    }

    // AI çıktısını KÖRLEMESİNE KULLANMIYORUZ: her alanı kurallara göre kontrol ediyoruz
    private static (BakimOnerisi? Oneri, string? Hata) Dogrula(string ham, PlanOnerisi kural, string istem)
    {
        // Model bazen JSON'u ```json ... ``` içine koyar, temizle
        string temiz = ham.Trim();
        if (temiz.StartsWith("```"))
            temiz = temiz.Trim('`').Replace("json", "", StringComparison.OrdinalIgnoreCase).Trim();

        try
        {
            using var doc = JsonDocument.Parse(temiz);
            var k = doc.RootElement;

            string ozet = k.GetProperty("ozet").GetString() ?? "";
            if (string.IsNullOrWhiteSpace(ozet) || ozet.Length > 500)
                return (null, "özet boş veya çok uzun");

            var suEl = k.GetProperty("suLitre");
            decimal su = suEl.ValueKind == JsonValueKind.Number
                ? suEl.GetDecimal()
                : decimal.Parse(suEl.GetString() ?? "x", CultureInfo.InvariantCulture);
            if (su < kural.SuMiktariLitre * 0.5m || su > kural.SuMiktariLitre * 1.5m)
                return (null, $"su miktarı ({su} L) güvenli aralığın dışında");

            int aralik = k.GetProperty("kacGundeBir").GetInt32();
            if (aralik < 1 || aralik > 7)
                return (null, $"sulama aralığı ({aralik} gün) 1-7 dışında");

            string saatYazi = k.GetProperty("sulamaSaati").GetString() ?? "";
            if (!TimeOnly.TryParse(saatYazi, CultureInfo.InvariantCulture, out var saat))
                return (null, "sulama saati okunamadı");
            bool sabah = saat >= new TimeOnly(5, 0) && saat <= new TimeOnly(10, 0);
            bool aksam = saat >= new TimeOnly(17, 0) && saat <= new TimeOnly(21, 0);
            if (!sabah && !aksam)
                return (null, $"sulama saati ({saatYazi}) izinli aralıkta değil");

            var gerekceler = k.GetProperty("gerekceler").EnumerateArray()
                .Select(x => x.GetString() ?? "").Where(x => x.Length > 0).Take(3).ToList();
            if (gerekceler.Count == 0)
                return (null, "gerekçe yok");

            var ipuclari = k.TryGetProperty("bakimIpuclari", out var ip)
                ? ip.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).Take(3).ToList()
                : new List<string>();

            return (new BakimOnerisi(true, ozet, Math.Round(su, 1), aralik, saat.ToString("HH:mm"),
                                     gerekceler, ipuclari, null, istem, ham), null);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException
                                     or InvalidOperationException or FormatException)
        {
            return (null, "cevap beklenen JSON formatında değil");
        }
    }

    // HATALI/BOŞ ÇIKTI YÖNETİMİ: 7. haftanın kural tabanlı önerisi
    private static BakimOnerisi Yedek(Bitki b, PlanOnerisi kural, string not, string istem, string? ham) =>
        new(false,
            $"{b.Ad}: {kural.SulamaAraligiGun} günde bir, her sulamada {kural.SuMiktariLitre} L su verin.",
            kural.SuMiktariLitre, kural.SulamaAraligiGun, "07:00",
            kural.UygulananKurallar, new List<string>(), not, istem, ham);
}