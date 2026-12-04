using System.Globalization;
using System.Security.Claims;
using System.Text;
using AkilliSulama.Business;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AkilliSulama.Web.Controllers;

[Authorize]
public class RaporController : Controller
{
    private static readonly int[] Donemler = { 7, 30, 90 };
    private readonly RaporServisi _servis;
    public RaporController(RaporServisi servis) => _servis = servis;

    private int KullaniciId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // /Rapor?gun=30
    public async Task<IActionResult> Index(int gun = 30)
    {
        if (!Donemler.Contains(gun)) gun = 30;     // DOĞRULAMA: sadece 7 / 30 / 90 gün
        return View(await _servis.RaporAsync(KullaniciId, gun));
    }

    // Takvimdeki "Yapıldı" / "Atlandı" butonları buraya gelir
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Kaydet(int planId, DateTime tarih, string tur, decimal? miktar, string? donus)
    {
        var sonuc = await _servis.KaydetAsync(KullaniciId, planId, tarih, tur, miktar);
        TempData[sonuc.Basarili ? "Bilgi" : "Hata"] = sonuc.Mesaj;

        // GÜVENLİK: sadece kendi sitemizdeki bir sayfaya geri dön
        if (!string.IsNullOrEmpty(donus) && Url.IsLocalUrl(donus)) return LocalRedirect(donus);
        return RedirectToAction(nameof(Index));
    }

    // /Rapor/Csv?gun=30 -> Excel'de açılabilen dosya (dışa aktarma)
    public async Task<IActionResult> Csv(int gun = 30)
    {
        if (!Donemler.Contains(gun)) gun = 30;
        var r = await _servis.RaporAsync(KullaniciId, gun);
        var tr = new CultureInfo("tr-TR");

        var sb = new StringBuilder();
        sb.AppendLine("Tarih;Bitki;Parsel;Tür;Planlanan;Gerçekleşen;Not");
        foreach (var k in r.Kayitlar)
            sb.AppendLine(string.Join(";",
                k.Tarih.ToString("dd.MM.yyyy"), k.SulamaPlani.Bitki.Ad, k.SulamaPlani.Bitki.Parsel.Ad, k.Tur,
                k.PlanlananMiktar.ToString("0.##", tr), k.GerceklesenMiktar.ToString("0.##", tr), k.Not ?? ""));
        sb.AppendLine();
        sb.AppendLine($"Toplam su (L);{r.ToplamSu.ToString("0.#", tr)}");
        sb.AppendLine($"Tasarruf (L);{r.Tasarruf.ToString("0.#", tr)}");
        sb.AppendLine($"Eksik kayıt;{r.EksikKayitSayisi}");

        // BOM ekliyoruz ki Excel Türkçe karakterleri doğru göstersin
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv", $"sulama-raporu-{gun}-gun.csv");
    }

    // Sadece Yönetici: son 30 günün örnek (sentetik) geçmişini oluşturur
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Yonetici")]
    public async Task<IActionResult> OrnekVeri()
    {
        int adet = await _servis.OrnekGecmisOlusturAsync(KullaniciId);
        TempData["Bilgi"] = $"{adet} örnek (sentetik) geçmiş kaydı oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }
}