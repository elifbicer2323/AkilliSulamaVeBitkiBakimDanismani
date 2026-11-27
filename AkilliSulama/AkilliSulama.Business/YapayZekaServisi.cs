using System.Net.Http.Json;
using System.Text.Json;

namespace AkilliSulama.Business;

// appsettings.json'daki "YapayZeka" ayarları (ApiKey User Secrets'tan gelir)
public class YapayZekaAyarlari
{
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public int ZamanAsimiSaniye { get; set; } = 20;
}

public interface IYapayZekaServisi
{
    // Son çağrıda hata olduysa nedenini tutar (ekranda göstermek için)
    string? SonHata { get; }

    // Modelin ürettiği metni döndürür; başarısızsa null döner, program çökmez
    Task<string?> MetinUretAsync(string sistemTalimati, string kullaniciMesaji);
}

// Google Gemini (LLM) API'sine REST ile bağlanan servis
public class GeminiServisi : IYapayZekaServisi
{
    private readonly HttpClient _http;
    private readonly YapayZekaAyarlari _ayar;

    public string? SonHata { get; private set; }

    public GeminiServisi(HttpClient http, YapayZekaAyarlari ayar)
    {
        _http = http;
        _ayar = ayar;
    }

    public async Task<string?> MetinUretAsync(string sistemTalimati, string kullaniciMesaji)
    {
        SonHata = null;
        if (string.IsNullOrWhiteSpace(_ayar.ApiKey))
        {
            SonHata = "Yapay zekâ API anahtarı tanımlı değil.";
            return null;
        }

        // İstek gövdesi: sistem talimatı + kullanıcı mesajı + çıktı ayarları
        var govde = new
        {
            systemInstruction = new { parts = new[] { new { text = sistemTalimati } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = kullaniciMesaji } } } },
            generationConfig = new
            {
                temperature = 0.2,                         // düşük = daha tutarlı, daha az "yaratıcı"
                responseMimeType = "application/json",     // cevabı JSON olarak iste
               
            }
        };

        using var istek = new HttpRequestMessage(HttpMethod.Post, $"models/{_ayar.Model}:generateContent");
        istek.Headers.Add("x-goog-api-key", _ayar.ApiKey);   // anahtar adreste değil, başlıkta (header) gider
        istek.Content = JsonContent.Create(govde);

        try
        {
            using var cevap = await _http.SendAsync(istek);
            if (!cevap.IsSuccessStatusCode)
            {
                // 400: istek hatalı, 403: anahtar yetkisiz, 429: istek sınırı (rate limit)
                SonHata = $"Yapay zekâ API'si hata döndürdü (kod {(int)cevap.StatusCode}).";
                return null;
            }

            using var json = JsonDocument.Parse(await cevap.Content.ReadAsStringAsync());
            var parcalar = json.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts");

            // Cevabın metin parçalarını birleştir (modelin "düşünme" parçaları hariç)
            string metin = string.Concat(parcalar.EnumerateArray()
                .Where(p => !(p.TryGetProperty("thought", out var t) && t.ValueKind == JsonValueKind.True))
                .Select(p => p.TryGetProperty("text", out var x) ? x.GetString() : ""));

            if (string.IsNullOrWhiteSpace(metin))
            {
                SonHata = "Yapay zekâ boş cevap döndürdü.";
                return null;
            }
            return metin;
        }
        catch (TaskCanceledException) { SonHata = "Yapay zekâ zamanında cevap vermedi (zaman aşımı)."; return null; }
        catch (HttpRequestException) { SonHata = "Yapay zekâ sunucusuna ulaşılamadı."; return null; }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException
                                     or IndexOutOfRangeException or InvalidOperationException)
        {
            SonHata = "Yapay zekâ cevabı beklenen formatta değil.";
            return null;
        }
    }
}