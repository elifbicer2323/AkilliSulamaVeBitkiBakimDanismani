namespace AkilliSulama.Entities;

// Kullanıcının hangi uyarıları, ne kadar önceden almak istediği (Kullanici ile 1-1 ilişki)
public class BildirimTercihi
{
    public int KullaniciId { get; set; }                 // Hem birincil anahtar (PK) hem yabancı anahtar (FK)

    public bool SulamaHatirlatma { get; set; } = true;
    public bool GubreHatirlatma { get; set; } = true;
    public bool YagisUyarisi { get; set; } = true;

    public int KacSaatOnce { get; set; } = 12;           // 1–24 saat önceden hatırlat

    public Kullanici Kullanici { get; set; } = null!;
}