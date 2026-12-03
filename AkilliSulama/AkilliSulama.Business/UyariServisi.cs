using AkilliSulama.Data;
using AkilliSulama.Entities;
using Microsoft.EntityFrameworkCore;

namespace AkilliSulama.Business;

public class UyariServisi
{
    private readonly UyariRepository _repo;
    private readonly PlanServisi _plan;

    public UyariServisi(UyariRepository repo, PlanServisi plan)
    {
        _repo = repo;
        _plan = plan;
    }

    public Task<List<Uyari>> UyarilarAsync(int kullaniciId) => _repo.KullanicininUyarilariAsync(kullaniciId);
    public Task<int> OkunmamisSayisiAsync(int kullaniciId) => _repo.OkunmamisSayisiAsync(kullaniciId);

    // Tercih kaydı yoksa varsayılan tercihler (hepsi açık, 12 saat önce)
    public async Task<BildirimTercihi> TercihGetirAsync(int kullaniciId) =>
        await _repo.TercihGetirAsync(kullaniciId) ?? new BildirimTercihi { KullaniciId = kullaniciId };

    public async Task<IslemSonucu> TercihKaydetAsync(int kullaniciId, bool sulama, bool gubre, bool yagis, int kacSaatOnce)
    {
        // DOĞRULAMA
        if (kacSaatOnce < 1 || kacSaatOnce > 24)
            return IslemSonucu.Hata("Hatırlatma süresi 1 ile 24 saat arasında olmalı.");

        var t = await _repo.TercihGetirAsync(kullaniciId);
        if (t is null)
        {
            t = new BildirimTercihi { KullaniciId = kullaniciId };
            _repo.TercihEkle(t);
        }
        t.SulamaHatirlatma = sulama;
        t.GubreHatirlatma = gubre;
        t.YagisUyarisi = yagis;
        t.KacSaatOnce = kacSaatOnce;
        await _repo.KaydetAsync();
        return IslemSonucu.Tamam("Bildirim tercihleriniz kaydedildi.");
    }

    public async Task<IslemSonucu> OkunduYapAsync(int uyariId, int kullaniciId)
    {
        // SAHİPLİK: başkasının uyarısı işaretlenemez
        var u = await _repo.KullanicininUyarisiAsync(uyariId, kullaniciId);
        if (u is null) return IslemSonucu.Hata("Uyarı bulunamadı veya size ait değil.");
        u.OkunduMu = true;
        await _repo.KaydetAsync();
        return IslemSonucu.Tamam("Uyarı okundu olarak işaretlendi.");
    }

    public async Task<IslemSonucu> TumunuOkunduYapAsync(int kullaniciId)
    {
        int adet = await _repo.TumunuOkunduYapAsync(kullaniciId);
        return IslemSonucu.Tamam($"{adet} uyarı okundu olarak işaretlendi.");
    }

    // ===== ZAMANLAMA + UYARI KURALLARI =====
    // Yaklaşan işler için uyarı üretir; kaç yeni uyarı oluştuğunu döndürür
    public async Task<int> UyarilariUretAsync(int kullaniciId, DateTime simdi)
    {
        var tercih = await TercihGetirAsync(kullaniciId);
        var takvim = await _plan.KullaniciTakvimiAsync(kullaniciId, 2);   // bugün + yarın (hava durumu dahil)
        var sinir = simdi.AddHours(tercih.KacSaatOnce);
        int yeni = 0;

        foreach (var o in takvim)
        {
            var zaman = o.Tarih.Date + o.Saat.ToTimeSpan();

            // KURAL 1: Geçmiş işler ve hatırlatma süresinden uzak işler için uyarı yok
            if (zaman <= simdi || zaman > sinir || o.PlanId == 0) continue;

            string gun = zaman.Date == simdi.Date ? "Bugün" : "Yarın";

            // KURAL 2: Kullanıcı kapattığı türde uyarı almaz (bildirim tercihleri)
            (string? Tur, string Mesaj) secim = o.Tur switch
            {
                "Sulama" when tercih.SulamaHatirlatma =>
                    ("Sulama", $"{gun} {o.Saat:HH:mm}'de {o.BitkiAd} ({o.ParselAd}) sulanacak: {o.Miktar}."),
                "Gübreleme" when tercih.GubreHatirlatma =>
                    ("Gübreleme", $"{gun} {o.Saat:HH:mm}'de {o.BitkiAd} ({o.ParselAd}) gübrelenecek: {o.Miktar}."),
                "Sulama (ertelendi)" when tercih.YagisUyarisi =>
                    ("Yağış", $"{gun} {o.BitkiAd} ({o.ParselAd}) sulaması yağış nedeniyle ertelendi. {o.HavaNotu}"),
                _ => (null, "")
            };
            if (secim.Tur is null) continue;

            // KURAL 3: Aynı uyarı ikinci kez oluşturulmaz (gereksiz uyarı önleme)
            if (await _repo.VarMiAsync(o.PlanId, secim.Tur, zaman)) continue;

            _repo.Ekle(new Uyari
            {
                KullaniciId = kullaniciId,
                SulamaPlaniId = o.PlanId,
                Tur = secim.Tur,
                OlayZamani = zaman,
                Mesaj = secim.Mesaj.Length > 250 ? secim.Mesaj[..250] : secim.Mesaj,
                OlusturmaTarihi = simdi,
                OkunduMu = false
            });
            yeni++;
        }

        if (yeni > 0)
        {
            try { await _repo.KaydetAsync(); }
            catch (DbUpdateException)
            {
                // Aynı anda iki istek aynı uyarıyı eklemeye çalışırsa veritabanındaki
                // benzersiz indeks ikincisini engeller; program çökmez.
                return 0;
            }
        }
        return yeni;
    }
}