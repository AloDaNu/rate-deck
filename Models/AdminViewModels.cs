namespace MediaReviewsPortal.Models;

public class AdminDashboardViewModel
{
    public List<User> Users { get; set; } = [];
    public List<Genre> Genres { get; set; } = [];
    public int TotalMediaItems { get; set; }
    public int TotalReviews { get; set; }
    public int TotalGroups { get; set; }
    public int TotalFolders { get; set; }
}

public class HomeDashboardViewModel
{
    public int TotalMovies { get; set; }
    public int TotalGames { get; set; }
    public int TotalReviews { get; set; }
    public int TotalUsers { get; set; }
    public int UserGroupsCount { get; set; }
    public double AverageRating { get; set; }
    public List<MediaCardViewModel> LatestMovies { get; set; } = [];
    public List<MediaCardViewModel> LatestGames { get; set; } = [];
    public List<GroupReviewFeedItem> FriendsActivity { get; set; } = [];
}
