using System.ComponentModel.DataAnnotations;

namespace MediaReviewsPortal.Models;

public class FriendGroup
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string InviteCode { get; set; } = string.Empty;
    public Guid OwnerId { get; set; }
    public string OwnerDisplayName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public int MembersCount { get; set; }
    public int FoldersCount { get; set; }
}

public class GroupMemberView
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AvatarColor { get; set; } = "#6366f1";
    public string MemberRole { get; set; } = "Member";
    public int ReviewsCount { get; set; }
    public double AverageRating { get; set; }
    public DateTime JoinedAt { get; set; }
}

public class GroupFolderView
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Icon { get; set; } = "DIR";
    public string Color { get; set; } = "#6366f1";
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public List<FolderItemView> Items { get; set; } = [];
}

public class FolderItemView
{
    public Guid FolderId { get; set; }
    public Guid MediaItemId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Movie";
    public string? PosterUrl { get; set; }
    public List<string> Genres { get; set; } = [];
    public double GroupAverageRating { get; set; }
    public string AddedByName { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public DateTime AddedAt { get; set; }
}

public class GroupReviewFeedItem
{
    public Guid ReviewId { get; set; }
    public Guid MediaItemId { get; set; }
    public string MediaTitle { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Movie";
    public string? PosterUrl { get; set; }
    public Guid AuthorId { get; set; }
    public string AuthorUsername { get; set; } = string.Empty;
    public string AuthorDisplayName { get; set; } = string.Empty;
    public string AuthorAvatarColor { get; set; } = "#6366f1";
    public int Rating { get; set; }
    public string ReviewText { get; set; } = string.Empty;
    public string Visibility { get; set; } = "Groups";
    public DateTime UpdatedAt { get; set; }
}

public class GroupsIndexViewModel
{
    public List<FriendGroup> MyGroups { get; set; } = [];
    public CreateGroupDto NewGroup { get; set; } = new();
    public string? JoinInviteCode { get; set; }
}

public class CreateGroupDto
{
    [Required(ErrorMessage = "Введите название группы")]
    [MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;
}

public class GroupDetailsViewModel
{
    public FriendGroup Group { get; set; } = new();
    public string CurrentUserRole { get; set; } = "Member";
    public Guid CurrentUserId { get; set; }
    public List<GroupMemberView> Members { get; set; } = [];
    public List<GroupFolderView> Folders { get; set; } = [];
    public Guid? SelectedFolderId { get; set; }
    public List<GroupReviewFeedItem> ReviewsFeed { get; set; } = [];
    public List<MediaCardViewModel> AllCatalogTitles { get; set; } = [];
}
