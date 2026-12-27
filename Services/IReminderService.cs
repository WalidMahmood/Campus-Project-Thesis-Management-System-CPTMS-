namespace CPTMS.Services
{
    public class ReminderRunResult
    {
        public int CheckedCount { get; set; }
        public int MatchedCount { get; set; }
    }

    public interface IReminderService
    {
        Task<ReminderRunResult> SendDueRemindersAsync(DateTime today);
    }
}
