using AkilliSulama.Business;
using AkilliSulama.Data;

namespace AkilliSulama.Web;

// ZAMANLAMA: Program açıkken her 10 dakikada bir yaklaşan işler için uyarı üretir
public class UyariZamanlayici : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<UyariZamanlayici> _log;

    public UyariZamanlayici(IServiceScopeFactory scopeFactory, ILogger<UyariZamanlayici> log)
    {
        _scopeFactory = scopeFactory;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var zamanlayici = new PeriodicTimer(TimeSpan.FromMinutes(10));
        do
        {
            try
            {
                // Arka plan servisi tek örnek çalışır; veritabanı işleri için her turda yeni bir kapsam (scope) açılır
                using var scope = _scopeFactory.CreateScope();
                var repo = scope.ServiceProvider.GetRequiredService<UyariRepository>();
                var servis = scope.ServiceProvider.GetRequiredService<UyariServisi>();

                int toplam = 0;
                foreach (var kullaniciId in await repo.AktifPlaniOlanKullanicilarAsync())
                    toplam += await servis.UyarilariUretAsync(kullaniciId, DateTime.Now);

                if (toplam > 0)
                    _log.LogInformation("Zamanlayıcı {Adet} yeni uyarı oluşturdu.", toplam);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Hata olsa bile zamanlayıcı durmaz, bir sonraki turda tekrar dener
                _log.LogError(ex, "Uyarı zamanlayıcısında hata oluştu.");
            }
        }
        while (await zamanlayici.WaitForNextTickAsync(stoppingToken));
    }
}