using CPTMS.Data;
using CPTMS.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Services
{
    public class NotificationService : INotificationService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<NotificationService> _logger;

        public NotificationService(ApplicationDbContext context, ILogger<NotificationService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task NotifyAsync(
            IEnumerable<string> userIds,
            string type,
            string title,
            string message,
            string? linkUrl = null,
            string? dedupeKey = null)
        {
            // An empty dedupe key is stored as null so it never blocks later notifications.
            string? cleanDedupeKey = string.IsNullOrWhiteSpace(dedupeKey) ? null : dedupeKey;

            // A failed notification must never break the page or undo the main change.
            try
            {
                foreach (var userId in userIds.Distinct())
                {
                    if (string.IsNullOrWhiteSpace(userId))
                    {
                        continue;
                    }

                    // Skip a repeated notification when the user already has the same dedupe key.
                    if (cleanDedupeKey != null &&
                        await _context.Notifications.AnyAsync(n => n.UserId == userId && n.DedupeKey == cleanDedupeKey))
                    {
                        continue;
                    }

                    _context.Notifications.Add(new Notification
                    {
                        UserId = userId,
                        Type = type,
                        Title = title,
                        Message = message,
                        LinkUrl = linkUrl,
                        DedupeKey = cleanDedupeKey,
                        CreatedAt = DateTime.UtcNow
                    });
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save notifications.");
            }
        }
    }
}
