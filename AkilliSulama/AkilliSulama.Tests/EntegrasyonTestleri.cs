using AkilliSulama.Business;
using AkilliSulama.Data;
using Microsoft.EntityFrameworkCore;

namespace AkilliSulama.Tests;

// ENTEGRASYON TESTLERİ: Servis + repository + veritabanı birlikte çalışıyor mu?
// Her test kendi bellek içi (InMemory) veritabanını kullanır; gerçek SQL Server'a dokunmaz.
public class EntegrasyonTestleri
{
    private const int TestKullanici = 1;   // test@ornek.com (örnek veri)
    private const int Domates = 1;         // Kullanıcı 1'in bitkisi, aktif planı var (plan 1)
    private const int Feslegen = 4;        // Kullanıcı 2'nin bitkisi (başkasının)

    private static AkilliSulamaDbContext YeniVeritabani()
    {
        var ayar = new DbContextOptionsBuilder<AkilliSulamaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())   // her test için temiz veritabanı
            .Options;
        var db = new AkilliSulamaDbContext(ayar);
        db.Database.EnsureCreated();                           // örnek verileri (HasData) yükler
        return db;
    }

    // Hava durumu API'sine gerçekten gitmemek için sahte servis
    private class SahteHavaServisi : IHavaDurumuServisi
    {
        public Task<List<GunlukHava>?> TahminGetirAsync(double enlem, double boylam) =>
            Task.FromResult<List<GunlukHava>?>(null);
    }

    private static PlanServisi PlanServisiOlustur(AkilliSulamaDbContext db) =>
        new(new BitkiRepository(db), new PlanRepository(db), new SahteHavaServisi(), new HavaDurumuAyarlari());

    // ===== PLAN OLUŞTURMA =====

    [Fact]
    public async Task YeniPlan_EskiPlaniPasifYapar_TekAktifPlanKalir()
    {
        using var db = YeniVeritabani();
        var servis = PlanServisiOlustur(db);

        var sonuc = await servis.PlanOlusturAsync(Domates, TestKullanici, DateTime.Today, new TimeOnly(7, 0));

        Assert.True(sonuc.Basarili);
        Assert.False(db.SulamaPlanlari.Single(p => p.SulamaPlaniId == 1).AktifMi);   // eski plan pasif
        Assert.Equal(1, db.SulamaPlanlari.Count(p => p.BitkiId == Domates && p.AktifMi));
    }

    // SINIR DURUMLARI: izinli saat aralıklarının tam kenarları
    [Theory]
    [InlineData(5, 0, true)]     // 05:00 → sabah aralığının başı, kabul
    [InlineData(4, 59, false)]   // 04:59 → 1 dakika erken, red
    [InlineData(10, 0, true)]    // 10:00 → sabah aralığının sonu, kabul
    [InlineData(10, 1, false)]   // 10:01 → 1 dakika geç, red
    [InlineData(12, 0, false)]   // 12:00 → öğle sıcağı, red
    [InlineData(21, 0, true)]    // 21:00 → akşam aralığının sonu, kabul
    [InlineData(21, 1, false)]   // 21:01 → red
    public async Task SulamaSaati_SadeceIzinliAraliktaKabulEdilir(int saat, int dakika, bool beklenen)
    {
        using var db = YeniVeritabani();
        var servis = PlanServisiOlustur(db);

        var sonuc = await servis.PlanOlusturAsync(Domates, TestKullanici, DateTime.Today, new TimeOnly(saat, dakika));

        Assert.Equal(beklenen, sonuc.Basarili);
    }

    [Fact]
    public async Task GecmisTarihliPlan_Reddedilir()
    {
        using var db = YeniVeritabani();
        var servis = PlanServisiOlustur(db);

        var sonuc = await servis.PlanOlusturAsync(Domates, TestKullanici, DateTime.Today.AddDays(-1), new TimeOnly(7, 0));

        Assert.False(sonuc.Basarili);
    }

    // GÜVENLİK: Başkasının bitkisine plan kurulamaz (sahiplik kontrolü)
    [Fact]
    public async Task BaskasininBitkisi_PlanKurulamaz()
    {
        using var db = YeniVeritabani();
        var servis = PlanServisiOlustur(db);

        var sonuc = await servis.PlanOlusturAsync(Feslegen, TestKullanici, DateTime.Today, new TimeOnly(7, 0));

        Assert.False(sonuc.Basarili);
    }

    // ===== GEÇMİŞ KAYIT / RAPOR (12. hafta) =====

    [Fact]
    public async Task AyniIs_AyniGunIkiKezKaydedilemez()
    {
        using var db = YeniVeritabani();
        var servis = new RaporServisi(new KayitRepository(db));

        var ilk = await servis.KaydetAsync(TestKullanici, 1, DateTime.Today, "Sulama", null);
        var ikinci = await servis.KaydetAsync(TestKullanici, 1, DateTime.Today, "Sulama", null);

        Assert.True(ilk.Basarili);
        Assert.False(ikinci.Basarili);
        Assert.Equal(1, db.SulamaKayitlari.Count());
    }

    [Fact]
    public async Task GelecektekiIs_Kaydedilemez()
    {
        using var db = YeniVeritabani();
        var servis = new RaporServisi(new KayitRepository(db));

        var sonuc = await servis.KaydetAsync(TestKullanici, 1, DateTime.Today.AddDays(1), "Sulama", null);

        Assert.False(sonuc.Basarili);
    }

    // DOĞRULAMA: Plan 30 L; 3 katından (90 L) fazla miktar yanlış veridir
    [Fact]
    public async Task MantiksizMiktar_Reddedilir()
    {
        using var db = YeniVeritabani();
        var servis = new RaporServisi(new KayitRepository(db));

        var sonuc = await servis.KaydetAsync(TestKullanici, 1, DateTime.Today, "Sulama", 1000m);

        Assert.False(sonuc.Basarili);
        Assert.Equal(0, db.SulamaKayitlari.Count());
    }

    // Atlanan sulama raporda tasarruf olarak görünmeli (uçtan uca: kayıt → rapor)
    [Fact]
    public async Task AtlananSulama_RapordaTasarrufOlarakGorunur()
    {
        using var db = YeniVeritabani();
        var servis = new RaporServisi(new KayitRepository(db));

        await servis.KaydetAsync(TestKullanici, 1, DateTime.Today, "Atlandı", null);
        var rapor = await servis.RaporAsync(TestKullanici, 7);

        Assert.Equal(1, rapor.AtlananSayisi);
        Assert.Equal(0m, rapor.ToplamSu);
        Assert.True(rapor.Tasarruf > 0);
    }
}