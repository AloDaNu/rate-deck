using System.ComponentModel.DataAnnotations;

namespace MediaReviewsPortal.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Введите логин или email")]
    public string Login { get; set; } = string.Empty;

    [Required(ErrorMessage = "Введите пароль")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Введите логин (латиница/цифры)")]
    [MinLength(3, ErrorMessage = "Минимум 3 символа")]
    [MaxLength(50)]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Введите отображаемое имя")]
    [MaxLength(100)]
    public string DisplayName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Введите Email")]
    [EmailAddress(ErrorMessage = "Некорректный формат Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Введите пароль")]
    [MinLength(4, ErrorMessage = "Минимум 4 символа")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Compare(nameof(Password), ErrorMessage = "Пароли не совпадают")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ProfileViewModel
{
    public User User { get; set; } = new();
    public int ReviewsCount { get; set; }
    public double AverageRating { get; set; }
    public int GroupsCount { get; set; }
    public List<GroupReviewFeedItem> MyReviews { get; set; } = [];
}
