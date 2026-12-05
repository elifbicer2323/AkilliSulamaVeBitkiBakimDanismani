using AkilliSulama.Business;
using AkilliSulama.Entities;

namespace AkilliSulama.Tests;

// BİRİM TESTLERİ: Tek bir sınıfı (PlanHesaplayici) veritabanı olmadan, tek başına test eder
public class BirimTestleri
{
    // Örnek bitki türü: 2 günde bir, bitki başına 3 L su, 14 günde bir 10 g gübre
    private static BitkiTuru Domates() => new()
    {
        Ad = "Domates",
        Kategori = "Sebze",
        GunesIhtiyaci = "Tam güneş",
        OnerilenSulamaAraligiGun = 2,
        BitkiBasinaSuLitre = 3,
        GubrelemeAraligiGun = 14,
        BitkiBasinaGubreGram = 10
    };

    private static readonly DateTime Sonbahar = new(2026, 10, 15);
    private static readonly DateTime Kis = new(2026, 1, 15);
    private static readonly DateTime Yaz = new(2026, 7, 15);

    [Fact]
    public void KumluToprak_DahaSikSulanir_SuYuzde20Artar()
    {
        var sonuc = PlanHesaplayici.Hesapla(Domates(), 10, "Kumlu", Sonbahar);

        Assert.Equal(1, sonuc.SulamaAraligiGun);       // 2 - 1 = 1 gün
        Assert.Equal(36m, sonuc.SuMiktariLitre);       // 10 × 3 × 1,2 = 36 L
    }

    [Fact]
    public void KilliToprak_DahaSeyrekSulanir_SuYuzde10Azalir()
    {
        var sonuc = PlanHesaplayici.Hesapla(Domates(), 10, "Killi", Sonbahar);

        Assert.Equal(3, sonuc.SulamaAraligiGun);       // 2 + 1 = 3 gün
        Assert.Equal(27m, sonuc.SuMiktariLitre);       // 10 × 3 × 0,9 = 27 L
    }

    [Fact]
    public void Kis_SuAzalir_GubreAraligiIkiKatinaCikar()
    {
        var sonuc = PlanHesaplayici.Hesapla(Domates(), 10, "Tınlı", Kis);

        Assert.Equal(3, sonuc.SulamaAraligiGun);       // 2 + 1 = 3 gün
        Assert.Equal(21m, sonuc.SuMiktariLitre);       // 10 × 3 × 0,7 = 21 L
        Assert.Equal(28, sonuc.GubreAraligiGun);       // 14 × 2 = 28 gün
    }

    // SINIR DURUMU (edge case): Kumlu + yaz → 2 - 1 - 1 = 0 gün olurdu; en az 1 gün olmalı
    [Fact]
    public void SulamaAraligi_SifiraDusmez_EnAz1GunOlur()
    {
        var sonuc = PlanHesaplayici.Hesapla(Domates(), 10, "Kumlu", Yaz);

        Assert.Equal(1, sonuc.SulamaAraligiGun);
        Assert.Equal(46.8m, sonuc.SuMiktariLitre);     // 10 × 3 × 1,2 × 1,3 = 46,8 L
    }

    // SINIR DURUMU: 7 günlük bitki + killi + kış → 9 gün olurdu; en fazla 7 gün olmalı
    [Fact]
    public void SulamaAraligi_7GunuGecmez()
    {
        var tur = Domates();
        tur.OnerilenSulamaAraligiGun = 7;

        var sonuc = PlanHesaplayici.Hesapla(tur, 10, "Killi", Kis);

        Assert.Equal(7, sonuc.SulamaAraligiGun);
    }

    // ===== HAVA DURUMU KURALI (9. hafta) =====
    private static List<TakvimOlayi> BirSulama(DateTime gun) =>
        new() { new TakvimOlayi(gun, new TimeOnly(7, 0), "Sulama", "Domates", "Arka Bahçe", "30 L", PlanId: 1) };

    private static Dictionary<DateOnly, GunlukHava> Hava(DateTime gun, double yagis, double sicaklik) =>
        new() { [DateOnly.FromDateTime(gun)] = new GunlukHava(DateOnly.FromDateTime(gun), yagis, sicaklik) };

    // SINIR DURUMU: Tam 5,0 mm → ertelenmeli (>=)
    [Fact]
    public void Yagis5mm_SulamaErtelenir()
    {
        var sonuc = PlanHesaplayici.HavayaGoreUyarla(BirSulama(Sonbahar), Hava(Sonbahar, 5.0, 15), 5, 32);

        Assert.Equal("Sulama (ertelendi)", sonuc[0].Tur);
    }

    // SINIR DURUMU: Eşiğin hemen altı 4,9 mm → ertelenmemeli
    [Fact]
    public void Yagis4_9mm_SulamaErtelenmez()
    {
        var sonuc = PlanHesaplayici.HavayaGoreUyarla(BirSulama(Sonbahar), Hava(Sonbahar, 4.9, 15), 5, 32);

        Assert.Equal("Sulama", sonuc[0].Tur);
        Assert.Null(sonuc[0].HavaNotu);
    }

    [Fact]
    public void SicakGun_SuYuzde20Artar()
    {
        var sonuc = PlanHesaplayici.HavayaGoreUyarla(BirSulama(Yaz), Hava(Yaz, 0, 33), 5, 32);

        Assert.Equal("36 L", sonuc[0].Miktar);         // 30 × 1,2 = 36
    }

    [Fact]
    public void TahminOlmayanGun_Degismez()
    {
        var bosHava = new Dictionary<DateOnly, GunlukHava>();
        var sonuc = PlanHesaplayici.HavayaGoreUyarla(BirSulama(Sonbahar), bosHava, 5, 32);

        Assert.Equal("Sulama", sonuc[0].Tur);
        Assert.Equal("30 L", sonuc[0].Miktar);
    }
}