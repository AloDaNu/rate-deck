namespace MediaReviewsPortal.Models;

public class WheelItem
{
    public Guid? MediaItemId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int? Year { get; set; }
    public List<string> Genres { get; set; } = [];
    public double? Rating { get; set; }
    public string? Description { get; set; }
    public string? PosterUrl { get; set; }
    public string? Link { get; set; }
    public string Type { get; set; } = "Movie";
    public string Source { get; set; } = "curated";
}

public class WheelPageViewModel
{
    public List<Genre> MovieGenres { get; set; } = [];
    public List<Genre> GameGenres { get; set; } = [];
    public List<GroupFolderOption> UserFolders { get; set; } = [];
}
