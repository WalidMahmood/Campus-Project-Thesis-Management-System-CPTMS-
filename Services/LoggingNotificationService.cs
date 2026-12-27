namespace CPTMS.Services
{
    // Temporary stand-in until F16 stores notifications. It only writes to the log.
    public class LoggingNotificationService : INotificationService
    {
        private readonly ILogger<LoggingNotificationService> _logger;

        public LoggingNotificationService(ILogger<LoggingNotificationService> logger)
        {
            _logger = logger;
        }

        public Task NotifyAsync(
            IEnumerable<string> userIds,
            string type,
            string title,
            string message,
            string? linkUrl = null,
            string? dedupeKey = null)
        {
            _logger.LogInformation("Notification [{Type}] {Title} for {Count} user(s).", type, title, userIds.Count());
            return Task.CompletedTask;
        }
    }
}
