using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;

public class IpmaFetcherService : BackgroundService
{
    private readonly ILogger<IpmaFetcherService> _logger;
    private readonly IConfiguration _cfg;
    private readonly HttpClient _http = new();

    public IpmaFetcherService(ILogger<IpmaFetcherService> logger, IConfiguration cfg)
    {
        _logger = logger;
        _cfg = cfg;

        // HTTP
        _http.Timeout = TimeSpan.FromSeconds(15);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("WeatherWorker/1.0");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = int.TryParse(_cfg["Fetch:IntervalMinutes"], out var m) ? m : 360;
        var dataDir = Path.Combine(AppContext.BaseDirectory, "data");
        Directory.CreateDirectory(dataDir);

        // 1ª execução
        await FetchAndWrite(dataDir, stoppingToken);

        var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await FetchAndWrite(dataDir, stoppingToken);
        }
    }

    private async Task FetchAndWrite(string dataDir, CancellationToken ct)
    {
        try
        {
            var gid = _cfg["Ipma:GlobalIdLocal"] ?? "1110600"; // Braga
            var url = $"https://api.ipma.pt/open-data/forecast/meteorology/cities/daily/{gid}.json";

            // GET
            string json = await GetStringWithRetryAsync(url, 3, ct);
            if (string.IsNullOrWhiteSpace(json))
            {
                _logger.LogWarning("Falha a obter dados do IPMA (resposta vazia).");
                return;
            }

            var payload = JsonSerializer.Deserialize<IpmaResponse>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (payload?.data is null || payload.data.Count == 0)
            {
                _logger.LogWarning("IPMA sem dados.");
                return;
            }

            // Limpeza, cálculo de média e avaliação
            var rows = new List<string> { "Data;TMin;TMax;TempMedia;PrecipitaProb;Avaliacao" };

            foreach (var d in payload.data)
            {
                if (!DateOnly.TryParse(d.forecastDate, out var date))
                    continue;

                var tmin = ParseDouble(d.tMin);
                var tmax = ParseDouble(d.tMax);
                var pprob = ParseDouble(d.precipitaProb);
                var tmean = (tmin + tmax) / 2.0;

                // Regras
                var aval = (tmean >= 15 && tmean <= 30 && pprob < 40) ? "FAVORÁVEL" : "DESFAVORÁVEL";

                rows.Add(string.Join(';', new[]
                {
                    date.ToString("yyyy-MM-dd"),
                    tmin.ToString(CultureInfo.InvariantCulture),
                    tmax.ToString(CultureInfo.InvariantCulture),
                    tmean.ToString(CultureInfo.InvariantCulture),
                    pprob.ToString(CultureInfo.InvariantCulture),
                    aval
                }));
            }

            await File.WriteAllTextAsync(Path.Combine(dataDir, "braga.csv"),
                string.Join(Environment.NewLine, rows), ct);

            await File.WriteAllTextAsync(Path.Combine(dataDir, "braga.json"),
                JsonSerializer.Serialize(payload.data, new JsonSerializerOptions { WriteIndented = true }), ct);

            _logger.LogInformation("Dados IPMA atualizados ({Count} dias).", rows.Count - 1);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao obter/escrever dados IPMA.");
        }
    }

    private static double ParseDouble(string? s) =>
        double.TryParse((s ?? "0").Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;

    private async Task<string> GetStringWithRetryAsync(string url, int maxTries, CancellationToken ct)
    {
        for (int attempt = 1; attempt <= maxTries; attempt++)
        {
            try
            {
                return await _http.GetStringAsync(url, ct);
            }
            catch (Exception ex) when (attempt < maxTries && !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Tentativa {Attempt}/{Max} falhou a obter {Url}. A re-tentar...", attempt, maxTries, url);
                await Task.Delay(TimeSpan.FromSeconds(2 * attempt), ct); // backoff
            }
        }
        return string.Empty;
    }
}

public class IpmaResponse { public List<IpmaDay> data { get; set; } = new(); }

public class IpmaDay
{
    public string? forecastDate { get; set; }
    public string? tMin { get; set; }
    public string? tMax { get; set; }
    public string? precipitaProb { get; set; }
}
