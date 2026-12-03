using System.Security.Claims;
using AkilliSulama.Business;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AkilliSulama.Web.Controllers;

[Authorize]
public class UyariController : Controller
{
    private readonly UyariServisi _servis;
    public UyariController(UyariServisi servis) => _servis = servis;

    private int KullaniciId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // /Uyari -> uyarı listesi
    public async Task<IActionResult> Index()
    {
        // Sayfa açılınca da kontrol et (zamanlayıcıyı beklemeden güncel olsun)
        await _servis.UyarilariUretAsync(KullaniciId, DateTime.Now);
        var uyarilar = await _servis.UyarilarAsync(KullaniciId);
        return View(uyarilar);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Okundu(int id)
    {
        var sonuc = await _servis.OkunduYapAsync(id, KullaniciId);
        TempData[sonuc.Basarili ? "Bilgi" : "Hata"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TumunuOkundu()
    {
        var sonuc = await _servis.TumunuOkunduYapAsync(KullaniciId);
        TempData["Bilgi"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Index));
    }

    // /Uyari/Tercihler -> bildirim tercihleri
    public async Task<IActionResult> Tercihler() =>
        View(await _servis.TercihGetirAsync(KullaniciId));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Tercihler(bool sulama, bool gubre, bool yagis, int kacSaatOnce)
    {
        var sonuc = await _servis.TercihKaydetAsync(KullaniciId, sulama, gubre, yagis, kacSaatOnce);
        TempData[sonuc.Basarili ? "Bilgi" : "Hata"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Tercihler));
    }
}