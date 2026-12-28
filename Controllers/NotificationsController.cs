using CPTMS.Data;
using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;
using CPTMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Controllers
{
    [Authorize]
    public class NotificationsController : Controller
    {
        private const int PageSize = 20;

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IReminderService _reminderService;

        public NotificationsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IReminderService reminderService)
        {
            _context = context;
            _userManager = userManager;
            _reminderService = reminderService;
        }

        // GET: /Notifications
        [HttpGet]
        public async Task<IActionResult> Index(string? filter, int page = 1)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            string selectedFilter = string.Equals(filter, "unread", StringComparison.OrdinalIgnoreCase) ? "unread" : "all";
            if (page < 1)
            {
                page = 1;
            }

            var myNotifications = _context.Notifications
                .AsNoTracking()
                .Where(n => n.UserId == userId);

            int totalCount = await myNotifications.CountAsync();
            int unreadCount = await myNotifications.CountAsync(n => n.ReadAt == null);

            var filteredQuery = selectedFilter == "unread"
                ? myNotifications.Where(n => n.ReadAt == null)
                : myNotifications;
            int filteredCount = selectedFilter == "unread" ? unreadCount : totalCount;

            int totalPages = filteredCount == 0 ? 1 : (filteredCount + PageSize - 1) / PageSize;
            if (page > totalPages)
            {
                page = totalPages;
            }

            // Newest notifications come first; the id keeps ties in a stable order.
            var notifications = await filteredQuery
                .OrderByDescending(n => n.CreatedAt)
                .ThenByDescending(n => n.NotificationId)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            var model = new NotificationIndexViewModel
            {
                Filter = selectedFilter,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                UnreadCount = unreadCount,
                IsCoordinatorOrAdmin = User.IsInRole("Coordinator") || User.IsInRole("Administrator")
            };

            foreach (var notification in notifications)
            {
                model.Notifications.Add(new NotificationItemViewModel
                {
                    NotificationId = notification.NotificationId,
                    Type = notification.Type,
                    Title = notification.Title,
                    Message = notification.Message,
                    LinkUrl = notification.LinkUrl,
                    CreatedAt = notification.CreatedAt,
                    ReadAt = notification.ReadAt
                });
            }

            return View(model);
        }

        // POST: /Notifications/Open/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Open(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            // Loading by the current user's id returns NotFound for someone else's notification.
            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n => n.NotificationId == id && n.UserId == userId);
            if (notification == null)
            {
                return NotFound();
            }

            // Keep the original read time when a read notification is opened again.
            if (notification.ReadAt == null)
            {
                notification.ReadAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            // Only app pages are allowed as redirect targets, never another site.
            if (!string.IsNullOrWhiteSpace(notification.LinkUrl) && Url.IsLocalUrl(notification.LinkUrl))
            {
                return Redirect(notification.LinkUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: /Notifications/MarkRead/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkRead(int id, string? filter = null, int page = 1)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            // Loading by the current user's id returns NotFound for someone else's notification.
            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n => n.NotificationId == id && n.UserId == userId);
            if (notification == null)
            {
                return NotFound();
            }

            // Keep the first read time if the button is posted twice.
            if (notification.ReadAt == null)
            {
                notification.ReadAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Notification marked as read.";
            }

            return RedirectToIndex(filter, page);
        }

        // POST: /Notifications/MarkAllRead
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllRead()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var unreadNotifications = await _context.Notifications
                .Where(n => n.UserId == userId && n.ReadAt == null)
                .ToListAsync();

            if (unreadNotifications.Count == 0)
            {
                TempData["WarningMessage"] = "You have no unread notifications.";
                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.UtcNow;
            foreach (var notification in unreadNotifications)
            {
                notification.ReadAt = now;
            }
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "All notifications marked as read.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Notifications/RunReminders
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RunReminders()
        {
            // Only coordinators and administrators can run the reminder check on demand.
            if (!User.IsInRole("Coordinator") && !User.IsInRole("Administrator"))
            {
                return Forbid();
            }

            var result = await _reminderService.SendDueRemindersAsync(DateTime.Today);
            TempData["SuccessMessage"] =
                $"Reminder check finished: {result.CheckedCount} milestone(s) checked, {result.MatchedCount} due or overdue.";

            return RedirectToAction(nameof(Index));
        }

        private IActionResult RedirectToIndex(string? filter, int page)
        {
            string selectedFilter = string.Equals(filter, "unread", StringComparison.OrdinalIgnoreCase) ? "unread" : "all";
            if (page < 1)
            {
                page = 1;
            }

            return RedirectToAction(nameof(Index), new { filter = selectedFilter, page });
        }
    }
}
