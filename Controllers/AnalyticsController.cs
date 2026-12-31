using MediaReviewsPortal.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace MediaReviewsPortal.Controllers;

public class AnalyticsController : Controller
{
    private readonly IAnalyticsRepository _analyticsRepo;

    public AnalyticsController(IAnalyticsRepository analyticsRepo)
    {
        _analyticsRepo = analyticsRepo;
    }

    public async Task<IActionResult> Index()
    {
        var vm = await _analyticsRepo.GetAnalyticsAsync();
        return View(vm);
    }
}
