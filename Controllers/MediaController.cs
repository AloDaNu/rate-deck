using MediaReviewsPortal.Infrastructure;
using MediaReviewsPortal.Models;
using MediaReviewsPortal.Repositories;
using MediaReviewsPortal.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediaReviewsPortal.Controllers;

public class MediaController : Controller
{
    private readonly IMediaRepository _mediaRepo;
    private readonly IPosterLookupService _posterLookup;

    public MediaController(IMediaRepository mediaRepo, IPosterLookupService posterLookup)
    {
        _mediaRepo = mediaRepo;
        _posterLookup = posterLookup;
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> FindPosters(string query, string type = "Movie")
    {
        var normalizedType = type.Equals("Game", StringComparison.OrdinalIgnoreCase) ? "Game" : "Movie";
        var res = await _posterLookup.SearchAsync(query, normalizedType);
        return Json(res);
    }

    public async Task<IActionResult> Movies(
        string? search,
        string? genre,
        int? rating,
        string? origin,
        string? author,
        string sortBy = "date_desc")
    {
        var vm = await BuildCatalogViewModel("Movie", search, genre, rating, origin, null, author, sortBy);
        return View("Catalog", vm);
    }

    public async Task<IActionResult> Games(
        string? search,
        string? genre,
        int? rating,
        string? platform,
        string? author,
        string sortBy = "date_desc")
    {
        var vm = await BuildCatalogViewModel("Game", search, genre, rating, null, platform, author, sortBy);
        return View("Catalog", vm);
    }

    private const int CatalogPageSize = 12;

    [HttpGet]
    public async Task<IActionResult> CatalogPage(
        string type = "Movie",
        int page = 2,
        string? search = null,
        string? genre = null,
        int? rating = null,
        string? origin = null,
        string? platform = null,
        string? author = null,
        string sortBy = "date_desc")
    {
        var normalizedType = type.Equals("Game", StringComparison.OrdinalIgnoreCase) ? "Game" : "Movie";
        if (page < 1) page = 1;
        var userId = User.GetUserId();
        var items = await _mediaRepo.GetCatalogAsync(normalizedType, userId, genre, rating, origin, platform, author, search, sortBy);
        var batch = items.Skip((page - 1) * CatalogPageSize).Take(CatalogPageSize).ToList();
        var hasMore = items.Count > page * CatalogPageSize;
        Response.Headers["X-Has-More"] = hasMore ? "true" : "false";
        Response.Headers["X-Total-Count"] = items.Count.ToString();
        return PartialView("_MediaCardsBatch", batch);
    }

    private async Task<CatalogViewModel> BuildCatalogViewModel(
        string mediaType,
        string? search,
        string? genre,
        int? rating,
        string? origin,
        string? platform,
        string? author,
        string sortBy)
    {
        var userId = User.GetUserId();
        var items = await _mediaRepo.GetCatalogAsync(mediaType, userId, genre, rating, origin, platform, author, search, sortBy);
        var genres = await _mediaRepo.GetGenresAsync(mediaType);
        var authors = await _mediaRepo.GetAuthorsAsync(mediaType);

        return new CatalogViewModel
        {
            MediaType = mediaType,
            Search = search,
            SelectedGenre = genre,
            SelectedRating = rating,
            SelectedOrigin = origin,
            SelectedPlatform = platform,
            SelectedAuthor = author,
            SortBy = sortBy,
            Items = items.Take(CatalogPageSize).ToList(),
            AvailableGenres = genres,
            AvailableAuthors = authors,
            TotalCount = items.Count,
            PageSize = CatalogPageSize,
            HasMore = items.Count > CatalogPageSize,
            CatalogAverageRating = items.Count > 0 ? Math.Round(items.Average(x => x.AverageRating), 1) : 0
        };
    }

    public async Task<IActionResult> Details(Guid id)
    {
        var userId = User.GetUserId();
        var vm = await _mediaRepo.GetDetailsAsync(id, userId);
        if (vm == null) return NotFound();

        if (User.IsInRole("Admin")) vm.CanManageMedia = true;
        return View(vm);
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Create(string type = "Movie")
    {
        var normalizedType = type.Equals("Game", StringComparison.OrdinalIgnoreCase) ? "Game" : "Movie";
        var vm = new MediaFormViewModel
        {
            MediaType = normalizedType,
            Rating = 9,
            Visibility = "Groups",
            AvailableGenres = await _mediaRepo.GetGenresAsync(normalizedType)
        };
        return View(vm);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MediaFormViewModel model)
    {
        model.MediaType = model.MediaType.Equals("Game", StringComparison.OrdinalIgnoreCase) ? "Game" : "Movie";
        if (!ModelState.IsValid)
        {
            model.AvailableGenres = await _mediaRepo.GetGenresAsync(model.MediaType);
            return View(model);
        }

        model.PosterUrl = SanitizePosterUrl(model.PosterUrl);
        if (string.IsNullOrWhiteSpace(model.PosterUrl) && !string.IsNullOrWhiteSpace(model.Title))
        {
            model.PosterUrl = SanitizePosterUrl(await _posterLookup.FindFirstPosterUrlAsync(model.Title, model.MediaType));
        }

        var userId = User.GetUserId()!.Value;
        var mediaId = await _mediaRepo.CreateMediaWithReviewAsync(model, userId);

        TempData["ToastSuccess"] = $"«{model.Title}» добавлен и оценён!";
        return RedirectToAction(nameof(Details), new { id = mediaId });
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Edit(Guid id)
    {
        var userId = User.GetUserId()!.Value;
        var isAdmin = User.IsInRole("Admin");
        var vm = await _mediaRepo.GetForEditAsync(id, userId, isAdmin);
        if (vm == null) return Forbid();
        return View(vm);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(MediaFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.AvailableGenres = await _mediaRepo.GetGenresAsync(model.MediaType);
            return View(model);
        }

        model.PosterUrl = SanitizePosterUrl(model.PosterUrl);
        var userId = User.GetUserId()!.Value;
        var isAdmin = User.IsInRole("Admin");
        var ok = await _mediaRepo.UpdateMediaAndReviewAsync(model, userId, isAdmin);
        if (!ok) return Forbid();

        TempData["ToastSuccess"] = "Изменения сохранены!";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, string mediaType)
    {
        var userId = User.GetUserId()!.Value;
        var isAdmin = User.IsInRole("Admin");
        await _mediaRepo.DeleteMediaAsync(id, userId, isAdmin);

        TempData["ToastInfo"] = "Проект удалён из базы.";
        return mediaType == "Game" ? RedirectToAction(nameof(Games)) : RedirectToAction(nameof(Movies));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReview(Guid mediaItemId, int rating, string reviewText, string visibility)
    {
        var userId = User.GetUserId()!.Value;
        await _mediaRepo.AddOrUpdateReviewAsync(mediaItemId, userId, rating, reviewText ?? "", visibility ?? "Groups");
        TempData["ToastSuccess"] = "Ваша оценка и рецензия сохранены!";
        return RedirectToAction(nameof(Details), new { id = mediaItemId });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteReview(Guid reviewId, Guid mediaItemId)
    {
        var userId = User.GetUserId()!.Value;
        var isAdmin = User.IsInRole("Admin");
        await _mediaRepo.DeleteReviewAsync(reviewId, userId, isAdmin);
        TempData["ToastInfo"] = "Рецензия удалена.";
        return RedirectToAction(nameof(Details), new { id = mediaItemId });
    }

    private static string? SanitizePosterUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var trimmed = url.Trim();
        return Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? trimmed
            : null;
    }
}
