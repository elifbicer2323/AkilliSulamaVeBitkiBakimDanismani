using System.Globalization;
using System.Text.Json;

namespace AkilliSulama.Business;

// appsettings.json'daki "HavaDurumu" ayarları (ApiKey User Secrets'tan gelir)
public class HavaDurumuAyarlari
{
    public string BaseUrl { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public int ZamanAsimiSaniye { get; set; } = 5;
    public double YagisEsigiMm { get; set; } = 5;
    public double SicakEsigiC { get; set; } = 32;
}

// Bir günün özeti: toplam yağış ve en yüksek sıcaklık
public record GunlukHava(DateOnly Gun, double YagisMm, double MaxSicaklik);

public interface IHavaDurumuServisi
{
    // Başarısız olursa null döner, program çökmez
    Task<List<GunlukHava>?> TahminGetirAsync(double enlem, double boylam);
}

public class HavaDurumuServisi : IHavaDurumuServisi
{
    private readonly HttpClient _http;
    private readonly HavaDurumuAyarlari _ayar;

    public HavaDurumuServisi(HttpClient http, HavaDurumuAyarlari ayar)
    {
        _http = http;
        _ayar = ayar;
    }

    public async Task<List<GunlukHava>?> TahminGetirAsync(double enlem, double boylam)
    {
        // Anahtar yoksa API'ye hiç gitme
        if (string.IsNullOrWhiteSpace(_ayar.ApiKey)) return null;

        string lat = enlem.ToString(CultureInfo.InvariantCulture);
        string lon = boylam.ToString(CultureInfo.InvariantCulture);
        string adres = $"forecast?lat={lat}&lon={lon}&units=metric&appid={_ayar.ApiKey}";

        try
        {
            using var cevap = await _http.GetAsync(adres);

            // 401: anahtar hatalı, 429: istek sınırı (rate limit) aşıldı
            if (!cevap.IsSuccessStatusCode) return null;

            using var akis = await cevap.Content.ReadAsStreamAsync();
            using var json = await JsonDocument.ParseAsync(akis);

            // API 3 saatlik tahmin veriyor; bunları günlere topluyoruz
            var gunler = new Dictionary<DateOnly, (double Yagis, double Max)>();

            foreach (var oge in json.RootElement.GetProperty("list").EnumerateArray())
            {
                var zaman = DateTimeOffset.FromUnixTimeSeconds(oge.GetProperty("dt").GetInt64()).LocalDateTime;
                var gun = DateOnly.FromDateTime(zaman);

                double sicaklik = oge.GetProperty("main").GetProperty("temp_max").GetDouble();

                // Yağış yoksa "rain" alanı hiç gelmez, o zaman 0 kabul ediyoruz
                double yagis = oge.TryGetProperty("rain", out var r) && r.TryGetProperty("3h", out var y)
                    ? y.GetDouble() : 0;

                gunler[gun] = gunler.TryGetValue(gun, out var onceki)
                    ? (onceki.Yagis + yagis, Math.Max(onceki.Max, sicaklik))
                    : (yagis, sicaklik);
            }

            return gunler
                .OrderBy(g => g.Key)
                .Select(g => new GunlukHava(g.Key, Math.Round(g.Value.Yagis, 1), Math.Round(g.Value.Max, 1)))
                .ToList();
        }
        catch (TaskCanceledException) { return null; }   // zaman aşımı (5 sn)
        catch (HttpRequestException) { return null; }    // internet yok / sunucuya ulaşılamadı
        catch (JsonException) { return null; }           // yanıt bozuk geldi
        catch (KeyNotFoundException) { return null; }    // yanıtta beklenen alan yok
    }
}