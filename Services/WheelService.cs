using System.Text.Json;
using MediaReviewsPortal.Models;
using MediaReviewsPortal.Repositories;

namespace MediaReviewsPortal.Services;

public interface IWheelService
{
    Task<WheelItem> SpinAsync(string type, string? genre, string source, Guid? folderId, Guid? userId, IReadOnlyCollection<string>? excludeTitles = null);
}

public class WheelService : IWheelService
{
    private const string KinopoiskProxyUrl = "https://autumn-meadow-ed8a.alexmilushkin100.workers.dev";

    private readonly IMediaRepository _mediaRepo;
    private readonly IGroupRepository _groupRepo;
    private readonly HttpClient _httpClient;

    public WheelService(
        IMediaRepository mediaRepo,
        IGroupRepository groupRepo,
        HttpClient httpClient)
    {
        _mediaRepo = mediaRepo;
        _groupRepo = groupRepo;
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromMilliseconds(2500);
    }

    public async Task<WheelItem> SpinAsync(
        string type,
        string? genre,
        string source,
        Guid? folderId,
        Guid? userId,
        IReadOnlyCollection<string>? excludeTitles = null)
    {
        var cleanGenre = string.IsNullOrWhiteSpace(genre) || genre.Equals("all", StringComparison.OrdinalIgnoreCase)
            ? null
            : genre.Trim();

        var excluded = new HashSet<string>(excludeTitles ?? [], StringComparer.OrdinalIgnoreCase);

        if (source.Equals("folder", StringComparison.OrdinalIgnoreCase) && folderId.HasValue && userId.HasValue)
        {
            var folderItem = await _groupRepo.GetRandomFromFolderAsync(folderId.Value, userId.Value);
            if (folderItem != null) return folderItem;
        }

        if (source.Equals("portal", StringComparison.OrdinalIgnoreCase))
        {
            var mediaType = type.Equals("Game", StringComparison.OrdinalIgnoreCase) ? "Game" : "Movie";
            var catalog = await _mediaRepo.GetCatalogAsync(mediaType, userId, genre: cleanGenre);
            if (catalog.Count > 0)
            {
                var fresh = catalog.Where(x => !excluded.Contains(x.Title)).ToList();
                var pool = fresh.Count > 0 ? fresh : catalog;
                var picked = pool[Random.Shared.Next(pool.Count)];

                return new WheelItem
                {
                    MediaItemId = picked.Id,
                    Title = picked.Title,
                    Year = picked.ReleaseYear,
                    Genres = picked.Genres,
                    Rating = picked.AverageRating,
                    Description = string.IsNullOrWhiteSpace(picked.LatestReviewSnippet)
                        ? "Тайтл из каталога портала."
                        : picked.LatestReviewSnippet,
                    PosterUrl = picked.PosterUrl,
                    Link = $"/Media/Details/{picked.Id}",
                    Type = picked.MediaType,
                    Source = "portal"
                };
            }
        }

        if (type.Equals("Movie", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(cleanGenre, "Рофл", StringComparison.OrdinalIgnoreCase))
        {
            var kpItem = await TryFetchQualityFromKinopoiskAsync(cleanGenre, excluded);
            if (kpItem != null) return kpItem;
        }

        return GetCuratedItem(type, cleanGenre, excluded);
    }

    private async Task<WheelItem?> TryFetchQualityFromKinopoiskAsync(string? genre, HashSet<string> excluded)
    {
        var tasks = Enumerable.Range(0, 3)
            .Select(_ => FetchSingleQualityMovieAsync(genre, excluded))
            .ToArray();

        var results = await Task.WhenAll(tasks);
        return results.FirstOrDefault(x => x != null);
    }

    private async Task<WheelItem?> FetchSingleQualityMovieAsync(string? genre, HashSet<string> excluded)
    {
        try
        {
            var url = KinopoiskProxyUrl;
            if (!string.IsNullOrWhiteSpace(genre))
            {
                url += $"?genre={Uri.EscapeDataString(genre.ToLowerInvariant())}";
            }

            using var resp = await _httpClient.GetAsync(url);
            if (!resp.IsSuccessStatusCode) return null;

            var json = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var itemType = root.TryGetProperty("type", out var tEl) ? tEl.GetString() : null;
            if (itemType != "movie" && itemType != "cartoon") return null;

            var title = root.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(title) || excluded.Contains(title)) return null;

            if (root.TryGetProperty("movieLength", out var lenEl) && lenEl.ValueKind == JsonValueKind.Number && lenEl.GetInt32() < 60)
                return null;

            double kpRating = 0;
            double imdbRating = 0;
            if (root.TryGetProperty("rating", out var rObj) && rObj.ValueKind == JsonValueKind.Object)
            {
                if (rObj.TryGetProperty("kp", out var kpEl) && kpEl.ValueKind == JsonValueKind.Number)
                    kpRating = kpEl.GetDouble();
                if (rObj.TryGetProperty("imdb", out var imEl) && imEl.ValueKind == JsonValueKind.Number)
                    imdbRating = imEl.GetDouble();
            }

            var bestRating = Math.Max(kpRating, imdbRating);
            if (bestRating < 6.8) return null;

            int kpVotes = 0;
            int imdbVotes = 0;
            if (root.TryGetProperty("votes", out var vObj) && vObj.ValueKind == JsonValueKind.Object)
            {
                if (vObj.TryGetProperty("kp", out var kvEl) && kvEl.ValueKind == JsonValueKind.Number)
                    kpVotes = kvEl.GetInt32();
                if (vObj.TryGetProperty("imdb", out var ivEl) && ivEl.ValueKind == JsonValueKind.Number)
                    imdbVotes = ivEl.GetInt32();
            }

            if (Math.Max(kpVotes, imdbVotes) < 15000) return null;

            string? posterUrl = null;
            if (root.TryGetProperty("poster", out var pObj) && pObj.ValueKind == JsonValueKind.Object)
            {
                if (pObj.TryGetProperty("url", out var pu) && !string.IsNullOrWhiteSpace(pu.GetString()))
                    posterUrl = pu.GetString();
                else if (pObj.TryGetProperty("previewUrl", out var ppu) && !string.IsNullOrWhiteSpace(ppu.GetString()))
                    posterUrl = ppu.GetString();
            }
            if (string.IsNullOrWhiteSpace(posterUrl)) return null;

            int? year = root.TryGetProperty("year", out var yEl) && yEl.ValueKind == JsonValueKind.Number
                ? yEl.GetInt32()
                : null;
            if (year is < 1975) return null;

            var genres = new List<string>();
            if (root.TryGetProperty("genres", out var gArr) && gArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var g in gArr.EnumerateArray())
                {
                    if (g.TryGetProperty("name", out var gName) && !string.IsNullOrWhiteSpace(gName.GetString()))
                        genres.Add(gName.GetString()!);
                }
            }

            var desc = root.TryGetProperty("description", out var dEl) ? dEl.GetString() : null;
            var kpId = root.TryGetProperty("id", out var idEl) ? idEl.ToString() : null;

            return new WheelItem
            {
                Title = title,
                Year = year,
                Genres = genres,
                Rating = Math.Round(kpRating > 0 ? kpRating : bestRating, 1),
                Description = string.IsNullOrWhiteSpace(desc) ? "Проверенный фильм с высоким рейтингом." : desc,
                PosterUrl = posterUrl,
                Link = string.IsNullOrWhiteSpace(kpId) ? null : $"https://www.kinopoisk.ru/film/{kpId}/",
                Type = "Movie",
                Source = "curated"
            };
        }
        catch
        {
            return null;
        }
    }

    private static WheelItem GetCuratedItem(string type, string? genre, HashSet<string> excluded)
    {
        var isGame = type.Equals("Game", StringComparison.OrdinalIgnoreCase);
        var pool = isGame ? CuratedGames : CuratedMovies;

        if (!string.IsNullOrWhiteSpace(genre))
        {
            var matched = pool.Where(x => x.Genres.Any(g => g.Contains(genre, StringComparison.OrdinalIgnoreCase))).ToList();
            if (matched.Count > 0) pool = matched;
        }

        var fresh = pool.Where(x => !excluded.Contains(x.Title)).ToList();
        var candidates = fresh.Count > 0 ? fresh : pool;
        return candidates[Random.Shared.Next(candidates.Count)];
    }

    private static WheelItem Game(string title, int year, string[] genres, double rating, int steamAppId, string desc) => new()
    {
        Title = title,
        Year = year,
        Genres = [.. genres],
        Rating = rating,
        Description = desc,
        PosterUrl = $"https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/{steamAppId}/header.jpg",
        Link = $"https://store.steampowered.com/app/{steamAppId}/",
        Type = "Game"
    };

    private static readonly List<WheelItem> CuratedMovies =
    [
        new() { Title = "Интерстеллар", Year = 2014, Genres = ["Фантастика", "Драма", "Приключения"], Rating = 8.6, Description = "Экспедиция сквозь червоточину в поисках нового дома для человечества.", Link = "https://www.kinopoisk.ru/film/258687/", Type = "Movie" },
        new() { Title = "Криминальное чтиво", Year = 1994, Genres = ["Триллер", "Комедия", "Боевик"], Rating = 8.7, Description = "Переплетающиеся истории гангстеров, боксёра и грабителей в Лос-Анджелесе.", Link = "https://www.kinopoisk.ru/film/342/", Type = "Movie" },
        new() { Title = "Бойцовский клуб", Year = 1999, Genres = ["Триллер", "Драма"], Rating = 8.7, Description = "Офисный клерк и загадочный Тайлер Дёрден создают подпольный клуб.", Link = "https://www.kinopoisk.ru/film/361/", Type = "Movie" },
        new() { Title = "Джентльмены", Year = 2019, Genres = ["Комедия", "Боевик"], Rating = 8.6, Description = "Хитроумная криминальная партия вокруг продажи нелегальной империи в Лондоне.", Link = "https://www.kinopoisk.ru/film/1143242/", Type = "Movie" },
        new() { Title = "Остров проклятых", Year = 2010, Genres = ["Детектив", "Триллер", "Драма"], Rating = 8.5, Description = "Расследование исчезновения пациентки в закрытой психиатрической клинике.", Link = "https://www.kinopoisk.ru/film/397667/", Type = "Movie" },
        new() { Title = "Унесённые призраками", Year = 2001, Genres = ["Мультфильм", "Приключения", "Фэнтези"], Rating = 8.5, Description = "Девочка Тихиро попадает в мир духов и должна спасти своих родителей.", Link = "https://www.kinopoisk.ru/film/370/", Type = "Movie" },
        new() { Title = "1+1", Year = 2011, Genres = ["Комедия", "Драма"], Rating = 8.8, Description = "История дружбы богатого аристократа и парня из пригорода.", Link = "https://www.kinopoisk.ru/film/535341/", Type = "Movie" },
        new() { Title = "Сияние", Year = 1980, Genres = ["Ужасы", "Триллер", "Драма"], Rating = 7.8, Description = "Зимняя изоляция в отеле «Оверлук» сводит с ума писателя Джека Торренса.", Link = "https://www.kinopoisk.ru/film/409/", Type = "Movie" },
        new() { Title = "Начало", Year = 2010, Genres = ["Фантастика", "Боевик", "Триллер"], Rating = 8.7, Description = "Специалист по проникновению в сны получает задание внедрить идею.", Link = "https://www.kinopoisk.ru/film/447301/", Type = "Movie" },
        new() { Title = "Матрица", Year = 1999, Genres = ["Фантастика", "Боевик"], Rating = 8.5, Description = "Хакер Нео узнаёт, что привычный мир — цифровая симуляция.", Link = "https://www.kinopoisk.ru/film/301/", Type = "Movie" },
        new() { Title = "Зелёная миля", Year = 1999, Genres = ["Драма", "Фэнтези"], Rating = 9.1, Description = "Драматичная история о необычном заключённом с даром исцеления.", Link = "https://www.kinopoisk.ru/film/435/", Type = "Movie" },
        new() { Title = "Побег из Шоушенка", Year = 1994, Genres = ["Драма"], Rating = 9.1, Description = "Банкир Энди Дюфрейн несправедливо осуждён и планирует дерзкий побег.", Link = "https://www.kinopoisk.ru/film/326/", Type = "Movie" },
        new() { Title = "Большой куш", Year = 2000, Genres = ["Комедия", "Боевик"], Rating = 8.6, Description = "Охота за украденным алмазом сталкивает боксёров, гангстеров и аферистов.", Link = "https://www.kinopoisk.ru/film/526/", Type = "Movie" },
        new() { Title = "Безумный Макс: Дорога ярости", Year = 2015, Genres = ["Боевик", "Фантастика", "Приключения"], Rating = 7.8, Description = "Беспрерывная погоня через постапокалиптическую пустошь.", Link = "https://www.kinopoisk.ru/film/453406/", Type = "Movie" },
        new() { Title = "Одержимость", Year = 2013, Genres = ["Драма"], Rating = 8.4, Description = "Молодой барабанщик сталкивается с беспощадными методами гениального дирижёра.", Link = "https://www.kinopoisk.ru/film/725190/", Type = "Movie" },
        new() { Title = "Паразиты", Year = 2019, Genres = ["Триллер", "Драма", "Комедия"], Rating = 8.0, Description = "Бедная семья постепенно внедряется в дом состоятельных работодателей.", Link = "https://www.kinopoisk.ru/film/1043758/", Type = "Movie" },
        new() { Title = "Достать ножи", Year = 2019, Genres = ["Детектив", "Комедия", "Драма"], Rating = 8.1, Description = "Эксцентричный детектив расследует загадочную смерть автора криминальных романов.", Link = "https://www.kinopoisk.ru/film/1188529/", Type = "Movie" },
        new() { Title = "Брат", Year = 1997, Genres = ["Боевик", "Драма"], Rating = 8.3, Description = "Данила Багров приезжает в Петербург 90-х и ввязывается в уличные разборки.", Link = "https://www.kinopoisk.ru/film/41519/", Type = "Movie" },
        new() { Title = "Большой Лебовски", Year = 1998, Genres = ["Комедия", "Рофл"], Rating = 7.9, Description = "Чувак просто хотел вернуть свой ковёр, который задавал тон всей комнате.", Link = "https://www.kinopoisk.ru/film/555/", Type = "Movie" },
        new() { Title = "Реальные упыри", Year = 2014, Genres = ["Комедия", "Ужасы", "Рофл"], Rating = 7.5, Description = "Псевдодокументалка о соседской жизни древних вампиров в современном городе.", Link = "https://www.kinopoisk.ru/film/818981/", Type = "Movie" },
        new() { Title = "Семь", Year = 1995, Genres = ["Триллер", "Детектив"], Rating = 8.3, Description = "Два детектива идут по следу серийного убийцы, использующего семь смертных грехов.", Link = "https://www.kinopoisk.ru/film/377/", Type = "Movie" },
        new() { Title = "Бегущий по лезвию 2049", Year = 2017, Genres = ["Фантастика", "Триллер", "Детектив"], Rating = 7.8, Description = "Офицер Кей раскрывает тайну, способную перевернуть остатки общества.", Link = "https://www.kinopoisk.ru/film/589290/", Type = "Movie" },
        new() { Title = "Дюна: Часть вторая", Year = 2024, Genres = ["Фантастика", "Приключения", "Боевик"], Rating = 8.2, Description = "Пол Атрейдес объединяется с фрименами на Арракисе.", Link = "https://www.kinopoisk.ru/film/4540126/", Type = "Movie" },
        new() { Title = "Властелин колец: Братство Кольца", Year = 2001, Genres = ["Фэнтези", "Приключения"], Rating = 8.6, Description = "Отряд отправляется к Роковой горе, чтобы уничтожить Кольцо Всевластья.", Link = "https://www.kinopoisk.ru/film/328/", Type = "Movie" },
        new() { Title = "Ла-Ла Ленд", Year = 2016, Genres = ["Мелодрама", "Драма", "Комедия"], Rating = 8.0, Description = "История любви джазового пианиста и начинающей актрисы в Лос-Анджелесе.", Link = "https://www.kinopoisk.ru/film/841081/", Type = "Movie" },
        new() { Title = "Вечное сияние чистого разума", Year = 2004, Genres = ["Мелодрама", "Фантастика", "Драма"], Rating = 8.0, Description = "Джоэл и Клементина решают стереть воспоминания друг о друге.", Link = "https://www.kinopoisk.ru/film/5492/", Type = "Movie" },
        new() { Title = "Нечто", Year = 1982, Genres = ["Ужасы", "Фантастика", "Триллер"], Rating = 7.9, Description = "Полярники на антарктической станции сталкиваются с инопланетным организмом-мимиком.", Link = "https://www.kinopoisk.ru/film/8374/", Type = "Movie" },
        new() { Title = "Прочь", Year = 2017, Genres = ["Ужасы", "Триллер", "Детектив"], Rating = 7.2, Description = "Поездка к родителям девушки оборачивается жутким заговором.", Link = "https://www.kinopoisk.ru/film/961715/", Type = "Movie" },
        new() { Title = "Человек-паук: Паутина вселенных", Year = 2023, Genres = ["Мультфильм", "Боевик", "Приключения"], Rating = 8.4, Description = "Майлз Моралес пересекает мультивселенную и сталкивается с обществом Пауков.", Link = "https://www.kinopoisk.ru/film/1219147/", Type = "Movie" },
        new() { Title = "Клаус", Year = 2019, Genres = ["Мультфильм", "Комедия", "Приключения"], Rating = 8.7, Description = "Ленивый почтальон на крайнем севере знакомится с загадочным мастером игрушек.", Link = "https://www.kinopoisk.ru/film/957887/", Type = "Movie" },
        new() { Title = "Фри-соло", Year = 2018, Genres = ["Документальный"], Rating = 7.9, Description = "Алекс Хоннольд готовится покорить отвесную скалу Эль-Капитан без страховки.", Link = "https://www.kinopoisk.ru/film/1184567/", Type = "Movie" },
        new() { Title = "Тёмный рыцарь", Year = 2008, Genres = ["Боевик", "Триллер", "Драма"], Rating = 8.5, Description = "Бэтмен противостоит хаотичному гению Джокеру на улицах Готэма.", Link = "https://www.kinopoisk.ru/film/111543/", Type = "Movie" },
        new() { Title = "Отступники", Year = 2006, Genres = ["Триллер", "Драма", "Детектив"], Rating = 8.5, Description = "Двойная игра полицейского под прикрытием и крота мафии в Бостоне.", Link = "https://www.kinopoisk.ru/film/81314/", Type = "Movie" },
        new() { Title = "Олдбой", Year = 2003, Genres = ["Триллер", "Детектив", "Драма"], Rating = 8.1, Description = "Мужчина 15 лет провёл в заточении без объяснений и внезапно получает свободу.", Link = "https://www.kinopoisk.ru/film/75871/", Type = "Movie" },
        new() { Title = "Гранд Будапешт", Year = 2014, Genres = ["Комедия", "Приключения", "Детектив"], Rating = 7.9, Description = "Приключения консьержа Густава и портье Зеро в вымышленной Зубровке.", Link = "https://www.kinopoisk.ru/film/683999/", Type = "Movie" },
        new() { Title = "Престиж", Year = 2006, Genres = ["Детектив", "Триллер", "Фантастика"], Rating = 8.5, Description = "Смертельное соперничество двух иллюзионистов в викторианском Лондоне.", Link = "https://www.kinopoisk.ru/film/195334/", Type = "Movie" },
        new() { Title = "Славные парни", Year = 2016, Genres = ["Комедия", "Детектив", "Боевик"], Rating = 7.3, Description = "Охранник и частный сыщик расследуют запутанное дело в Лос-Анджелесе 70-х.", Link = "https://www.kinopoisk.ru/film/841152/", Type = "Movie" },
        new() { Title = "Волк с Уолл-стрит", Year = 2013, Genres = ["Комедия", "Драма"], Rating = 8.0, Description = "Безумный взлёт и падение брокера Джордана Белфорта.", Link = "https://www.kinopoisk.ru/film/462682/", Type = "Movie" },
        new() { Title = "Джон Уик", Year = 2014, Genres = ["Боевик", "Триллер"], Rating = 7.0, Description = "Бывший наёмный убийца выходит из отставки, чтобы отомстить.", Link = "https://www.kinopoisk.ru/film/762738/", Type = "Movie" },
        new() { Title = "Солдаты неудачи", Year = 2008, Genres = ["Комедия", "Боевик", "Рофл"], Rating = 6.9, Description = "Актёры на съёмках военного блокбастера попадают в настоящие джунгли.", Link = "https://www.kinopoisk.ru/film/279124/", Type = "Movie" }
    ];

    private static readonly List<WheelItem> CuratedGames =
    [
        Game("Ведьмак 3: Дикая Охота", 2015, ["RPG", "Приключения", "Экшен"], 9.4, 292030, "Огромный фэнтезийный мир и нелинейные квесты в роли Геральта."),
        Game("Red Dead Redemption 2", 2018, ["Экшен", "Приключения"], 9.5, 1174180, "История банды Ван дер Линде на закате эпохи Дикого Запада."),
        Game("Elden Ring", 2022, ["RPG", "Экшен", "Хоррор"], 9.2, 1245620, "Открытый мир Междуземья и сложнейшие боссы от FromSoftware."),
        Game("Baldur's Gate 3", 2023, ["RPG", "Стратегия", "Приключения"], 9.6, 1086940, "Масштабная партийная RPG по правилам D&D с огромной свободой."),
        Game("Cyberpunk 2077", 2020, ["RPG", "Экшен"], 8.8, 1091500, "Наёмник Ви в футуристическом мегаполисе Найт-Сити."),
        Game("The Elder Scrolls V: Skyrim", 2011, ["RPG", "Приключения"], 9.3, 489830, "Легендарная северная провинция Тамриэля и сотни подземелий."),
        Game("Fallout: New Vegas", 2010, ["RPG", "Экшен"], 9.2, 22380, "Культовая постапокалиптическая RPG в пустоши Мохаве."),
        Game("Mass Effect Legendary Edition", 2021, ["RPG", "Экшен"], 9.3, 1328670, "Эпическая космическая трилогия капитана Шепарда."),
        Game("Kingdom Come: Deliverance", 2018, ["RPG", "Приключения"], 8.7, 379430, "Реалистичная средневековая RPG в Богемии без магии."),
        Game("Divinity: Original Sin 2", 2017, ["RPG", "Стратегия"], 9.3, 435150, "Тактическая партийная RPG с кооперативом и реакцией окружения."),
        Game("Disco Elysium", 2019, ["RPG"], 9.2, 632470, "Детективная RPG с гениальными диалогами и внутренними голосами."),
        Game("Hades", 2020, ["Экшен", "RPG"], 9.3, 1145360, "Динамичный рогалик о побеге принца Загрея из Подземного мира."),
        Game("Hades II", 2024, ["Экшен", "RPG"], 9.1, 1145350, "Продолжение культового рогалика с новой героиней Мелиноей."),
        Game("Sekiro: Shadows Die Twice", 2019, ["Экшен", "Приключения"], 9.3, 814380, "Безупречная боевая система на парированиях в Японии эпохи Сэнгоку."),
        Game("Dark Souls III", 2016, ["Экшен", "RPG"], 9.1, 374320, "Мрачное тёмное фэнтези с культовыми боссами и лором."),
        Game("God of War", 2022, ["Экшен", "Приключения"], 9.4, 1593500, "Путешествие Кратоса и Атрея по суровым землям скандинавских богов."),
        Game("The Last of Us Part I", 2023, ["Экшен", "Приключения", "Хоррор"], 9.0, 1888930, "Трогательная история выживания Джоэла и Элли."),
        Game("Grand Theft Auto V", 2015, ["Экшен", "Гонки"], 9.0, 271590, "Криминальный мегаполис Лос-Сантос с тремя главными героями."),
        Game("Half-Life 2", 2004, ["Экшен", "Приключения"], 9.6, 220, "Легендарный шутер с гравипушкой в захваченном Сити-17."),
        Game("BioShock Infinite", 2013, ["Экшен", "Приключения"], 9.0, 8870, "Стремительный шутер в парящем над облаками городе Колумбия."),
        Game("Metro Exodus", 2019, ["Экшен", "Хоррор", "Приключения"], 8.9, 412020, "Путешествие на поезде «Аврора» через постапокалиптическую Россию."),
        Game("DOOM Eternal", 2020, ["Экшен"], 9.0, 782330, "Ураганный шутер с невероятной динамикой и метал-саундтреком."),
        Game("Dishonored", 2012, ["Экшен", "Приключения"], 9.1, 205100, "Стелс-экшен про месть в мрачном стимпанк-городе Дануолл."),
        Game("Control", 2020, ["Экшен", "Приключения"], 8.6, 870780, "Сверхъестественный экшен в таинственном Федеральном бюро контроля."),
        Game("Hollow Knight", 2017, ["Платформер", "Приключения", "Экшен"], 9.1, 367520, "Атмосферная метроидвания в заброшенном подземном королевстве."),
        Game("Celeste", 2018, ["Платформер", "Приключения"], 9.0, 504230, "Хардкорный и трогательный платформер о восхождении на гору."),
        Game("Ori and the Will of the Wisps", 2020, ["Платформер", "Приключения"], 9.3, 1057090, "Невероятно красивая и эмоциональная метроидвания."),
        Game("Cuphead", 2017, ["Платформер", "Экшен"], 9.0, 268910, "Стильный босс-раш в эстетике мультфильмов 1930-х годов."),
        Game("Dead Cells", 2018, ["Платформер", "Экшен"], 9.0, 588650, "Молниеносный рогалик-метроидвания с сотнями видов оружия."),
        Game("It Takes Two", 2021, ["Платформер", "Приключения", "Головоломка"], 9.3, 1426210, "Лучшее кооперативное приключение для двоих."),
        Game("Portal 2", 2011, ["Головоломка", "Рофл"], 9.4, 620, "Эталон физических головоломок и чёрного юмора GLaDOS."),
        Game("The Talos Principle 2", 2023, ["Головоломка", "Приключения"], 9.0, 835960, "Философская головоломка от первого лица в мире роботов."),
        Game("Outer Wilds", 2019, ["Головоломка", "Приключения"], 9.4, 753640, "Исследование солнечной системы во временной петле 22 минуты."),
        Game("The Witness", 2016, ["Головоломка", "Приключения"], 8.5, 210970, "Остров с сотнями лабиринтов и головоломок без слов."),
        Game("Superliminal", 2020, ["Головоломка", "Рофл"], 8.6, 1049410, "Головоломка, в которой перспектива меняет реальный размер предметов."),
        Game("Inscryption", 2021, ["Головоломка", "Хоррор", "Стратегия"], 9.1, 1092790, "Мрачный карточный рогалик с психологическим триллером."),
        Game("Silent Hill 2 Remake", 2024, ["Хоррор", "Приключения"], 8.9, 2124490, "Психологический сурвайвал-хоррор в туманном городе Сайлент Хилл."),
        Game("Resident Evil 4 Remake", 2023, ["Хоррор", "Экшен"], 9.2, 2050650, "Леон Кеннеди отправляется в испанскую деревню спасать дочь президента."),
        Game("Resident Evil 2 Remake", 2019, ["Хоррор", "Экшен"], 9.1, 883710, "Выживание в полицейском участке Раккун-Сити."),
        Game("Alien: Isolation", 2014, ["Хоррор", "Приключения"], 8.7, 214490, "Напряжённое выживание на космической станции против умного Чужого."),
        Game("Outlast", 2013, ["Хоррор"], 8.4, 238320, "Журналист с видеокамерой оказывается в заброшенной лечебнице."),
        Game("Phasmophobia", 2020, ["Хоррор", "Рофл"], 8.6, 739630, "Кооперативная охота за призраками вчетвером с голосовым чатом."),
        Game("Subnautica", 2018, ["Приключения", "Хоррор", "Симулятор"], 9.2, 264710, "Выживание в безбрежном океане чужой планеты."),
        Game("Civilization VI", 2016, ["Стратегия", "Симулятор"], 8.5, 289070, "Пошаговая глобальная стратегия «ещё один ход до утра»."),
        Game("XCOM 2", 2016, ["Стратегия"], 8.8, 268500, "Тактические бои сопротивления против инопланетной оккупации."),
        Game("Factorio", 2020, ["Стратегия", "Симулятор"], 9.5, 427520, "Строительство автоматизированных заводов на враждебной планете."),
        Game("Frostpunk", 2018, ["Стратегия", "Симулятор"], 8.8, 323190, "Управление последним городом человечества в условиях вечной мерзлоты."),
        Game("Total War: WARHAMMER III", 2022, ["Стратегия"], 8.4, 1142710, "Глобальные фэнтезийные кампании и битвы тысячных армий."),
        Game("Hearts of Iron IV", 2016, ["Стратегия"], 8.8, 394360, "Глобальная военно-политическая стратегия Второй мировой войны."),
        Game("Slay the Spire", 2019, ["Стратегия", "RPG"], 9.3, 646570, "Эталонный карточный рогалик с бесконечной реиграбельностью."),
        Game("Forza Horizon 5", 2021, ["Гонки", "Симулятор"], 8.8, 1551360, "Автомобильный фестиваль в открытом мире солнечной Мексики."),
        Game("DiRT Rally 2.0", 2019, ["Гонки", "Симулятор", "Спорт"], 8.6, 690790, "Хардкорный раллийный автосимулятор по гравию, льду и асфальту."),
        Game("Need for Speed Heat", 2019, ["Гонки", "Экшен"], 8.1, 1222680, "Ночные уличные гонки и погони от полиции в Палм-Сити."),
        Game("Assetto Corsa", 2014, ["Гонки", "Симулятор"], 8.7, 244210, "Реалистичный кольцевой автосимулятор с огромной базой модов."),
        Game("Rocket League", 2015, ["Спорт", "Гонки", "Экшен"], 8.5, 252950, "Футбол на реактивных автомобилях с невероятной физикой."),
        Game("Tony Hawk's Pro Skater 1+2", 2020, ["Спорт", "Экшен"], 8.8, 2395210, "Культовый аркадный скейтбординг под панк-рок саундтрек."),
        Game("Euro Truck Simulator 2", 2012, ["Симулятор", "Гонки"], 8.7, 227300, "Медитативные грузоперевозки по дорогам Европы."),
        Game("Stardew Valley", 2016, ["Симулятор", "RPG"], 9.3, 413150, "Уютный симулятор фермы, рыбалки и жизни в городке Пеликан."),
        Game("Valheim", 2021, ["Приключения", "Симулятор"], 8.8, 892970, "Кооперативное выживание викингов в процедурном мире."),
        Game("Deep Rock Galactic", 2020, ["Экшен", "Рофл"], 9.3, 548430, "Кооператив для 4 дворфов-шахтёров в разрушаемых пещерах."),
        Game("Left 4 Dead 2", 2009, ["Экшен", "Хоррор", "Рофл"], 9.4, 550, "Классический кооперативный зомби-шутер на четверых."),
        Game("Goat Simulator 3", 2022, ["Рофл", "Симулятор"], 8.0, 853820, "Безумная кооперативная песочница с разрушениями и абсурдом."),
        Game("Lethal Company", 2023, ["Рофл", "Хоррор"], 8.9, 1966720, "Кооп-хоррор про сбор металлолома на жутких лунах."),
        Game("Helldivers 2", 2024, ["Экшен", "Рофл"], 8.8, 553850, "Кооперативный шутер про битвы с жуками и автоматонами."),
        Game("Human: Fall Flat", 2016, ["Рофл", "Головоломка", "Платформер"], 8.6, 477160, "Физическая кооп-головоломка про неуклюжих человечков."),
        Game("Garry's Mod", 2006, ["Рофл", "Симулятор"], 9.0, 4000, "Безграничная физическая песочница с тысячами режимов.")
    ];
}
