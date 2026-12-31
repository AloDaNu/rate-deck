namespace MediaReviewsPortal.Models;

public class ReviewerLeaderboardItem
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AvatarColor { get; set; } = "#6366f1";
    public int ReviewsCount { get; set; }
    public int MoviesCount { get; set; }
    public int GamesCount { get; set; }
    public double AverageRating { get; set; }
    public int HighRatingsCount { get; set; }
    public int LowRatingsCount { get; set; }
    public string FavoriteGenre { get; set; } = "—";
}

public class AnalyticsViewModel
{
    public int TotalUsers { get; set; }
    public int TotalMediaItems { get; set; }
    public int TotalMovies { get; set; }
    public int TotalGames { get; set; }
    public int TotalReviews { get; set; }
    public int TotalGroups { get; set; }
    public double OverallAverageRating { get; set; }
    public List<ReviewerLeaderboardItem> Leaderboard { get; set; } = [];
    public Dictionary<int, int> RatingHistogram { get; set; } = [];
    public Dictionary<string, int> TopGenres { get; set; } = [];
}
