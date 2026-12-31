using System.ComponentModel.DataAnnotations;

namespace MediaReviewsPortal.Models;

public class Genre
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Movie";
    public string BadgeColor { get; set; } = "indigo";
}

public class MediaItem
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Movie";
    public string Origin { get; set; } = "Не русский";
    public List<string> Platforms { get; set; } = [];
    public List<Genre> Genres { get; set; } = [];
    public string? PosterUrl { get; set; }
    public int? ReleaseYear { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class ReviewView
{
    public Guid Id { get; set; }
    public Guid MediaItemId { get; set; }
    public Guid UserId { get; set; }
    public string AuthorUsername { get; set; } = string.Empty;
    public string AuthorDisplayName { get; set; } = string.Empty;
    public string AuthorAvatarColor { get; set; } = "#6366f1";
    public int Rating { get; set; }
    public string ReviewText { get; set; } = string.Empty;
    public string Visibility { get; set; } = "Public";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class MediaCardViewModel
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Movie";
    public string Origin { get; set; } = "Не русский";
    public List<string> Platforms { get; set; } = [];
    public List<string> Genres { get; set; } = [];
    public string? PosterUrl { get; set; }
    public int? ReleaseYear { get; set; }
    public double AverageRating { get; set; }
    public int ReviewsCount { get; set; }
    public string? LatestAuthorName { get; set; }
    public string? LatestReviewSnippet { get; set; }
    public int? LatestRating { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CatalogViewModel
{
    public string MediaType { get; set; } = "Movie";
    public string? Search { get; set; }
    public string? SelectedGenre { get; set; }
    public int? SelectedRating { get; set; }
    public string? SelectedOrigin { get; set; }
    public string? SelectedPlatform { get; set; }
    public string? SelectedAuthor { get; set; }
    public string SortBy { get; set; } = "date_desc";

    public List<MediaCardViewModel> Items { get; set; } = [];
    public List<Genre> AvailableGenres { get; set; } = [];
    public List<string> AvailableAuthors { get; set; } = [];
    public double CatalogAverageRating { get; set; }
    public int TotalCount { get; set; }
    public int PageSize { get; set; } = 12;
    public bool HasMore { get; set; }
}

public class MediaDetailsViewModel
{
    public MediaItem Media { get; set; } = new();
    public List<ReviewView> VisibleReviews { get; set; } = [];
    public ReviewView? CurrentUserReview { get; set; }
    public double AverageRating { get; set; }
    public List<GroupFolderOption> UserFolders { get; set; } = [];
    public bool CanManageMedia { get; set; }
}

public class GroupFolderOption
{
    public Guid FolderId { get; set; }
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string FolderName { get; set; } = string.Empty;
    public string FolderIcon { get; set; } = "DIR";
    public bool AlreadyContains { get; set; }
}

public class MediaFormViewModel
{
    public Guid? Id { get; set; }

    [Required(ErrorMessage = "Укажите название")]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    public string MediaType { get; set; } = "Movie";
    public string Origin { get; set; } = "Не русский";
    public List<string> SelectedPlatforms { get; set; } = [];
    public List<int> SelectedGenreIds { get; set; } = [];
    public string? PosterUrl { get; set; }
    public int? ReleaseYear { get; set; }

    [Range(0, 10, ErrorMessage = "Оценка должна быть от 0 до 10")]
    public int Rating { get; set; } = 8;

    [Required(ErrorMessage = "Напишите текст рецензии")]
    public string ReviewText { get; set; } = string.Empty;

    public string Visibility { get; set; } = "Public";
    public List<Genre> AvailableGenres { get; set; } = [];
}
