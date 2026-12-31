using System.Text.Json;

namespace MediaReviewsPortal.Services;

public class PosterSearchResult
{
    public string Title { get; set; } = string.Empty;
    public int? Year { get; set; }
    public string PosterUrl { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
}

public class PosterSearchResponse
{
    public List<PosterSearchResult> Items { get; set; } = [];
    public string? Message { get; set; }
}

public interface IPosterLookupService
{
    Task<PosterSearchResponse> SearchAsync(string query, string mediaType);
    Task<string?> FindFirstPosterUrlAsync(string query, string mediaType);
}

public class PosterLookupService : IPosterLookupService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;

    public PosterLookupService(HttpClient httpClient, IConfiguration config)
    {
        _httpClient = httpClient;
        _config = config;
        _httpClient.Timeout = TimeSpan.FromSeconds(5);
    }

    public async Task<PosterSearchResponse> SearchAsync(string query, string mediaType)
    {
        var clean = query?.Trim() ?? string.Empty;
        if (clean.Length < 2)
        {
            return new PosterSearchResponse { Message = "Введите хотя бы 2 символа в поле «Название»." };
        }

        return mediaType.Equals("Game", StringComparison.OrdinalIgnoreCase)
            ? await SearchSteamGamesAsync(clean)
            : await SearchMoviesAsync(clean);
    }

    public async Task<string?> FindFirstPosterUrlAsync(string query, string mediaType)
    {
        try
        {
            var res = await SearchAsync(query, mediaType);
            return res.Items.FirstOrDefault()?.PosterUrl;
        }
        catch
        {
            return null;
        }
    }

    private async Task<PosterSearchResponse> SearchSteamGamesAsync(string query)
    {
        var results = new List<PosterSearchResult>();
        try
        {
            var url = $"https://store.steampowered.com/api/storesearch/?term={Uri.EscapeDataString(query)}&l=russian&cc=US";
            using var resp = await _httpClient.GetAsync(url);
            if (!resp.IsSuccessStatusCode)
            {
                return new PosterSearchResponse { Message = "Steam временно не отвечает. Можно вставить URL вручную." };
            }

            await using var stream = await resp.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);
            if (doc.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray().Take(6))
                {
                    if (!item.TryGetProperty("id", out var idEl) || !idEl.TryGetInt64(out var appId)) continue;
                    var name = item.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? query : query;
                    results.Add(new PosterSearchResult
                    {
                        Title = name,
                        PosterUrl = $"https://cdn.akamai.steamstatic.com/steam/apps/{appId}/library_600x900.jpg",
                        Source = "Steam"
                    });
                }
            }

            return new PosterSearchResponse
            {
                Items = results,
                Message = results.Count == 0 ? "В Steam ничего не найдено. Попробуйте английское название." : null
            };
        }
        catch
        {
            return new PosterSearchResponse { Message = "Не удалось подключиться к Steam." };
        }
    }

    private async Task<PosterSearchResponse> SearchMoviesAsync(string query)
    {
        var apiKey = Environment.GetEnvironmentVariable("TMDB_API_KEY")
            ?? _config["PosterLookup:TmdbApiKey"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new PosterSearchResponse
            {
                Message = "Для автопоиска фильмов добавьте переменную окружения TMDB_API_KEY (бесплатный ключ на themoviedb.org)."
            };
        }

        var results = new List<PosterSearchResult>();
        try
        {
            var url = $"https://api.themoviedb.org/3/search/movie?api_key={Uri.EscapeDataString(apiKey.Trim())}&language=ru-RU&include_adult=false&query={Uri.EscapeDataString(query)}";
            using var resp = await _httpClient.GetAsync(url);
            if (!resp.IsSuccessStatusCode)
            {
                return new PosterSearchResponse { Message = "TMDB вернул ошибку. Проверьте TMDB_API_KEY." };
            }

            await using var stream = await resp.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);
            if (doc.RootElement.TryGetProperty("results", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    if (!item.TryGetProperty("poster_path", out var pEl) || pEl.ValueKind != JsonValueKind.String) continue;
                    var posterPath = pEl.GetString();
                    if (string.IsNullOrWhiteSpace(posterPath)) continue;

                    var title = item.TryGetProperty("title", out var tEl) ? tEl.GetString() ?? query : query;
                    int? year = null;
                    if (item.TryGetProperty("release_date", out var dEl) && dEl.ValueKind == JsonValueKind.String)
                    {
                        var dateStr = dEl.GetString();
                        if (!string.IsNullOrEmpty(dateStr) && dateStr.Length >= 4 && int.TryParse(dateStr[..4], out var parsedYear))
                        {
                            year = parsedYear;
                        }
                    }

                    results.Add(new PosterSearchResult
                    {
                        Title = title,
                        Year = year,
                        PosterUrl = $"https://image.tmdb.org/t/p/w500{posterPath}",
                        Source = "TMDB"
                    });

                    if (results.Count >= 6) break;
                }
            }

            return new PosterSearchResponse
            {
                Items = results,
                Message = results.Count == 0 ? "В TMDB ничего не найдено. Попробуйте оригинальное название." : null
            };
        }
        catch
        {
            return new PosterSearchResponse { Message = "Не удалось подключиться к TMDB." };
        }
    }
}
