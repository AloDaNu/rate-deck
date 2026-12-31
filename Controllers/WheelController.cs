using MediaReviewsPortal.Infrastructure;
using MediaReviewsPortal.Models;
using MediaReviewsPortal.Repositories;
using MediaReviewsPortal.Services;
using Microsoft.AspNetCore.Mvc;

namespace MediaReviewsPortal.Controllers;

public class WheelController : Controller
{
    private readonly IMediaRepository _mediaRepo;
    private readonly IGroupRepository _groupRepo;
    private readonly IWheelService _wheelService;

    public WheelController(
        IMediaRepository mediaRepo,
        IGroupRepository groupRepo,
        IWheelService wheelService)
    {
        _mediaRepo = mediaRepo;
        _groupRepo = groupRepo;
        _wheelService = wheelService;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.GetUserId();
        var vm = new WheelPageViewModel
        {
            MovieGenres = await _mediaRepo.GetGenresAsync("Movie"),
            GameGenres = await _mediaRepo.GetGenresAsync("Game"),
            UserFolders = userId.HasValue ? await _groupRepo.GetUserFolderOptionsAsync(userId.Value) : []
        };
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Spin(string type = "Movie", string? genre = null, string source = "curated", Guid? folderId = null, string? exclude = null)
    {
        var userId = User.GetUserId();
        var excludeList = string.IsNullOrWhiteSpace(exclude)
            ? []
            : exclude.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var item = await _wheelService.SpinAsync(type, genre, source, folderId, userId, excludeList);
        return Json(item);
    }
}
