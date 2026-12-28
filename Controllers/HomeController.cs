using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;
using CPTMS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace CPTMS.Controllers
{
    public class HomeController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IDashboardService _dashboardService;

        public HomeController(UserManager<ApplicationUser> userManager, IDashboardService dashboardService)
        {
            _userManager = userManager;
            _dashboardService = dashboardService;
        }

        // GET: / (visitors see the welcome page, signed-in users see their own dashboard)
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return View("Welcome");
            }

            if (User.IsInRole("Coordinator") || User.IsInRole("Administrator"))
            {
                return View(await _dashboardService.GetForCoordinatorAsync(userId));
            }

            if (User.IsInRole("Supervisor"))
            {
                return View(await _dashboardService.GetForSupervisorAsync(userId));
            }

            if (User.IsInRole("Student"))
            {
                return View(await _dashboardService.GetForStudentAsync(userId));
            }

            // Evaluators have no work in the app yet.
            return View(new DashboardViewModel { Title = "Welcome", Subtitle = "You can browse teams, topics and faculty." });
        }

        [HttpGet]
        public IActionResult Privacy()
        {
            return View();
        }

        // Shown for 404 and other error codes. It has no verb, because it also runs after a failed form post.
        public IActionResult StatusPage(int code)
        {
            return View(code);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
