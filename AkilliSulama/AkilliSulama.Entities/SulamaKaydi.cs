namespace AkilliSulama.Entities;

// GEÇMİŞ KAYIT: Takvimdeki bir işin gerçekten yapılıp yapılmadığı
public class SulamaKaydi
{
    public int SulamaKaydiId { get; set; }
    public int SulamaPlaniId { get; set; }                 // FK: hangi plana ait
    public DateTime Tarih { get; set; }                    // işin yapıldığı gün
    public string Tur { get; set; } = "Sulama";           // "Sulama", "Gübreleme" veya "Atlandı"
    public decimal PlanlananMiktar { get; set; }           // plana göre verilmesi gereken (L veya g)
    public decimal GerceklesenMiktar { get; set; }         // gerçekte verilen (Atlandı ise 0)
    public string? Not { get; set; }
    public DateTime KayitZamani { get; set; }

    public SulamaPlani SulamaPlani { get; set; } = null!;
}