using Microsoft.AspNetCore.Mvc;
using PerformanceDashboard.Services;

namespace PerformanceDashboard.Controllers
{
    public class DashboardController : Controller
    {
        private readonly IMonitoringService _monitoringService;

        public DashboardController(IMonitoringService monitoringService)
        {
            _monitoringService = monitoringService;
        }

        public async Task<IActionResult> Index()
        {
            var model = await _monitoringService.GetLatestMetricsAsync();
            return View(model);
        }

        // This endpoint will be called by AJAX to refresh the data
        [HttpGet]
        public async Task<IActionResult> GetLatestMetrics()
        {
            var model = await _monitoringService.GetLatestMetricsAsync();
            return PartialView("_MetricsPartial", model);
        }
    }
}
