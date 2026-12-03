using AkilliSulama.Entities;
using Microsoft.EntityFrameworkCore;

namespace AkilliSulama.Data;

public class UyariRepository
{
    private readonly AkilliSulamaDbContext _db;
    public UyariRepository(AkilliSulamaDbContext db) => _db = db;

    // SAHİPLİK: sadece bu kullanıcının uyarıları (okunmamışlar üstte, yeniden eskiye)
    public Task<List<Uyari>> KullanicininUyarilariAsync(int kullaniciId, int adet = 50) =>
        _db.Uyarilar
            .Include(u => u.SulamaPlani).ThenInclude(p => p.Bitki)
            .Where(u => u.KullaniciId == kullaniciId)
            .OrderBy(u => u.OkunduMu).ThenByDescending(u => u.OlusturmaTarihi)
            .Take(adet)
            .AsNoTracking()
            .ToListAsync();

    public Task<int> OkunmamisSayisiAsync(int kullaniciId) =>
        _db.Uyarilar.CountAsync(u => u.KullaniciId == kullaniciId && !u.OkunduMu);

    // SAHİPLİK: uyarı bu kullanıcıya ait değilse null döner
    public Task<Uyari?> KullanicininUyarisiAsync(int uyariId, int kullaniciId) =>
        _db.Uyarilar.FirstOrDefaultAsync(u => u.UyariId == uyariId && u.KullaniciId == kullaniciId);

    // Aynı uyarı daha önce oluşturulmuş mu? (gereksiz uyarı önleme)
    public Task<bool> VarMiAsync(int planId, string tur, DateTime olayZamani) =>
        _db.Uyarilar.AnyAsync(u => u.SulamaPlaniId == planId && u.Tur == tur && u.OlayZamani == olayZamani);

    public Task<int> TumunuOkunduYapAsync(int kullaniciId) =>
        _db.Uyarilar.Where(u => u.KullaniciId == kullaniciId && !u.OkunduMu)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.OkunduMu, true));

    public Task<BildirimTercihi?> TercihGetirAsync(int kullaniciId) =>
        _db.BildirimTercihleri.FirstOrDefaultAsync(t => t.KullaniciId == kullaniciId);

    // Zamanlayıcı için: aktif planı olan bütün kullanıcılar
    public Task<List<int>> AktifPlaniOlanKullanicilarAsync() =>
        _db.SulamaPlanlari.Where(p => p.AktifMi)
            .Select(p => p.Bitki.Parsel.KullaniciId)
            .Distinct()
            .ToListAsync();

    public void Ekle(Uyari uyari) => _db.Uyarilar.Add(uyari);
    public void TercihEkle(BildirimTercihi tercih) => _db.BildirimTercihleri.Add(tercih);
    public Task KaydetAsync() => _db.SaveChangesAsync();
}