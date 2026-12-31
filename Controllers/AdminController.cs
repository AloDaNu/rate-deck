using MediaReviewsPortal.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediaReviewsPortal.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly IAnalyticsRepository _analyticsRepo;
    private readonly IUserRepository _userRepo;
    private readonly IMediaRepository _mediaRepo;

    public AdminController(
        IAnalyticsRepository analyticsRepo,
        IUserRepository userRepo,
        IMediaRepository mediaRepo)
    {
        _analyticsRepo = analyticsRepo;
        _userRepo = userRepo;
        _mediaRepo = mediaRepo;
    }

    public async Task<IActionResult> Index()
    {
        var vm = await _analyticsRepo.GetAdminDashboardAsync();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRole(Guid userId, string role)
    {
        if (role != "Admin" && role != "User") role = "User";
        await _userRepo.UpdateRoleAsync(userId, role);
        TempData["ToastSuccess"] = $"Роль пользователя обновлена на {role}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUser(Guid userId)
    {
        await _userRepo.ToggleActiveAsync(userId);
        TempData["ToastInfo"] = "Статус активности пользователя изменён.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddGenre(string name, string mediaType, string badgeColor)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["ToastError"] = "Введите название жанра.";
            return RedirectToAction(nameof(Index));
        }

        await _mediaRepo.CreateGenreAsync(name, mediaType == "Game" ? "Game" : "Movie", badgeColor ?? "indigo");
        TempData["ToastSuccess"] = $"Жанр «{name}» добавлен!";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteGenre(int id)
    {
        await _mediaRepo.DeleteGenreAsync(id);
        TempData["ToastInfo"] = "Жанр удалён.";
        return RedirectToAction(nameof(Index));
    }
}
