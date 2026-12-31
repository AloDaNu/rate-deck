using System.Security.Claims;
using MediaReviewsPortal.Infrastructure;
using MediaReviewsPortal.Models;
using MediaReviewsPortal.Repositories;
using MediaReviewsPortal.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace MediaReviewsPortal.Controllers;

public class AccountController : Controller
{
    private readonly IUserRepository _userRepo;
    private readonly IMediaRepository _mediaRepo;
    private readonly IGroupRepository _groupRepo;

    public AccountController(
        IUserRepository userRepo,
        IMediaRepository mediaRepo,
        IGroupRepository groupRepo)
    {
        _userRepo = userRepo;
        _mediaRepo = mediaRepo;
        _groupRepo = groupRepo;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userRepo.GetByLoginAsync(model.Login);
        if (user == null || !PasswordService.VerifyPassword(model.Password, user.PasswordHash))
        {
            ModelState.AddModelError(string.Empty, "Неверный логин или пароль.");
            return View(model);
        }

        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Учетная запись заблокирована администратором.");
            return View(model);
        }

        await SignInUserAsync(user);
        TempData["ToastSuccess"] = $"С возвращением, {user.DisplayName}!";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return Redirect(model.ReturnUrl);

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        if (await _userRepo.ExistsAsync(model.Username, model.Email))
        {
            ModelState.AddModelError(string.Empty, "Пользователь с таким логином или Email уже существует.");
            return View(model);
        }

        var palette = new[] { "#6366f1", "#ec4899", "#10b981", "#f59e0b", "#06b6d4", "#8b5cf6" };
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = model.Username.Trim(),
            DisplayName = model.DisplayName.Trim(),
            Email = model.Email.Trim(),
            PasswordHash = PasswordService.HashPassword(model.Password),
            Role = "User",
            AvatarColor = palette[Random.Shared.Next(palette.Length)],
            Bio = "Новый участник медиапортала."
        };

        await _userRepo.CreateAsync(user);
        await SignInUserAsync(user);
        TempData["ToastSuccess"] = "Регистрация прошла успешно! Создайте свою первую группу друзей.";
        return RedirectToAction("Index", "Groups");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["ToastInfo"] = "Вы вышли из аккаунта.";
        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var userId = User.GetUserId()!.Value;
        var user = await _userRepo.GetByIdAsync(userId);
        if (user == null) return RedirectToAction(nameof(Login));

        var reviews = await _mediaRepo.GetUserReviewsAsync(userId);
        var groups = await _groupRepo.GetUserGroupsAsync(userId);

        var vm = new ProfileViewModel
        {
            User = user,
            ReviewsCount = reviews.Count,
            AverageRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.Rating), 1) : 0,
            GroupsCount = groups.Count,
            MyReviews = reviews
        };

        return View(vm);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(string displayName, string bio, string avatarColor)
    {
        var userId = User.GetUserId()!.Value;
        if (string.IsNullOrWhiteSpace(displayName))
        {
            TempData["ToastError"] = "Имя не может быть пустым.";
            return RedirectToAction(nameof(Profile));
        }

        await _userRepo.UpdateProfileAsync(userId, displayName, bio ?? "", avatarColor ?? "#6366f1");
        var updatedUser = await _userRepo.GetByIdAsync(userId);
        if (updatedUser != null) await SignInUserAsync(updatedUser);

        TempData["ToastSuccess"] = "Профиль обновлён!";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
    {
        var userId = User.GetUserId()!.Value;
        var user = await _userRepo.GetByIdAsync(userId);
        if (user == null) return RedirectToAction(nameof(Login));

        if (string.IsNullOrEmpty(currentPassword) || !PasswordService.VerifyPassword(currentPassword, user.PasswordHash))
        {
            TempData["ToastError"] = "Текущий пароль указан неверно.";
            return RedirectToAction(nameof(Profile));
        }

        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 4)
        {
            TempData["ToastError"] = "Новый пароль должен быть не короче 4 символов.";
            return RedirectToAction(nameof(Profile));
        }

        if (newPassword != confirmPassword)
        {
            TempData["ToastError"] = "Новые пароли не совпадают.";
            return RedirectToAction(nameof(Profile));
        }

        var newHash = PasswordService.HashPassword(newPassword);
        await _userRepo.UpdatePasswordAsync(userId, newHash);

        TempData["ToastSuccess"] = "Пароль успешно изменён!";
        return RedirectToAction(nameof(Profile));
    }

    public IActionResult AccessDenied()
    {
        return View();
    }

    private async Task SignInUserAsync(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("DisplayName", user.DisplayName),
            new("AvatarColor", user.AvatarColor)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(14) });
    }
}
