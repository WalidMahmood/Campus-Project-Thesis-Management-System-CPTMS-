namespace CPTMS.Services
{
    public interface INotificationService
    {
        // Call this only after the main change has been saved.
        // Implementations must not throw: a failed notification never undoes the user's work.
        // type is one of NotificationTypes. linkUrl is a local path such as "/Teams/Details/3".
        Task NotifyAsync(
            IEnumerable<string> userIds,
            string type,
            string title,
            string message,
            string? linkUrl = null,
            string? dedupeKey = null);
    }
}
