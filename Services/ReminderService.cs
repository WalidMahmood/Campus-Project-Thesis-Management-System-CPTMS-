using CPTMS.Data;
using CPTMS.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Services
{
    public class ReminderService : IReminderService
    {
        // A reminder covers milestones due today and the next three days.
        private const int DueSoonWindowDays = 3;

        private readonly ApplicationDbContext _context;
        private readonly INotificationService _notificationService;

        public ReminderService(ApplicationDbContext context, INotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public async Task<ReminderRunResult> SendDueRemindersAsync(DateTime today)
        {
            var todayDate = today.Date;
            var dueSoonEnd = todayDate.AddDays(DueSoonWindowDays);

            // Only active milestones in approved or in-progress projects can produce reminders.
            var milestones = await _context.Milestones
                .AsNoTracking()
                .Include(m => m.Project)
                .Where(m => (m.Status == MilestoneStatuses.Pending || m.Status == MilestoneStatuses.InProgress) &&
                            m.Project != null &&
                            (m.Project.Status == ProjectStatuses.Approved || m.Project.Status == ProjectStatuses.InProgress))
                .OrderBy(m => m.ProjectId)
                .ThenBy(m => m.DueDate)
                .ThenBy(m => m.MilestoneId)
                .ToListAsync();

            var teamIds = milestones
                .Where(m => m.Project != null)
                .Select(m => m.Project!.TeamId)
                .Distinct()
                .ToList();

            // Only accepted members receive deadline reminders.
            var memberships = await _context.TeamMemberships
                .AsNoTracking()
                .Where(tm => teamIds.Contains(tm.TeamId) && tm.Status == "Accepted")
                .Select(tm => new { tm.TeamId, tm.StudentId })
                .ToListAsync();

            int matchedCount = 0;
            foreach (var milestone in milestones)
            {
                var project = milestone.Project;
                if (project == null)
                {
                    continue;
                }

                DateTime dueDate = milestone.DueDate.Date;
                bool isOverdue = dueDate < todayDate;
                bool isDueSoon = dueDate >= todayDate && dueDate <= dueSoonEnd;
                if (!isOverdue && !isDueSoon)
                {
                    continue;
                }

                matchedCount++;
                string dueDateKey = dueDate.ToString("yyyyMMdd");
                string linkUrl = $"/Milestones/Plan/{project.ProjectId}";
                var memberIds = memberships
                    .Where(m => m.TeamId == project.TeamId)
                    .Select(m => m.StudentId)
                    .ToList();

                if (isOverdue)
                {
                    // Overdue reminders go to accepted members and the project's supervisor.
                    var recipients = new List<string>(memberIds);
                    if (!string.IsNullOrWhiteSpace(project.SupervisorId))
                    {
                        recipients.Add(project.SupervisorId);
                    }

                    // The due date is in the key so a moved date sends a new reminder once.
                    await _notificationService.NotifyAsync(
                        recipients,
                        NotificationTypes.Overdue,
                        "Milestone overdue",
                        $"{milestone.Title} was due on {dueDate:dd MMM yyyy}.",
                        linkUrl,
                        $"overdue:{milestone.MilestoneId}:{dueDateKey}");
                }
                else
                {
                    // Due-soon reminders go to accepted members only.
                    await _notificationService.NotifyAsync(
                        memberIds,
                        NotificationTypes.Deadline,
                        "Milestone due soon",
                        $"{milestone.Title} is due on {dueDate:dd MMM yyyy}.",
                        linkUrl,
                        $"due-soon:{milestone.MilestoneId}:{dueDateKey}");
                }
            }

            return new ReminderRunResult
            {
                CheckedCount = milestones.Count,
                MatchedCount = matchedCount
            };
        }
    }
}
