using CPTMS.Data;
using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Services
{
    public class ProgressService : IProgressService
    {
        private readonly ApplicationDbContext _context;
        private readonly INotificationService _notificationService;

        public ProgressService(ApplicationDbContext context, INotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        // Rule: check the groups in order and stop at the first match.
        public ProgressSnapshotViewModel Calculate(IEnumerable<Milestone> milestones, DateTime today)
        {
            var todayDate = today.Date;
            var milestoneList = milestones.ToList();
            var byId = milestoneList.ToDictionary(m => m.MilestoneId);

            // First pass: decide the one group for every milestone.
            var groups = new Dictionary<int, string>();
            foreach (var milestone in milestoneList)
            {
                groups[milestone.MilestoneId] = GetGroup(milestone, byId, todayDate);
            }

            var snapshot = new ProgressSnapshotViewModel();
            foreach (var milestone in milestoneList)
            {
                string group = groups[milestone.MilestoneId];
                var dependency = milestone.DependsOnMilestoneId.HasValue
                    ? byId.GetValueOrDefault(milestone.DependsOnMilestoneId.Value)
                    : null;

                var item = new ProgressMilestoneItemViewModel
                {
                    MilestoneId = milestone.MilestoneId,
                    Title = milestone.Title,
                    DueDate = milestone.DueDate,
                    Status = milestone.Status,
                    DependsOnMilestoneId = milestone.DependsOnMilestoneId,
                    DependsOnTitle = dependency?.Title,
                    BlockerReason = milestone.BlockerReason,
                    BlockerReportedAt = milestone.BlockerReportedAt,
                    Group = group,
                    Reason = BuildReason(milestone, group, dependency, groups, todayDate)
                };
                snapshot.Milestones.Add(item);

                if (group == ProgressGroups.Completed) snapshot.CompletedCount++;
                else if (group == ProgressGroups.AwaitingReview) snapshot.AwaitingReviewCount++;
                else if (group == ProgressGroups.Overdue) snapshot.OverdueCount++;
                else if (group == ProgressGroups.Blocked) snapshot.BlockedCount++;
                else if (group == ProgressGroups.InProgress) snapshot.InProgressCount++;
                else snapshot.PendingCount++;
            }

            // Problems are shown first; the same due date keeps a stable order.
            snapshot.Milestones = snapshot.Milestones
                .OrderBy(m => GroupDisplayOrder(m.Group))
                .ThenBy(m => m.DueDate)
                .ThenBy(m => m.MilestoneId)
                .ToList();

            snapshot.Summary = GetSummary(snapshot);
            return snapshot;
        }

        public async Task<string?> ReportBlockerAsync(int milestoneId, string? reason)
        {
            var milestone = await _context.Milestones
                .Include(m => m.Project)
                .FirstOrDefaultAsync(m => m.MilestoneId == milestoneId);

            if (milestone?.Project == null)
            {
                return "Milestone not found.";
            }

            var project = milestone.Project;

            // Rule 1: blockers are only for Pending or InProgress milestones in an active project.
            if (project.Status != ProjectStatuses.Approved && project.Status != ProjectStatuses.InProgress)
            {
                return "Blockers can only be reported while the project is approved or in progress.";
            }
            if (milestone.Status != MilestoneStatuses.Pending && milestone.Status != MilestoneStatuses.InProgress)
            {
                return "Blockers can only be reported for pending or in-progress milestones.";
            }

            // Rule 2: the reason is required and must be 10 to 500 characters.
            string cleanedReason = reason?.Trim() ?? string.Empty;
            if (cleanedReason.Length == 0)
            {
                return "Blocker reason is required.";
            }
            if (cleanedReason.Length < 10 || cleanedReason.Length > 500)
            {
                return "Blocker reason must be between 10 and 500 characters.";
            }

            // Rule 2: only one open blocker per milestone.
            if (!string.IsNullOrWhiteSpace(milestone.BlockerReason))
            {
                return "This milestone already has an open blocker.";
            }

            // Rule 3: reporting sets the reason and the report time.
            milestone.BlockerReason = cleanedReason;
            milestone.BlockerReportedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // Rule 5: tell the project's supervisor after the blocker is saved.
            if (!string.IsNullOrWhiteSpace(project.SupervisorId))
            {
                string message = Truncate($"{milestone.Title}: {cleanedReason}", 500);
                await _notificationService.NotifyAsync(
                    new[] { project.SupervisorId },
                    NotificationTypes.Milestone,
                    "Blocker reported",
                    message,
                    $"/Progress/Details/{project.ProjectId}");
            }

            return null;
        }

        public async Task<string?> ResolveBlockerAsync(int milestoneId)
        {
            var milestone = await _context.Milestones
                .Include(m => m.Project)
                .FirstOrDefaultAsync(m => m.MilestoneId == milestoneId);

            if (milestone?.Project == null)
            {
                return "Milestone not found.";
            }

            var project = milestone.Project;

            // Rule 1: blockers are only changed while the project and milestone are active.
            if (project.Status != ProjectStatuses.Approved && project.Status != ProjectStatuses.InProgress)
            {
                return "Blockers can only be resolved while the project is approved or in progress.";
            }
            if (milestone.Status != MilestoneStatuses.Pending && milestone.Status != MilestoneStatuses.InProgress)
            {
                return "Blockers can only be resolved for pending or in-progress milestones.";
            }
            if (string.IsNullOrWhiteSpace(milestone.BlockerReason))
            {
                return "This milestone has no open blocker.";
            }

            // Rule 3: resolving clears both blocker fields.
            milestone.BlockerReason = null;
            milestone.BlockerReportedAt = null;
            await _context.SaveChangesAsync();

            // Rule 5: tell the accepted team members after the change is saved.
            var memberIds = await _context.TeamMemberships
                .AsNoTracking()
                .Where(m => m.TeamId == project.TeamId && m.Status == "Accepted")
                .Select(m => m.StudentId)
                .ToListAsync();

            await _notificationService.NotifyAsync(
                memberIds,
                NotificationTypes.Milestone,
                "Blocker resolved",
                $"{milestone.Title} is no longer blocked. You can continue working on it.",
                $"/Progress/Details/{project.ProjectId}");

            return null;
        }

        private static string GetGroup(Milestone milestone, Dictionary<int, Milestone> byId, DateTime todayDate)
        {
            if (milestone.Status == MilestoneStatuses.Completed)
            {
                return ProgressGroups.Completed;
            }
            if (milestone.Status == MilestoneStatuses.Submitted)
            {
                return ProgressGroups.AwaitingReview;
            }

            // Due today is not overdue.
            if (milestone.DueDate.Date < todayDate)
            {
                return ProgressGroups.Overdue;
            }

            // Blocked when it has its own blocker or a dependency chain has an unfinished problem.
            if (!string.IsNullOrWhiteSpace(milestone.BlockerReason))
            {
                return ProgressGroups.Blocked;
            }

            var current = milestone.DependsOnMilestoneId.HasValue
                ? byId.GetValueOrDefault(milestone.DependsOnMilestoneId.Value)
                : null;
            while (current != null)
            {
                // Stop at a finished or submitted dependency; it no longer blocks the chain.
                if (current.Status == MilestoneStatuses.Completed || current.Status == MilestoneStatuses.Submitted)
                {
                    break;
                }
                if (!string.IsNullOrWhiteSpace(current.BlockerReason) || current.DueDate.Date < todayDate)
                {
                    return ProgressGroups.Blocked;
                }
                current = current.DependsOnMilestoneId.HasValue
                    ? byId.GetValueOrDefault(current.DependsOnMilestoneId.Value)
                    : null;
            }

            if (milestone.Status == MilestoneStatuses.InProgress)
            {
                return ProgressGroups.InProgress;
            }
            return ProgressGroups.Pending;
        }

        private static string? BuildReason(
            Milestone milestone,
            string group,
            Milestone? dependency,
            Dictionary<int, string> groups,
            DateTime todayDate)
        {
            if (group == ProgressGroups.Overdue)
            {
                int days = (todayDate - milestone.DueDate.Date).Days;
                return days == 1 ? "1 day overdue" : $"{days} days overdue";
            }

            if (group == ProgressGroups.AwaitingReview)
            {
                return "Waiting for the supervisor to review.";
            }

            if (group == ProgressGroups.Blocked)
            {
                // The team's own blocker text is the reason.
                if (!string.IsNullOrWhiteSpace(milestone.BlockerReason))
                {
                    return milestone.BlockerReason.Trim();
                }

                if (dependency != null)
                {
                    string dependencyGroup = groups.GetValueOrDefault(dependency.MilestoneId) ?? ProgressGroups.Pending;
                    if (dependencyGroup == ProgressGroups.Overdue)
                    {
                        return $"Waiting on {dependency.Title}, which is overdue";
                    }
                    if (dependencyGroup == ProgressGroups.Blocked)
                    {
                        return $"Waiting on {dependency.Title}, which is blocked";
                    }
                    return $"Waiting on {dependency.Title}";
                }
            }

            return null;
        }

        private static string GetSummary(ProgressSnapshotViewModel snapshot)
        {
            if (snapshot.TotalCount == 0) return ProgressSummaries.NoPlanYet;
            if (snapshot.CompletedCount == snapshot.TotalCount) return ProgressSummaries.Complete;
            if (snapshot.OverdueCount > 0) return ProgressSummaries.AtRisk;
            if (snapshot.BlockedCount > 0) return ProgressSummaries.Blocked;
            return ProgressSummaries.OnTrack;
        }

        private static int GroupDisplayOrder(string group)
        {
            if (group == ProgressGroups.Overdue) return 0;
            if (group == ProgressGroups.Blocked) return 1;
            if (group == ProgressGroups.AwaitingReview) return 2;
            if (group == ProgressGroups.InProgress) return 3;
            if (group == ProgressGroups.Pending) return 4;
            return 5;
        }

        private static string Truncate(string value, int maxLength)
        {
            return value.Length <= maxLength ? value : value[..maxLength];
        }
    }
}
