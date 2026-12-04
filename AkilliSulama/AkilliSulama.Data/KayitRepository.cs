using AkilliSulama.Entities;
using Microsoft.EntityFrameworkCore;

namespace AkilliSulama.Data;

public class KayitRepository
{
    private readonly AkilliSulamaDbContext _db;
    public KayitRepository(AkilliSulamaDbContext db) => _db = db;

    // SAHİPLİK: sadece bu kullanıcının planlarına ait kayıtlar (tarih aralığında)
    public Task<List<SulamaKaydi>> KullanicininKayitlariAsync(int kullaniciId, DateTime bas, DateTime bit) =>
        _db.SulamaKayitlari
            .Include(k => k.SulamaPlani).ThenInclude(p => p.Bitki).ThenInclude(b => b.Parsel)
            .Where(k => k.SulamaPlani.Bitki.Parsel.KullaniciId == kullaniciId
                     && k.Tarih >= bas.Date && k.Tarih <= bit.Date)
            .OrderBy(k => k.Tarih)
            .AsNoTracking()
            .ToListAsync();

    // SAHİPLİK: plan bu kullanıcıya ait değilse null döner
    public Task<SulamaPlani?> KullanicininPlaniAsync(int planId, int kullaniciId) =>
        _db.SulamaPlanlari
            .Include(p => p.Bitki)
            .FirstOrDefaultAsync(p => p.SulamaPlaniId == planId && p.Bitki.Parsel.KullaniciId == kullaniciId);

    // Kullanıcının aktif planları (beklenen işleri hesaplamak için)
    public Task<List<SulamaPlani>> KullanicininAktifPlanlariAsync(int kullaniciId) =>
        _db.SulamaPlanlari
            .Include(p => p.Bitki).ThenInclude(b => b.Parsel)
            .Where(p => p.AktifMi && p.Bitki.Parsel.KullaniciId == kullaniciId)
            .AsNoTracking()
            .ToListAsync();

    // Bir planın belirli bir gündeki kayıtları
    public Task<List<SulamaKaydi>> GunKayitlariAsync(int planId, DateTime tarih) =>
        _db.SulamaKayitlari
            .Where(k => k.SulamaPlaniId == planId && k.Tarih == tarih.Date)
            .ToListAsync();

    public void Ekle(SulamaKaydi kayit) => _db.SulamaKayitlari.Add(kayit);
    public Task KaydetAsync() => _db.SaveChangesAsync();
}