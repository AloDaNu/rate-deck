using MediaReviewsPortal.Data;
using MediaReviewsPortal.Models;
using Npgsql;

namespace MediaReviewsPortal.Repositories;

public interface IMediaRepository
{
    Task<List<Genre>> GetGenresAsync(string? mediaType = null);
    Task<bool> CreateGenreAsync(string name, string mediaType, string badgeColor);
    Task<bool> DeleteGenreAsync(int id);

    Task<List<MediaCardViewModel>> GetCatalogAsync(
        string mediaType,
        Guid? currentUserId,
        string? genre = null,
        int? rating = null,
        string? origin = null,
        string? platform = null,
        string? author = null,
        string? search = null,
        string sortBy = "date_desc");

    Task<List<string>> GetAuthorsAsync(string mediaType);
    Task<MediaDetailsViewModel?> GetDetailsAsync(Guid mediaId, Guid? currentUserId);
    Task<MediaFormViewModel?> GetForEditAsync(Guid mediaId, Guid currentUserId, bool isAdmin);
    Task<Guid> CreateMediaWithReviewAsync(MediaFormViewModel model, Guid userId);
    Task<bool> UpdateMediaAndReviewAsync(MediaFormViewModel model, Guid userId, bool isAdmin);
    Task<bool> DeleteMediaAsync(Guid mediaId, Guid userId, bool isAdmin);
    Task<bool> AddOrUpdateReviewAsync(Guid mediaId, Guid userId, int rating, string reviewText, string visibility);
    Task<bool> DeleteReviewAsync(Guid reviewId, Guid userId, bool isAdmin);
    Task<List<GroupReviewFeedItem>> GetUserReviewsAsync(Guid userId);
    Task<MediaCardViewModel?> GetRandomAsync(string mediaType, string? genre = null);
}

public class MediaRepository : IMediaRepository
{
    private readonly IDbConnectionFactory _dbFactory;

    public MediaRepository(IDbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<List<Genre>> GetGenresAsync(string? mediaType = null)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        var sql = "SELECT id, name, media_type, badge_color FROM genres";
        if (!string.IsNullOrWhiteSpace(mediaType))
            sql += " WHERE media_type = @type";
        sql += " ORDER BY name ASC;";

        await using var cmd = new NpgsqlCommand(sql, conn);
        if (!string.IsNullOrWhiteSpace(mediaType))
            cmd.Parameters.AddWithValue("type", mediaType);

        var list = new List<Genre>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new Genre
            {
                Id = r.GetInt32(0),
                Name = r.GetString(1),
                MediaType = r.GetString(2),
                BadgeColor = r.GetString(3)
            });
        }
        return list;
    }

    public async Task<bool> CreateGenreAsync(string name, string mediaType, string badgeColor)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            INSERT INTO genres (name, media_type, badge_color)
            VALUES (@name, @type, @color)
            ON CONFLICT (name, media_type) DO NOTHING;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("name", name.Trim());
        cmd.Parameters.AddWithValue("type", mediaType);
        cmd.Parameters.AddWithValue("color", badgeColor);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteGenreAsync(int id)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = "DELETE FROM genres WHERE id = @id;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private const string VisibilityClause = @"
        (
            r.visibility = 'Public'
            OR (@uid IS NOT NULL AND r.user_id = @uid)
            OR (@uid IS NOT NULL AND r.visibility = 'Groups' AND EXISTS (
                SELECT 1 FROM group_members gm1
                JOIN group_members gm2 ON gm1.group_id = gm2.group_id
                WHERE gm1.user_id = r.user_id AND gm2.user_id = @uid
            ))
        )";

    public async Task<List<MediaCardViewModel>> GetCatalogAsync(
        string mediaType,
        Guid? currentUserId,
        string? genre = null,
        int? rating = null,
        string? origin = null,
        string? platform = null,
        string? author = null,
        string? search = null,
        string sortBy = "date_desc")
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();

        var sql = $@"
            WITH visible_reviews AS (
                SELECT r.media_item_id, r.user_id, r.rating, r.review_text, r.updated_at,
                       u.display_name, u.username
                FROM reviews r
                JOIN users u ON u.id = r.user_id
                WHERE {VisibilityClause}
            ),
            media_stats AS (
                SELECT vr.media_item_id,
                       ROUND(AVG(vr.rating)::numeric, 1) AS avg_rating,
                       COUNT(*) AS rev_count,
                       (ARRAY_AGG(vr.display_name ORDER BY vr.updated_at DESC))[1] AS latest_author,
                       (ARRAY_AGG(vr.review_text ORDER BY vr.updated_at DESC))[1] AS latest_snippet,
                       (ARRAY_AGG(vr.rating ORDER BY vr.updated_at DESC))[1] AS latest_rating
                FROM visible_reviews vr
                GROUP BY vr.media_item_id
            ),
            media_genre_names AS (
                SELECT mg.media_item_id,
                       ARRAY_AGG(g.name ORDER BY g.name) AS genres
                FROM media_genres mg
                JOIN genres g ON g.id = mg.genre_id
                GROUP BY mg.media_item_id
            )
            SELECT m.id, m.title, m.media_type, m.origin, m.platforms,
                   COALESCE(mgn.genres, ARRAY[]::TEXT[]) AS genres,
                   m.poster_url, m.release_year,
                   COALESCE(ms.avg_rating, 0) AS avg_rating,
                   COALESCE(ms.rev_count, 0) AS rev_count,
                   ms.latest_author, ms.latest_snippet, ms.latest_rating,
                   m.created_at
            FROM media_items m
            LEFT JOIN media_stats ms ON ms.media_item_id = m.id
            LEFT JOIN media_genre_names mgn ON mgn.media_item_id = m.id
            WHERE m.media_type = @mediaType
              AND (COALESCE(ms.rev_count, 0) > 0 OR (@uid IS NOT NULL AND m.created_by = @uid))
        ";

        await using var cmd = new NpgsqlCommand();
        cmd.Connection = conn;
        cmd.Parameters.AddWithValue("mediaType", mediaType);
        cmd.Parameters.Add(new NpgsqlParameter("uid", NpgsqlTypes.NpgsqlDbType.Uuid)
        {
            Value = currentUserId.HasValue ? currentUserId.Value : DBNull.Value
        });

        if (!string.IsNullOrWhiteSpace(genre) && !genre.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            sql += " AND @genre = ANY(COALESCE(mgn.genres, ARRAY[]::TEXT[]))";
            cmd.Parameters.AddWithValue("genre", genre.Trim());
        }

        if (rating.HasValue && rating.Value >= 0)
        {
            sql += " AND EXISTS (SELECT 1 FROM visible_reviews vr2 WHERE vr2.media_item_id = m.id AND vr2.rating = @rating)";
            cmd.Parameters.AddWithValue("rating", rating.Value);
        }

        if (!string.IsNullOrWhiteSpace(origin) && !origin.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            sql += " AND m.origin = @origin";
            cmd.Parameters.AddWithValue("origin", origin.Trim());
        }

        if (!string.IsNullOrWhiteSpace(platform) && !platform.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            sql += " AND @platform = ANY(m.platforms)";
            cmd.Parameters.AddWithValue("platform", platform.Trim());
        }

        if (!string.IsNullOrWhiteSpace(author) && !author.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            sql += " AND EXISTS (SELECT 1 FROM visible_reviews vr3 WHERE vr3.media_item_id = m.id AND vr3.display_name = @author)";
            cmd.Parameters.AddWithValue("author", author.Trim());
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            sql += @" AND (
                m.title ILIKE @search
                OR COALESCE(ms.latest_snippet, '') ILIKE @search
                OR COALESCE(ms.latest_author, '') ILIKE @search
            )";
            cmd.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        }

        sql += sortBy?.ToLowerInvariant() switch
        {
            "rating_desc" => " ORDER BY avg_rating DESC, m.created_at DESC",
            "rating_asc" => " ORDER BY avg_rating ASC, m.created_at DESC",
            "title_asc" => " ORDER BY m.title ASC",
            "date_asc" => " ORDER BY m.created_at ASC",
            _ => " ORDER BY m.created_at DESC"
        };

        cmd.CommandText = sql;

        var items = new List<MediaCardViewModel>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            items.Add(new MediaCardViewModel
            {
                Id = r.GetGuid(0),
                Title = r.GetString(1),
                MediaType = r.GetString(2),
                Origin = r.GetString(3),
                Platforms = r.GetFieldValue<string[]>(4).ToList(),
                Genres = r.GetFieldValue<string[]>(5).ToList(),
                PosterUrl = r.IsDBNull(6) ? null : r.GetString(6),
                ReleaseYear = r.IsDBNull(7) ? null : r.GetInt32(7),
                AverageRating = Convert.ToDouble(r.GetDecimal(8)),
                ReviewsCount = Convert.ToInt32(r.GetInt64(9)),
                LatestAuthorName = r.IsDBNull(10) ? null : r.GetString(10),
                LatestReviewSnippet = r.IsDBNull(11) ? null : r.GetString(11),
                LatestRating = r.IsDBNull(12) ? null : r.GetInt32(12),
                CreatedAt = r.GetDateTime(13)
            });
        }

        return items;
    }

    public async Task<List<string>> GetAuthorsAsync(string mediaType)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT DISTINCT u.display_name
            FROM reviews r
            JOIN users u ON u.id = r.user_id
            JOIN media_items m ON m.id = r.media_item_id
            WHERE m.media_type = @type
            ORDER BY u.display_name ASC;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("type", mediaType);

        var list = new List<string>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            list.Add(r.GetString(0));
        return list;
    }

    public async Task<MediaDetailsViewModel?> GetDetailsAsync(Guid mediaId, Guid? currentUserId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();

        const string mediaSql = @"
            SELECT id, title, media_type, origin, platforms, poster_url, release_year, created_by, created_at
            FROM media_items WHERE id = @id;";
        MediaItem? media = null;
        await using (var cmd = new NpgsqlCommand(mediaSql, conn))
        {
            cmd.Parameters.AddWithValue("id", mediaId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                media = new MediaItem
                {
                    Id = r.GetGuid(0),
                    Title = r.GetString(1),
                    MediaType = r.GetString(2),
                    Origin = r.GetString(3),
                    Platforms = r.GetFieldValue<string[]>(4).ToList(),
                    PosterUrl = r.IsDBNull(5) ? null : r.GetString(5),
                    ReleaseYear = r.IsDBNull(6) ? null : r.GetInt32(6),
                    CreatedBy = r.IsDBNull(7) ? null : r.GetGuid(7),
                    CreatedAt = r.GetDateTime(8)
                };
            }
        }
        if (media == null) return null;

        const string genresSql = @"
            SELECT g.id, g.name, g.media_type, g.badge_color
            FROM media_genres mg
            JOIN genres g ON g.id = mg.genre_id
            WHERE mg.media_item_id = @id
            ORDER BY g.name;";
        await using (var cmd = new NpgsqlCommand(genresSql, conn))
        {
            cmd.Parameters.AddWithValue("id", mediaId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                media.Genres.Add(new Genre
                {
                    Id = r.GetInt32(0),
                    Name = r.GetString(1),
                    MediaType = r.GetString(2),
                    BadgeColor = r.GetString(3)
                });
            }
        }

        var reviewsSql = $@"
            SELECT r.id, r.media_item_id, r.user_id, u.username, u.display_name, u.avatar_color,
                   r.rating, r.review_text, r.visibility, r.created_at, r.updated_at
            FROM reviews r
            JOIN users u ON u.id = r.user_id
            WHERE r.media_item_id = @id AND {VisibilityClause}
            ORDER BY r.updated_at DESC;";
        var reviews = new List<ReviewView>();
        await using (var cmd = new NpgsqlCommand(reviewsSql, conn))
        {
            cmd.Parameters.AddWithValue("id", mediaId);
            cmd.Parameters.Add(new NpgsqlParameter("uid", NpgsqlTypes.NpgsqlDbType.Uuid)
            {
                Value = currentUserId.HasValue ? currentUserId.Value : DBNull.Value
            });
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                reviews.Add(new ReviewView
                {
                    Id = r.GetGuid(0),
                    MediaItemId = r.GetGuid(1),
                    UserId = r.GetGuid(2),
                    AuthorUsername = r.GetString(3),
                    AuthorDisplayName = r.GetString(4),
                    AuthorAvatarColor = r.GetString(5),
                    Rating = r.GetInt32(6),
                    ReviewText = r.GetString(7),
                    Visibility = r.GetString(8),
                    CreatedAt = r.GetDateTime(9),
                    UpdatedAt = r.GetDateTime(10)
                });
            }
        }

        var folderOptions = new List<GroupFolderOption>();
        if (currentUserId.HasValue)
        {
            const string foldersSql = @"
                SELECT gf.id, gf.group_id, fg.name AS group_name, gf.name AS folder_name, gf.icon,
                       EXISTS(SELECT 1 FROM folder_items fi WHERE fi.folder_id = gf.id AND fi.media_item_id = @mediaId) AS contains
                FROM group_folders gf
                JOIN friend_groups fg ON fg.id = gf.group_id
                JOIN group_members gm ON gm.group_id = fg.id
                WHERE gm.user_id = @uid
                ORDER BY fg.name, gf.name;";
            await using var cmd = new NpgsqlCommand(foldersSql, conn);
            cmd.Parameters.AddWithValue("mediaId", mediaId);
            cmd.Parameters.AddWithValue("uid", currentUserId.Value);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                folderOptions.Add(new GroupFolderOption
                {
                    FolderId = r.GetGuid(0),
                    GroupId = r.GetGuid(1),
                    GroupName = r.GetString(2),
                    FolderName = r.GetString(3),
                    FolderIcon = r.GetString(4),
                    AlreadyContains = r.GetBoolean(5)
                });
            }
        }

        return new MediaDetailsViewModel
        {
            Media = media,
            VisibleReviews = reviews,
            CurrentUserReview = currentUserId.HasValue ? reviews.FirstOrDefault(x => x.UserId == currentUserId.Value) : null,
            AverageRating = reviews.Count > 0 ? Math.Round(reviews.Average(x => x.Rating), 1) : 0,
            UserFolders = folderOptions,
            CanManageMedia = currentUserId.HasValue && media.CreatedBy == currentUserId.Value
        };
    }

    public async Task<MediaFormViewModel?> GetForEditAsync(Guid mediaId, Guid currentUserId, bool isAdmin)
    {
        var details = await GetDetailsAsync(mediaId, currentUserId);
        if (details == null) return null;
        if (!isAdmin && details.Media.CreatedBy != currentUserId && details.CurrentUserReview == null)
            return null;

        var allGenres = await GetGenresAsync(details.Media.MediaType);

        return new MediaFormViewModel
        {
            Id = details.Media.Id,
            Title = details.Media.Title,
            MediaType = details.Media.MediaType,
            Origin = details.Media.Origin,
            SelectedPlatforms = details.Media.Platforms,
            SelectedGenreIds = details.Media.Genres.Select(g => g.Id).ToList(),
            PosterUrl = details.Media.PosterUrl,
            ReleaseYear = details.Media.ReleaseYear,
            Rating = details.CurrentUserReview?.Rating ?? 8,
            ReviewText = details.CurrentUserReview?.ReviewText ?? "",
            Visibility = details.CurrentUserReview?.Visibility ?? "Public",
            AvailableGenres = allGenres
        };
    }

    public async Task<Guid> CreateMediaWithReviewAsync(MediaFormViewModel model, Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            var mediaId = Guid.NewGuid();
            const string insertMedia = @"
                INSERT INTO media_items (id, title, media_type, origin, platforms, poster_url, release_year, created_by)
                VALUES (@id, @title, @type, @origin, @platforms, @poster, @year, @uid);";

            await using (var cmd = new NpgsqlCommand(insertMedia, conn, tx))
            {
                cmd.Parameters.AddWithValue("id", mediaId);
                cmd.Parameters.AddWithValue("title", model.Title.Trim());
                cmd.Parameters.AddWithValue("type", model.MediaType);
                cmd.Parameters.AddWithValue("origin", model.Origin ?? "Не русский");
                cmd.Parameters.AddWithValue("platforms", (model.SelectedPlatforms ?? []).ToArray());
                cmd.Parameters.AddWithValue("poster", string.IsNullOrWhiteSpace(model.PosterUrl) ? DBNull.Value : model.PosterUrl.Trim());
                cmd.Parameters.AddWithValue("year", model.ReleaseYear.HasValue ? model.ReleaseYear.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("uid", userId);
                await cmd.ExecuteNonQueryAsync();
            }

            const string insertGenre = @"
                INSERT INTO media_genres (media_item_id, genre_id)
                VALUES (@mid, @gid) ON CONFLICT DO NOTHING;";
            foreach (var gId in model.SelectedGenreIds.Distinct())
            {
                await using var cmd = new NpgsqlCommand(insertGenre, conn, tx);
                cmd.Parameters.AddWithValue("mid", mediaId);
                cmd.Parameters.AddWithValue("gid", gId);
                await cmd.ExecuteNonQueryAsync();
            }

            const string insertReview = @"
                INSERT INTO reviews (id, media_item_id, user_id, rating, review_text, visibility)
                VALUES (@rid, @mid, @uid, @rating, @text, @vis);";
            await using (var cmd = new NpgsqlCommand(insertReview, conn, tx))
            {
                cmd.Parameters.AddWithValue("rid", Guid.NewGuid());
                cmd.Parameters.AddWithValue("mid", mediaId);
                cmd.Parameters.AddWithValue("uid", userId);
                cmd.Parameters.AddWithValue("rating", Math.Clamp(model.Rating, 0, 10));
                cmd.Parameters.AddWithValue("text", model.ReviewText.Trim());
                cmd.Parameters.AddWithValue("vis", model.Visibility ?? "Public");
                await cmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            return mediaId;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> UpdateMediaAndReviewAsync(MediaFormViewModel model, Guid userId, bool isAdmin)
    {
        if (!model.Id.HasValue) return false;
        var mediaId = model.Id.Value;

        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            const string ownerSql = "SELECT created_by FROM media_items WHERE id = @id;";
            Guid? ownerId = null;
            await using (var cmd = new NpgsqlCommand(ownerSql, conn, tx))
            {
                cmd.Parameters.AddWithValue("id", mediaId);
                var obj = await cmd.ExecuteScalarAsync();
                if (obj == null) return false;
                if (obj != DBNull.Value) ownerId = (Guid)obj;
            }

            if (isAdmin || ownerId == userId)
            {
                const string updateMedia = @"
                    UPDATE media_items
                    SET title = @title, origin = @origin, platforms = @platforms,
                        poster_url = @poster, release_year = @year
                    WHERE id = @id;";
                await using (var cmd = new NpgsqlCommand(updateMedia, conn, tx))
                {
                    cmd.Parameters.AddWithValue("id", mediaId);
                    cmd.Parameters.AddWithValue("title", model.Title.Trim());
                    cmd.Parameters.AddWithValue("origin", model.Origin ?? "Не русский");
                    cmd.Parameters.AddWithValue("platforms", (model.SelectedPlatforms ?? []).ToArray());
                    cmd.Parameters.AddWithValue("poster", string.IsNullOrWhiteSpace(model.PosterUrl) ? DBNull.Value : model.PosterUrl.Trim());
                    cmd.Parameters.AddWithValue("year", model.ReleaseYear.HasValue ? model.ReleaseYear.Value : DBNull.Value);
                    await cmd.ExecuteNonQueryAsync();
                }

                await using (var delGen = new NpgsqlCommand("DELETE FROM media_genres WHERE media_item_id = @id;", conn, tx))
                {
                    delGen.Parameters.AddWithValue("id", mediaId);
                    await delGen.ExecuteNonQueryAsync();
                }

                const string insertGenre = "INSERT INTO media_genres (media_item_id, genre_id) VALUES (@mid, @gid) ON CONFLICT DO NOTHING;";
                foreach (var gId in model.SelectedGenreIds.Distinct())
                {
                    await using var cmd = new NpgsqlCommand(insertGenre, conn, tx);
                    cmd.Parameters.AddWithValue("mid", mediaId);
                    cmd.Parameters.AddWithValue("gid", gId);
                    await cmd.ExecuteNonQueryAsync();
                }
            }

            const string upsertReview = @"
                INSERT INTO reviews (id, media_item_id, user_id, rating, review_text, visibility)
                VALUES (@rid, @mid, @uid, @rating, @text, @vis)
                ON CONFLICT (media_item_id, user_id)
                DO UPDATE SET rating = EXCLUDED.rating,
                              review_text = EXCLUDED.review_text,
                              visibility = EXCLUDED.visibility,
                              updated_at = NOW();";
            await using (var cmd = new NpgsqlCommand(upsertReview, conn, tx))
            {
                cmd.Parameters.AddWithValue("rid", Guid.NewGuid());
                cmd.Parameters.AddWithValue("mid", mediaId);
                cmd.Parameters.AddWithValue("uid", userId);
                cmd.Parameters.AddWithValue("rating", Math.Clamp(model.Rating, 0, 10));
                cmd.Parameters.AddWithValue("text", model.ReviewText.Trim());
                cmd.Parameters.AddWithValue("vis", model.Visibility ?? "Public");
                await cmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            return true;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> DeleteMediaAsync(Guid mediaId, Guid userId, bool isAdmin)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        var sql = isAdmin
            ? "DELETE FROM media_items WHERE id = @id;"
            : "DELETE FROM media_items WHERE id = @id AND created_by = @uid;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", mediaId);
        if (!isAdmin) cmd.Parameters.AddWithValue("uid", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> AddOrUpdateReviewAsync(Guid mediaId, Guid userId, int rating, string reviewText, string visibility)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            INSERT INTO reviews (id, media_item_id, user_id, rating, review_text, visibility)
            VALUES (@rid, @mid, @uid, @rating, @text, @vis)
            ON CONFLICT (media_item_id, user_id)
            DO UPDATE SET rating = EXCLUDED.rating,
                          review_text = EXCLUDED.review_text,
                          visibility = EXCLUDED.visibility,
                          updated_at = NOW();";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("rid", Guid.NewGuid());
        cmd.Parameters.AddWithValue("mid", mediaId);
        cmd.Parameters.AddWithValue("uid", userId);
        cmd.Parameters.AddWithValue("rating", Math.Clamp(rating, 0, 10));
        cmd.Parameters.AddWithValue("text", reviewText.Trim());
        cmd.Parameters.AddWithValue("vis", visibility);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteReviewAsync(Guid reviewId, Guid userId, bool isAdmin)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        var sql = isAdmin
            ? "DELETE FROM reviews WHERE id = @id;"
            : "DELETE FROM reviews WHERE id = @id AND user_id = @uid;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", reviewId);
        if (!isAdmin) cmd.Parameters.AddWithValue("uid", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<List<GroupReviewFeedItem>> GetUserReviewsAsync(Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT r.id, m.id, m.title, m.media_type, m.poster_url,
                   u.id, u.username, u.display_name, u.avatar_color,
                   r.rating, r.review_text, r.visibility, r.updated_at
            FROM reviews r
            JOIN media_items m ON m.id = r.media_item_id
            JOIN users u ON u.id = r.user_id
            WHERE r.user_id = @uid
            ORDER BY r.updated_at DESC;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("uid", userId);

        var list = new List<GroupReviewFeedItem>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new GroupReviewFeedItem
            {
                ReviewId = r.GetGuid(0),
                MediaItemId = r.GetGuid(1),
                MediaTitle = r.GetString(2),
                MediaType = r.GetString(3),
                PosterUrl = r.IsDBNull(4) ? null : r.GetString(4),
                AuthorId = r.GetGuid(5),
                AuthorUsername = r.GetString(6),
                AuthorDisplayName = r.GetString(7),
                AuthorAvatarColor = r.GetString(8),
                Rating = r.GetInt32(9),
                ReviewText = r.GetString(10),
                Visibility = r.GetString(11),
                UpdatedAt = r.GetDateTime(12)
            });
        }
        return list;
    }

    public async Task<MediaCardViewModel?> GetRandomAsync(string mediaType, string? genre = null)
    {
        var list = await GetCatalogAsync(mediaType, null, genre: genre);
        if (list.Count == 0) return null;
        return list[Random.Shared.Next(list.Count)];
    }
}
