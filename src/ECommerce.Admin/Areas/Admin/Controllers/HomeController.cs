using ECommerce.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.Admin.Areas.Admin.Controllers;

public sealed class HomeController : BaseAdminController
{
    private readonly IDashboardService _dashboardService;

    public HomeController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var summary = await _dashboardService.GetSummaryAsync(cancellationToken);
        return View(summary);
    }

    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public IActionResult Error() => View();
}
