using System.Diagnostics;
using MediaReviewsPortal.Infrastructure;
using MediaReviewsPortal.Models;
using MediaReviewsPortal.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace MediaReviewsPortal.Controllers;

public class HomeController : Controller
{
    private readonly IAnalyticsRepository _analyticsRepo;

    public HomeController(IAnalyticsRepository analyticsRepo)
    {
        _analyticsRepo = analyticsRepo;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.GetUserId();
        var model = await _analyticsRepo.GetHomeDashboardAsync(userId);
        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
