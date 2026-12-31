using MediaReviewsPortal.Data;
using MediaReviewsPortal.Models;
using Npgsql;

namespace MediaReviewsPortal.Repositories;

public interface IAnalyticsRepository
{
    Task<AnalyticsViewModel> GetAnalyticsAsync();
    Task<HomeDashboardViewModel> GetHomeDashboardAsync(Guid? currentUserId);
    Task<AdminDashboardViewModel> GetAdminDashboardAsync();
}

public class AnalyticsRepository : IAnalyticsRepository
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IMediaRepository _mediaRepo;
    private readonly IUserRepository _userRepo;
    private readonly IGroupRepository _groupRepo;

    public AnalyticsRepository(
        IDbConnectionFactory dbFactory,
        IMediaRepository mediaRepo,
        IUserRepository userRepo,
        IGroupRepository groupRepo)
    {
        _dbFactory = dbFactory;
        _mediaRepo = mediaRepo;
        _userRepo = userRepo;
        _groupRepo = groupRepo;
    }

    public async Task<AnalyticsViewModel> GetAnalyticsAsync()
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        var model = new AnalyticsViewModel();

        const string summarySql = @"
            SELECT
                (SELECT COUNT(*) FROM users WHERE is_active = TRUE),
                (SELECT COUNT(*) FROM media_items),
                (SELECT COUNT(*) FROM media_items WHERE media_type = 'Movie'),
                (SELECT COUNT(*) FROM media_items WHERE media_type = 'Game'),
                (SELECT COUNT(*) FROM reviews),
                (SELECT COUNT(*) FROM friend_groups),
                COALESCE((SELECT ROUND(AVG(rating)::numeric, 1) FROM reviews), 0);";
        await using (var cmd = new NpgsqlCommand(summarySql, conn))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            if (await r.ReadAsync())
            {
                model.TotalUsers = Convert.ToInt32(r.GetInt64(0));
                model.TotalMediaItems = Convert.ToInt32(r.GetInt64(1));
                model.TotalMovies = Convert.ToInt32(r.GetInt64(2));
                model.TotalGames = Convert.ToInt32(r.GetInt64(3));
                model.TotalReviews = Convert.ToInt32(r.GetInt64(4));
                model.TotalGroups = Convert.ToInt32(r.GetInt64(5));
                model.OverallAverageRating = Convert.ToDouble(r.GetDecimal(6));
            }
        }

        const string boardSql = @"
            SELECT u.id, u.username, u.display_name, u.avatar_color,
                   COUNT(r.id) AS total_rev,
                   COUNT(r.id) FILTER (WHERE m.media_type = 'Movie') AS movies_cnt,
                   COUNT(r.id) FILTER (WHERE m.media_type = 'Game') AS games_cnt,
                   COALESCE(ROUND(AVG(r.rating)::numeric, 1), 0) AS avg_rating,
                   COUNT(r.id) FILTER (WHERE r.rating >= 8) AS high_cnt,
                   COUNT(r.id) FILTER (WHERE r.rating <= 4) AS low_cnt,
                   COALESCE((
                       SELECT g.name
                       FROM reviews r2
                       JOIN media_genres mg ON mg.media_item_id = r2.media_item_id
                       JOIN genres g ON g.id = mg.genre_id
                       WHERE r2.user_id = u.id
                       GROUP BY g.name
                       ORDER BY COUNT(*) DESC
                       LIMIT 1
                   ), '—') AS fav_genre
            FROM users u
            JOIN reviews r ON r.user_id = u.id
            JOIN media_items m ON m.id = r.media_item_id
            GROUP BY u.id, u.username, u.display_name, u.avatar_color
            ORDER BY total_rev DESC, avg_rating DESC;";
        await using (var cmd = new NpgsqlCommand(boardSql, conn))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
            {
                model.Leaderboard.Add(new ReviewerLeaderboardItem
                {
                    UserId = r.GetGuid(0),
                    Username = r.GetString(1),
                    DisplayName = r.GetString(2),
                    AvatarColor = r.GetString(3),
                    ReviewsCount = Convert.ToInt32(r.GetInt64(4)),
                    MoviesCount = Convert.ToInt32(r.GetInt64(5)),
                    GamesCount = Convert.ToInt32(r.GetInt64(6)),
                    AverageRating = Convert.ToDouble(r.GetDecimal(7)),
                    HighRatingsCount = Convert.ToInt32(r.GetInt64(8)),
                    LowRatingsCount = Convert.ToInt32(r.GetInt64(9)),
                    FavoriteGenre = r.GetString(10)
                });
            }
        }

        for (int i = 0; i <= 10; i++) model.RatingHistogram[i] = 0;
        const string histSql = "SELECT rating, COUNT(*) FROM reviews GROUP BY rating ORDER BY rating;";
        await using (var cmd = new NpgsqlCommand(histSql, conn))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
            {
                model.RatingHistogram[r.GetInt32(0)] = Convert.ToInt32(r.GetInt64(1));
            }
        }

        const string genresSql = @"
            SELECT g.name, COUNT(*) AS cnt
            FROM media_genres mg
            JOIN genres g ON g.id = mg.genre_id
            GROUP BY g.name
            ORDER BY cnt DESC
            LIMIT 10;";
        await using (var cmd = new NpgsqlCommand(genresSql, conn))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync())
            {
                model.TopGenres[r.GetString(0)] = Convert.ToInt32(r.GetInt64(1));
            }
        }

        return model;
    }

    public async Task<HomeDashboardViewModel> GetHomeDashboardAsync(Guid? currentUserId)
    {
        var analytics = await GetAnalyticsAsync();
        var movies = await _mediaRepo.GetCatalogAsync("Movie", currentUserId);
        var games = await _mediaRepo.GetCatalogAsync("Game", currentUserId);

        var vm = new HomeDashboardViewModel
        {
            TotalMovies = analytics.TotalMovies,
            TotalGames = analytics.TotalGames,
            TotalReviews = analytics.TotalReviews,
            TotalUsers = analytics.TotalUsers,
            AverageRating = analytics.OverallAverageRating,
            LatestMovies = movies.Take(3).ToList(),
            LatestGames = games.Take(3).ToList()
        };

        if (currentUserId.HasValue)
        {
            var groups = await _groupRepo.GetUserGroupsAsync(currentUserId.Value);
            vm.UserGroupsCount = groups.Count;
            vm.FriendsActivity = await _groupRepo.GetFriendsActivityFeedAsync(currentUserId.Value, 6);
        }

        return vm;
    }

    public async Task<AdminDashboardViewModel> GetAdminDashboardAsync()
    {
        var users = (await _userRepo.GetAllAsync()).ToList();
        var genres = await _mediaRepo.GetGenresAsync();

        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string countsSql = @"
            SELECT
                (SELECT COUNT(*) FROM media_items),
                (SELECT COUNT(*) FROM reviews),
                (SELECT COUNT(*) FROM friend_groups),
                (SELECT COUNT(*) FROM group_folders);";

        int m = 0, r = 0, g = 0, f = 0;
        await using (var cmd = new NpgsqlCommand(countsSql, conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                m = Convert.ToInt32(reader.GetInt64(0));
                r = Convert.ToInt32(reader.GetInt64(1));
                g = Convert.ToInt32(reader.GetInt64(2));
                f = Convert.ToInt32(reader.GetInt64(3));
            }
        }

        return new AdminDashboardViewModel
        {
            Users = users,
            Genres = genres,
            TotalMediaItems = m,
            TotalReviews = r,
            TotalGroups = g,
            TotalFolders = f
        };
    }
}
