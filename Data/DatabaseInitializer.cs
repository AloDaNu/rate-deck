using System.Text.Json;
using MediaReviewsPortal.Services;
using Npgsql;

namespace MediaReviewsPortal.Data;

public class DatabaseInitializer
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(
        IDbConnectionFactory dbFactory,
        IWebHostEnvironment env,
        ILogger<DatabaseInitializer> logger)
    {
        _dbFactory = dbFactory;
        _env = env;
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();

        var schemaPath = Path.Combine(_env.ContentRootPath, "Data", "schema.sql");
        if (File.Exists(schemaPath))
        {
            var ddl = await File.ReadAllTextAsync(schemaPath);
            await using var cmd = new NpgsqlCommand(ddl, conn);
            await cmd.ExecuteNonQueryAsync();
        }

        await using var checkCmd = new NpgsqlCommand("SELECT COUNT(*) FROM users;", conn);
        var usersCount = Convert.ToInt64(await checkCmd.ExecuteScalarAsync());
        if (usersCount > 0)
        {
            _logger.LogInformation("База данных PostgreSQL уже инициализирована ({UsersCount} пользователей).", usersCount);
            await MergeDuplicateMediaItemsAsync(conn);
            return;
        }

        _logger.LogInformation("Первичное заполнение базы данных PostgreSQL через ADO.NET...");
        await SeedAllAsync(conn);
        await MergeDuplicateMediaItemsAsync(conn);
    }

    private async Task MergeDuplicateMediaItemsAsync(NpgsqlConnection conn)
    {
        var items = new List<(Guid Id, string Title, string MediaType, string? PosterUrl, DateTime CreatedAt)>();
        const string loadSql = "SELECT id, title, media_type, poster_url, created_at FROM media_items ORDER BY created_at ASC;";
        await using (var cmd = new NpgsqlCommand(loadSql, conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                items.Add((
                    reader.GetGuid(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3),
                    reader.GetDateTime(4)
                ));
            }
        }

        static string NormalizeTitle(string title)
        {
            var norm = title.Trim().ToLowerInvariant();
            if (norm == "k-pop demon hunters") return "kpop охотницы на демонов";
            return string.Join(' ', norm.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        static int PosterScore(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return 0;
            if (url.Contains("600x900", StringComparison.OrdinalIgnoreCase)) return 5;
            if (url.Contains("kinopoisk", StringComparison.OrdinalIgnoreCase)) return 4;
            if (url.Contains("m.media-amazon", StringComparison.OrdinalIgnoreCase)) return 4;
            if (url.Contains("steamstatic", StringComparison.OrdinalIgnoreCase)) return 4;
            if (url.Contains("kinorium", StringComparison.OrdinalIgnoreCase)) return 3;
            return 1;
        }

        var duplicateGroups = items
            .GroupBy(x => (x.MediaType, Key: NormalizeTitle(x.Title)))
            .Where(g => g.Count() > 1)
            .ToList();

        if (duplicateGroups.Count == 0) return;

        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            var mergedCount = 0;
            foreach (var group in duplicateGroups)
            {
                var ordered = group
                    .OrderByDescending(x => PosterScore(x.PosterUrl))
                    .ThenBy(x => x.CreatedAt)
                    .ToList();

                var canonical = ordered[0];
                foreach (var dup in ordered.Skip(1))
                {
                    await using (var cmd = new NpgsqlCommand(@"
                        INSERT INTO media_genres (media_item_id, genre_id)
                        SELECT @targetId, genre_id FROM media_genres WHERE media_item_id = @dupId
                        ON CONFLICT DO NOTHING;", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("targetId", canonical.Id);
                        cmd.Parameters.AddWithValue("dupId", dup.Id);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    await using (var cmd = new NpgsqlCommand(@"
                        INSERT INTO folder_items (folder_id, media_item_id, added_by, note, added_at)
                        SELECT folder_id, @targetId, added_by, note, added_at FROM folder_items WHERE media_item_id = @dupId
                        ON CONFLICT DO NOTHING;", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("targetId", canonical.Id);
                        cmd.Parameters.AddWithValue("dupId", dup.Id);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    await using (var cmd = new NpgsqlCommand(@"
                        UPDATE reviews SET media_item_id = @targetId
                        WHERE media_item_id = @dupId
                          AND user_id NOT IN (SELECT user_id FROM reviews WHERE media_item_id = @targetId);", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("targetId", canonical.Id);
                        cmd.Parameters.AddWithValue("dupId", dup.Id);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    await using (var cmd = new NpgsqlCommand("DELETE FROM media_items WHERE id = @dupId;", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("dupId", dup.Id);
                        await cmd.ExecuteNonQueryAsync();
                    }

                    mergedCount++;
                }
            }

            await tx.CommitAsync();
            _logger.LogInformation("Объединено дублирующихся карточек проектов: {MergedCount}.", mergedCount);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Ошибка при объединении дублирующихся карточек.");
            throw;
        }
    }

    private async Task SeedAllAsync(NpgsqlConnection conn)
    {
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            var demoHash = PasswordService.HashPassword("1234");
            var adminId = Guid.NewGuid();
            var egorId = Guid.NewGuid();
            var lehaId = Guid.NewGuid();
            var dimaId = Guid.NewGuid();
            var sidorovId = Guid.NewGuid();

            var users = new (Guid Id, string Username, string DisplayName, string Email, string Role, string Color, string Bio)[]
            {
                (adminId, "admin", "Администратор", "admin@mediareviews.local", "Admin", "#f43f5e", "Главный модератор и хранитель справочников портала."),
                (egorId, "egor", "Егор", "egor@mediareviews.local", "User", "#6366f1", "Люблю глубокие триллеры, комедии Гай Ричи и инди-симуляторы."),
                (lehaId, "leha", "Леха", "leha@mediareviews.local", "User", "#10b981", "Фанат хардкорных меха, RPG и неочевидных шедевров кино."),
                (dimaId, "dima", "Дима", "dima@mediareviews.local", "User", "#06b6d4", "Собираю лучшие тайтлы в тематические папки для выходных."),
                (sidorovId, "sidorov67", "Сидоров 67", "sidorov67@mediareviews.local", "User", "#f59e0b", "Легенда пасхалки 67 и ценитель жанра Рофл.")
            };

            const string insertUserSql = @"
                INSERT INTO users (id, username, display_name, email, password_hash, role, avatar_color, bio)
                VALUES (@id, @username, @displayName, @email, @passwordHash, @role, @color, @bio);";

            foreach (var u in users)
            {
                await using var cmd = new NpgsqlCommand(insertUserSql, conn, tx);
                cmd.Parameters.AddWithValue("id", u.Id);
                cmd.Parameters.AddWithValue("username", u.Username);
                cmd.Parameters.AddWithValue("displayName", u.DisplayName);
                cmd.Parameters.AddWithValue("email", u.Email);
                cmd.Parameters.AddWithValue("passwordHash", demoHash);
                cmd.Parameters.AddWithValue("role", u.Role);
                cmd.Parameters.AddWithValue("color", u.Color);
                cmd.Parameters.AddWithValue("bio", u.Bio);
                await cmd.ExecuteNonQueryAsync();
            }

            var movieGenres = new[]
            {
                ("Боевик", "red"), ("Комедия", "amber"), ("Драма", "violet"), ("Ужасы", "rose"),
                ("Фантастика", "cyan"), ("Триллер", "purple"), ("Мелодрама", "pink"), ("Приключения", "emerald"),
                ("Мультфильм", "orange"), ("Документальный", "slate"), ("Детектив", "indigo"), ("Фэнтези", "teal"),
                ("Рофл", "rainbow")
            };
            var gameGenres = new[]
            {
                ("Экшен", "red"), ("RPG", "purple"), ("Стратегия", "blue"), ("Хоррор", "rose"),
                ("Приключения", "emerald"), ("Гонки", "amber"), ("Спорт", "lime"), ("Платформер", "orange"),
                ("Головоломка", "cyan"), ("Симулятор", "slate"), ("Рофл", "rainbow")
            };

            var genreMap = new Dictionary<(string Name, string Type), int>();

            const string insertGenreSql = @"
                INSERT INTO genres (name, media_type, badge_color)
                VALUES (@name, @type, @color)
                RETURNING id;";

            foreach (var (name, color) in movieGenres)
            {
                await using var cmd = new NpgsqlCommand(insertGenreSql, conn, tx);
                cmd.Parameters.AddWithValue("name", name);
                cmd.Parameters.AddWithValue("type", "Movie");
                cmd.Parameters.AddWithValue("color", color);
                var id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                genreMap[(name, "Movie")] = id;
            }

            foreach (var (name, color) in gameGenres)
            {
                await using var cmd = new NpgsqlCommand(insertGenreSql, conn, tx);
                cmd.Parameters.AddWithValue("name", name);
                cmd.Parameters.AddWithValue("type", "Game");
                cmd.Parameters.AddWithValue("color", color);
                var id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                genreMap[(name, "Game")] = id;
            }

            var seededMovieIds = new List<(Guid Id, string Title, List<string> Genres, int Rating)>();
            var seededGameIds = new List<(Guid Id, string Title, List<string> Genres, int Rating)>();

            var seedPath = Path.Combine(_env.ContentRootPath, "Data", "seed.json");
            if (File.Exists(seedPath))
            {
                var json = await File.ReadAllTextAsync(seedPath);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                Guid ResolveAuthor(string? author)
                {
                    var norm = (author ?? "").Trim().ToLowerInvariant();
                    if (norm.Contains("егор")) return egorId;
                    if (norm.Contains("леха") || norm.Contains("лёха")) return lehaId;
                    if (norm.Contains("сидоров") || norm.Contains("67")) return sidorovId;
                    return dimaId;
                }

                const string insertMediaSql = @"
                    INSERT INTO media_items (id, title, media_type, origin, platforms, poster_url, release_year, created_by, created_at)
                    VALUES (@id, @title, @mediaType, @origin, @platforms, @posterUrl, @year, @createdBy, @createdAt);";

                const string insertMediaGenreSql = @"
                    INSERT INTO media_genres (media_item_id, genre_id)
                    VALUES (@mediaId, @genreId)
                    ON CONFLICT DO NOTHING;";

                const string insertReviewSql = @"
                    INSERT INTO reviews (id, media_item_id, user_id, rating, review_text, visibility, created_at, updated_at)
                    VALUES (@id, @mediaId, @userId, @rating, @reviewText, @visibility, @createdAt, @updatedAt)
                    ON CONFLICT (media_item_id, user_id) DO NOTHING;";

                if (root.TryGetProperty("movies", out var moviesArr))
                {
                    foreach (var m in moviesArr.EnumerateArray())
                    {
                        var mediaId = Guid.NewGuid();
                        var title = m.GetProperty("title").GetString()?.Trim() ?? "Фильм";
                        var origin = m.TryGetProperty("origin", out var oEl) ? (oEl.GetString() ?? "Не русский") : "Не русский";
                        var posterUrl = m.TryGetProperty("posterUrl", out var pEl) ? pEl.GetString() : null;
                        var rating = m.TryGetProperty("rating", out var rEl) ? rEl.GetInt32() : 0;
                        var reviewText = m.TryGetProperty("review", out var revEl) ? (revEl.GetString() ?? "") : "";
                        var watcher = m.TryGetProperty("watcher", out var wEl) ? wEl.GetString() : null;
                        var createdAt = m.TryGetProperty("createdAt", out var cEl) && DateTime.TryParse(cEl.GetString(), out var dt)
                            ? dt.ToUniversalTime()
                            : DateTime.UtcNow;

                        var authorId = ResolveAuthor(watcher);

                        await using (var cmd = new NpgsqlCommand(insertMediaSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("id", mediaId);
                            cmd.Parameters.AddWithValue("title", title);
                            cmd.Parameters.AddWithValue("mediaType", "Movie");
                            cmd.Parameters.AddWithValue("origin", origin);
                            cmd.Parameters.AddWithValue("platforms", Array.Empty<string>());
                            cmd.Parameters.AddWithValue("posterUrl", (object?)posterUrl ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("year", DBNull.Value);
                            cmd.Parameters.AddWithValue("createdBy", authorId);
                            cmd.Parameters.AddWithValue("createdAt", createdAt);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        var genresList = new List<string>();
                        if (m.TryGetProperty("genres", out var gArr))
                        {
                            foreach (var g in gArr.EnumerateArray())
                            {
                                var gName = g.GetString()?.Trim();
                                if (string.IsNullOrWhiteSpace(gName)) continue;
                                genresList.Add(gName);

                                if (!genreMap.TryGetValue((gName, "Movie"), out var gId))
                                {
                                    await using var gCmd = new NpgsqlCommand(insertGenreSql, conn, tx);
                                    gCmd.Parameters.AddWithValue("name", gName);
                                    gCmd.Parameters.AddWithValue("type", "Movie");
                                    gCmd.Parameters.AddWithValue("color", "indigo");
                                    gId = Convert.ToInt32(await gCmd.ExecuteScalarAsync());
                                    genreMap[(gName, "Movie")] = gId;
                                }

                                await using var mgCmd = new NpgsqlCommand(insertMediaGenreSql, conn, tx);
                                mgCmd.Parameters.AddWithValue("mediaId", mediaId);
                                mgCmd.Parameters.AddWithValue("genreId", gId);
                                await mgCmd.ExecuteNonQueryAsync();
                            }
                        }

                        await using (var rCmd = new NpgsqlCommand(insertReviewSql, conn, tx))
                        {
                            rCmd.Parameters.AddWithValue("id", Guid.NewGuid());
                            rCmd.Parameters.AddWithValue("mediaId", mediaId);
                            rCmd.Parameters.AddWithValue("userId", authorId);
                            rCmd.Parameters.AddWithValue("rating", Math.Clamp(rating, 0, 10));
                            rCmd.Parameters.AddWithValue("reviewText", reviewText);
                            rCmd.Parameters.AddWithValue("visibility", "Public");
                            rCmd.Parameters.AddWithValue("createdAt", createdAt);
                            rCmd.Parameters.AddWithValue("updatedAt", createdAt);
                            await rCmd.ExecuteNonQueryAsync();
                        }

                        seededMovieIds.Add((mediaId, title, genresList, rating));
                    }
                }

                if (root.TryGetProperty("games", out var gamesArr))
                {
                    foreach (var g in gamesArr.EnumerateArray())
                    {
                        var mediaId = Guid.NewGuid();
                        var title = g.GetProperty("title").GetString()?.Trim() ?? "Игра";
                        var posterUrl = g.TryGetProperty("posterUrl", out var pEl) ? pEl.GetString() : null;
                        var rating = g.TryGetProperty("rating", out var rEl) ? rEl.GetInt32() : 0;
                        var reviewText = g.TryGetProperty("review", out var revEl) ? (revEl.GetString() ?? "") : "";
                        var player = g.TryGetProperty("player", out var plEl) ? plEl.GetString() : null;
                        var createdAt = g.TryGetProperty("createdAt", out var cEl) && DateTime.TryParse(cEl.GetString(), out var dt)
                            ? dt.ToUniversalTime()
                            : DateTime.UtcNow;

                        var platforms = new List<string>();
                        if (g.TryGetProperty("platforms", out var platArr))
                        {
                            foreach (var p in platArr.EnumerateArray())
                            {
                                var ps = p.GetString()?.Trim();
                                if (!string.IsNullOrWhiteSpace(ps)) platforms.Add(ps);
                            }
                        }

                        var authorId = ResolveAuthor(player);

                        await using (var cmd = new NpgsqlCommand(insertMediaSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("id", mediaId);
                            cmd.Parameters.AddWithValue("title", title);
                            cmd.Parameters.AddWithValue("mediaType", "Game");
                            cmd.Parameters.AddWithValue("origin", "Не русский");
                            cmd.Parameters.AddWithValue("platforms", platforms.ToArray());
                            cmd.Parameters.AddWithValue("posterUrl", (object?)posterUrl ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("year", DBNull.Value);
                            cmd.Parameters.AddWithValue("createdBy", authorId);
                            cmd.Parameters.AddWithValue("createdAt", createdAt);
                            await cmd.ExecuteNonQueryAsync();
                        }

                        var genresList = new List<string>();
                        if (g.TryGetProperty("genres", out var gArr))
                        {
                            foreach (var ge in gArr.EnumerateArray())
                            {
                                var gName = ge.GetString()?.Trim();
                                if (string.IsNullOrWhiteSpace(gName)) continue;
                                genresList.Add(gName);

                                if (!genreMap.TryGetValue((gName, "Game"), out var gId))
                                {
                                    await using var gCmd = new NpgsqlCommand(insertGenreSql, conn, tx);
                                    gCmd.Parameters.AddWithValue("name", gName);
                                    gCmd.Parameters.AddWithValue("type", "Game");
                                    gCmd.Parameters.AddWithValue("color", "emerald");
                                    gId = Convert.ToInt32(await gCmd.ExecuteScalarAsync());
                                    genreMap[(gName, "Game")] = gId;
                                }

                                await using var mgCmd = new NpgsqlCommand(insertMediaGenreSql, conn, tx);
                                mgCmd.Parameters.AddWithValue("mediaId", mediaId);
                                mgCmd.Parameters.AddWithValue("genreId", gId);
                                await mgCmd.ExecuteNonQueryAsync();
                            }
                        }

                        await using (var rCmd = new NpgsqlCommand(insertReviewSql, conn, tx))
                        {
                            rCmd.Parameters.AddWithValue("id", Guid.NewGuid());
                            rCmd.Parameters.AddWithValue("mediaId", mediaId);
                            rCmd.Parameters.AddWithValue("userId", authorId);
                            rCmd.Parameters.AddWithValue("rating", Math.Clamp(rating, 0, 10));
                            rCmd.Parameters.AddWithValue("reviewText", reviewText);
                            rCmd.Parameters.AddWithValue("visibility", "Public");
                            rCmd.Parameters.AddWithValue("createdAt", createdAt);
                            rCmd.Parameters.AddWithValue("updatedAt", createdAt);
                            await rCmd.ExecuteNonQueryAsync();
                        }

                        seededGameIds.Add((mediaId, title, genresList, rating));
                    }
                }
            }

            var clubGroupId = Guid.NewGuid();
            var coopGroupId = Guid.NewGuid();

            const string insertGroupSql = @"
                INSERT INTO friend_groups (id, name, description, invite_code, owner_id)
                VALUES (@id, @name, @desc, @code, @ownerId);";

            await using (var cmd = new NpgsqlCommand(insertGroupSql, conn, tx))
            {
                cmd.Parameters.AddWithValue("id", clubGroupId);
                cmd.Parameters.AddWithValue("name", "Киноклуб 67");
                cmd.Parameters.AddWithValue("desc", "Главная тусовка друзей: делимся честными оценками фильмов и собираем подборки на вечер.");
                cmd.Parameters.AddWithValue("code", "KINO67");
                cmd.Parameters.AddWithValue("ownerId", egorId);
                await cmd.ExecuteNonQueryAsync();
            }

            await using (var cmd = new NpgsqlCommand(insertGroupSql, conn, tx))
            {
                cmd.Parameters.AddWithValue("id", coopGroupId);
                cmd.Parameters.AddWithValue("name", "Кооп и Хардкор");
                cmd.Parameters.AddWithValue("desc", "Игровое братство: RPG, шутеры и совместные прохождения по выходным.");
                cmd.Parameters.AddWithValue("code", "COOP99");
                cmd.Parameters.AddWithValue("ownerId", lehaId);
                await cmd.ExecuteNonQueryAsync();
            }

            const string insertMemberSql = @"
                INSERT INTO group_members (group_id, user_id, member_role)
                VALUES (@gid, @uid, @role);";

            var memberships = new[]
            {
                (clubGroupId, egorId, "Owner"),
                (clubGroupId, lehaId, "Moderator"),
                (clubGroupId, dimaId, "Member"),
                (clubGroupId, sidorovId, "Member"),
                (clubGroupId, adminId, "Member"),
                (coopGroupId, lehaId, "Owner"),
                (coopGroupId, egorId, "Member"),
                (coopGroupId, dimaId, "Member")
            };

            foreach (var (gid, uid, role) in memberships)
            {
                await using var cmd = new NpgsqlCommand(insertMemberSql, conn, tx);
                cmd.Parameters.AddWithValue("gid", gid);
                cmd.Parameters.AddWithValue("uid", uid);
                cmd.Parameters.AddWithValue("role", role);
                await cmd.ExecuteNonQueryAsync();
            }

            var folderGoldId = Guid.NewGuid();
            var folderRoflId = Guid.NewGuid();
            var folderFridayId = Guid.NewGuid();
            var folderCoopId = Guid.NewGuid();

            const string insertFolderSql = @"
                INSERT INTO group_folders (id, group_id, name, description, icon, color, created_by)
                VALUES (@id, @gid, @name, @desc, @icon, @color, @createdBy);";

            var folders = new[]
            {
                (folderGoldId, clubGroupId, "Золотая коллекция (9-10)", "Абсолютные шедевры, которые рекомендует вся группа.", "TOP", "#e8a838", egorId),
                (folderRoflId, clubGroupId, "Полный Рофл и трэш", "Фильмы для просмотра с друзьями под пиццу и шутки.", "ROFL", "#e5484d", sidorovId),
                (folderFridayId, clubGroupId, "Посмотреть в пятницу", "Отложенные кандидаты для рулетки на вечер.", "EVE", "#60a5fa", dimaId),
                (folderCoopId, coopGroupId, "Топ игр на прохождение", "Лучшие игры по оценкам участников группы.", "COOP", "#2dd4bf", lehaId)
            };

            foreach (var f in folders)
            {
                await using var cmd = new NpgsqlCommand(insertFolderSql, conn, tx);
                cmd.Parameters.AddWithValue("id", f.Item1);
                cmd.Parameters.AddWithValue("gid", f.Item2);
                cmd.Parameters.AddWithValue("name", f.Item3);
                cmd.Parameters.AddWithValue("desc", f.Item4);
                cmd.Parameters.AddWithValue("icon", f.Item5);
                cmd.Parameters.AddWithValue("color", f.Item6);
                cmd.Parameters.AddWithValue("createdBy", f.Item7);
                await cmd.ExecuteNonQueryAsync();
            }

            const string insertFolderItemSql = @"
                INSERT INTO folder_items (folder_id, media_item_id, added_by, note)
                VALUES (@fid, @mid, @addedBy, @note)
                ON CONFLICT DO NOTHING;";

            foreach (var m in seededMovieIds.Where(x => x.Rating >= 9).Take(6))
            {
                await using var cmd = new NpgsqlCommand(insertFolderItemSql, conn, tx);
                cmd.Parameters.AddWithValue("fid", folderGoldId);
                cmd.Parameters.AddWithValue("mid", m.Id);
                cmd.Parameters.AddWithValue("addedBy", egorId);
                cmd.Parameters.AddWithValue("note", "Обязательно к просмотру!");
                await cmd.ExecuteNonQueryAsync();
            }

            foreach (var m in seededMovieIds.Where(x => x.Genres.Contains("Рофл") || x.Rating <= 3).Take(5))
            {
                await using var cmd = new NpgsqlCommand(insertFolderItemSql, conn, tx);
                cmd.Parameters.AddWithValue("fid", folderRoflId);
                cmd.Parameters.AddWithValue("mid", m.Id);
                cmd.Parameters.AddWithValue("addedBy", sidorovId);
                cmd.Parameters.AddWithValue("note", "Идеально под компанию.");
                await cmd.ExecuteNonQueryAsync();
            }

            foreach (var m in seededMovieIds.Where(x => x.Rating >= 6 && x.Rating <= 8).Take(5))
            {
                await using var cmd = new NpgsqlCommand(insertFolderItemSql, conn, tx);
                cmd.Parameters.AddWithValue("fid", folderFridayId);
                cmd.Parameters.AddWithValue("mid", m.Id);
                cmd.Parameters.AddWithValue("addedBy", dimaId);
                cmd.Parameters.AddWithValue("note", "Кандидат в Колесо Фортуны.");
                await cmd.ExecuteNonQueryAsync();
            }

            foreach (var g in seededGameIds.Where(x => x.Rating >= 8).Take(6))
            {
                await using var cmd = new NpgsqlCommand(insertFolderItemSql, conn, tx);
                cmd.Parameters.AddWithValue("fid", folderCoopId);
                cmd.Parameters.AddWithValue("mid", g.Id);
                cmd.Parameters.AddWithValue("addedBy", lehaId);
                cmd.Parameters.AddWithValue("note", "Проверено группой!");
                await cmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            _logger.LogInformation("Успешно загружены пользователи, жанры, {Movies} фильмов, {Games} игр, группы и папки.",
                seededMovieIds.Count, seededGameIds.Count);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _logger.LogError(ex, "Ошибка при первичном заполнении PostgreSQL.");
            throw;
        }
    }
}
