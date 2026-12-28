using CPTMS.Data;
using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Services
{
    public class MilestoneService : IMilestoneService
    {
        private readonly ApplicationDbContext _context;
        private readonly INotificationService _notificationService;

        public MilestoneService(ApplicationDbContext context, INotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public async Task<string?> CreateAsync(int projectId, MilestoneFormViewModel model)
        {
            var project = await _context.Projects.FirstOrDefaultAsync(p => p.ProjectId == projectId);
            if (project == null)
            {
                return "Project not found.";
            }

            // Rule 1: the plan can change only while the project is Approved or InProgress.
            var planError = CheckPlanEditable(project.Status);
            if (planError != null)
            {
                return planError;
            }

            var fieldError = ValidateForm(model);
            if (fieldError != null)
            {
                return fieldError;
            }

            if (ProjectStages.IsMainStage(model.Title))
            {
                return $"{model.Title.Trim()} is a main stage that every project already has. Choose another title.";
            }

            var dueDate = model.DueDate!.Value.Date;

            // Rule 3: a new due date cannot be in the past.
            if (dueDate < DateTime.Today)
            {
                return "The due date cannot be in the past.";
            }

            var milestones = await _context.Milestones
                .AsNoTracking()
                .Where(m => m.ProjectId == projectId)
                .ToListAsync();

            // Rules 4, 5 and 6: the dependency must be in this project and must not create a loop or date problem.
            var dependencyError = ValidateDependency(milestones, 0, model.DependsOnMilestoneId, dueDate, false);
            if (dependencyError != null)
            {
                return dependencyError;
            }

            _context.Milestones.Add(new Milestone
            {
                ProjectId = projectId,
                Title = model.Title.Trim(),
                Description = CleanText(model.Description),
                ExpectedDeliverable = model.ExpectedDeliverable!.Trim(),
                DueDate = dueDate,
                Status = MilestoneStatuses.Pending,
                DependsOnMilestoneId = model.DependsOnMilestoneId,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return null;
        }

        public async Task<string?> EditAsync(int milestoneId, MilestoneFormViewModel model)
        {
            var milestone = await _context.Milestones.FirstOrDefaultAsync(m => m.MilestoneId == milestoneId);
            if (milestone == null)
            {
                return "Milestone not found.";
            }

            var project = await _context.Projects.FirstOrDefaultAsync(p => p.ProjectId == milestone.ProjectId);
            if (project == null)
            {
                return "Project not found.";
            }

            // Rule 1: the plan can change only while the project is Approved or InProgress.
            var planError = CheckPlanEditable(project.Status);
            if (planError != null)
            {
                return planError;
            }

            // Rule 7: only Pending and InProgress milestones can be edited.
            if (milestone.Status != MilestoneStatuses.Pending && milestone.Status != MilestoneStatuses.InProgress)
            {
                return "Only pending or in-progress milestones can be edited.";
            }

            // Rule 7: the dependency can change only while the milestone is Pending.
            if (milestone.Status != MilestoneStatuses.Pending &&
                model.DependsOnMilestoneId != milestone.DependsOnMilestoneId)
            {
                return "The dependency can only be changed while the milestone is pending.";
            }

            var fieldError = ValidateForm(model);
            if (fieldError != null)
            {
                return fieldError;
            }

            var dueDate = model.DueDate!.Value.Date;

            // Rule 3: when editing, check the past date only when the date actually changed.
            if (dueDate != milestone.DueDate.Date && dueDate < DateTime.Today)
            {
                return "The due date cannot be in the past.";
            }

            var milestones = await _context.Milestones
                .Where(m => m.ProjectId == milestone.ProjectId)
                .ToListAsync();

            // Rules 4, 5 and 6, including the milestones that depend on this one.
            var dependencyError = ValidateDependency(milestones, milestone.MilestoneId, model.DependsOnMilestoneId, dueDate, true);
            if (dependencyError != null)
            {
                return dependencyError;
            }

            if (ProjectStages.IsMainStage(milestone.Title) && model.Title.Trim() != milestone.Title)
            {
                return $"{milestone.Title} is a main stage of every project, so its name cannot change.";
            }

            if (!ProjectStages.IsMainStage(milestone.Title) && ProjectStages.IsMainStage(model.Title))
            {
                return $"{model.Title.Trim()} is a main stage that every project already has. Choose another title.";
            }

            milestone.Title = model.Title.Trim();
            milestone.Description = CleanText(model.Description);
            milestone.ExpectedDeliverable = model.ExpectedDeliverable!.Trim();
            milestone.DueDate = dueDate;

            // The dependency was already checked to be unchanged for non-Pending milestones.
            if (milestone.Status == MilestoneStatuses.Pending)
            {
                milestone.DependsOnMilestoneId = model.DependsOnMilestoneId;
            }

            await _context.SaveChangesAsync();
            return null;
        }

        public async Task<string?> DeleteAsync(int milestoneId)
        {
            var milestone = await _context.Milestones.FirstOrDefaultAsync(m => m.MilestoneId == milestoneId);
            if (milestone == null)
            {
                return "Milestone not found.";
            }

            var project = await _context.Projects.FirstOrDefaultAsync(p => p.ProjectId == milestone.ProjectId);
            if (project == null)
            {
                return "Project not found.";
            }

            // Rule 1: the plan can change only while the project is Approved or InProgress.
            var planError = CheckPlanEditable(project.Status);
            if (planError != null)
            {
                return planError;
            }

            if (ProjectStages.IsMainStage(milestone.Title))
            {
                return $"{milestone.Title} is a main stage of every project, so it cannot be deleted.";
            }

            // When another milestone depends on this one, name it in the message.
            var dependents = await _context.Milestones
                .AsNoTracking()
                .Where(m => m.ProjectId == milestone.ProjectId &&
                            m.DependsOnMilestoneId == milestoneId &&
                            m.MilestoneId != milestoneId)
                .ToListAsync();

            if (dependents.Count > 0)
            {
                string names = string.Join(", ", dependents.Select(d => $"\"{d.Title}\""));
                if (dependents.Count == 1)
                {
                    return $"This milestone cannot be deleted because {names} depends on it.";
                }
                return $"This milestone cannot be deleted because {names} depend on it.";
            }

            // Rule 8: only a Pending milestone can be deleted.
            if (milestone.Status != MilestoneStatuses.Pending)
            {
                return "Only pending milestones can be deleted.";
            }

            _context.Milestones.Remove(milestone);
            await _context.SaveChangesAsync();
            return null;
        }

        public async Task<string?> ChangeStatusAsync(int milestoneId, string newStatus)
        {
            var milestone = await _context.Milestones
                .Include(m => m.Project)
                .FirstOrDefaultAsync(m => m.MilestoneId == milestoneId);

            if (milestone?.Project == null)
            {
                return "Milestone not found.";
            }

            var project = milestone.Project;

            // Rule 1: status changes only in Approved or InProgress projects.
            var planError = CheckPlanEditable(project.Status);
            if (planError != null)
            {
                return planError;
            }

            var milestones = await _context.Milestones
                .AsNoTracking()
                .Where(m => m.ProjectId == project.ProjectId)
                .ToListAsync();

            // Accepted member starts a pending milestone when its dependency is completed.
            if (milestone.Status == MilestoneStatuses.Pending && newStatus == MilestoneStatuses.InProgress)
            {
                if (milestone.DependsOnMilestoneId.HasValue)
                {
                    var dependency = milestones.FirstOrDefault(m => m.MilestoneId == milestone.DependsOnMilestoneId.Value);
                    if (dependency != null && dependency.Status != MilestoneStatuses.Completed)
                    {
                        return $"This milestone cannot start until \"{dependency.Title}\" is completed.";
                    }
                }

                milestone.Status = MilestoneStatuses.InProgress;

                // The first milestone to start moves the project from Approved to InProgress.
                if (project.Status == ProjectStatuses.Approved)
                {
                    project.Status = ProjectStatuses.InProgress;
                }

                await _context.SaveChangesAsync();
                return null;
            }

            // Accepted member submits an in-progress milestone when it has no open blocker.
            if (milestone.Status == MilestoneStatuses.InProgress && newStatus == MilestoneStatuses.Submitted)
            {
                if (!string.IsNullOrWhiteSpace(milestone.BlockerReason))
                {
                    return "Resolve the open blocker before submitting this milestone.";
                }

                milestone.Status = MilestoneStatuses.Submitted;
                milestone.SubmittedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                await NotifySubmittedAsync(project, milestone);
                return null;
            }

            // The project's supervisor marks a submitted milestone completed.
            if (milestone.Status == MilestoneStatuses.Submitted && newStatus == MilestoneStatuses.Completed)
            {
                milestone.Status = MilestoneStatuses.Completed;
                milestone.CompletedAt = DateTime.UtcNow;

                bool isLastOne = milestones.All(m => m.MilestoneId == milestoneId || m.Status == MilestoneStatuses.Completed);
                if (isLastOne && milestones.Any(m => m.Title == ProjectStages.FinalDefense))
                {
                    await CloseProjectAsync(project);
                }

                await _context.SaveChangesAsync();
                await NotifyMembersAsync(project, "Milestone completed", $"{milestone.Title} has been marked as completed.");
                return null;
            }

            // The project's supervisor sends a submitted milestone back for more work.
            if (milestone.Status == MilestoneStatuses.Submitted && newStatus == MilestoneStatuses.InProgress)
            {
                milestone.Status = MilestoneStatuses.InProgress;
                milestone.SubmittedAt = null;
                await _context.SaveChangesAsync();
                await NotifyMembersAsync(project, "Milestone sent back", $"{milestone.Title} was sent back for more work.");
                return null;
            }

            return "This status change is not allowed.";
        }

        // The project is finished, so the supervisor gets the slot back.
        private async Task CloseProjectAsync(Project project)
        {
            project.Status = ProjectStatuses.Completed;

            var profile = await _context.FacultyProfiles.FirstOrDefaultAsync(p => p.UserId == project.SupervisorId);
            if (profile != null)
            {
                profile.CurrentSupervisionLoad = Math.Max(0, profile.CurrentSupervisionLoad - 1);
            }
        }

        private static string? CheckPlanEditable(string projectStatus)
        {
            if (projectStatus == ProjectStatuses.Draft ||
                projectStatus == ProjectStatuses.Submitted ||
                projectStatus == ProjectStatuses.UnderReview)
            {
                return "You can add milestones once the proposal is approved.";
            }

            if (projectStatus == ProjectStatuses.Completed || projectStatus == ProjectStatuses.Archived)
            {
                return "This project is completed or archived, so the plan is read-only.";
            }

            return null;
        }

        private static string? ValidateForm(MilestoneFormViewModel model)
        {
            if (string.IsNullOrWhiteSpace(model.Title))
            {
                return "Title is required.";
            }
            if (model.Title.Trim().Length > 150)
            {
                return "Title cannot exceed 150 characters.";
            }
            if (!string.IsNullOrWhiteSpace(model.Description) && model.Description.Trim().Length > 1000)
            {
                return "Description cannot exceed 1000 characters.";
            }
            if (string.IsNullOrWhiteSpace(model.ExpectedDeliverable))
            {
                return "Expected deliverable is required.";
            }
            if (model.ExpectedDeliverable.Trim().Length > 300)
            {
                return "Expected deliverable cannot exceed 300 characters.";
            }
            if (!model.DueDate.HasValue)
            {
                return "Due date is required.";
            }
            return null;
        }

        private static string? ValidateDependency(
            List<Milestone> milestones,
            int milestoneId,
            int? dependsOnMilestoneId,
            DateTime dueDate,
            bool checkDependents)
        {
            if (dependsOnMilestoneId.HasValue)
            {
                // Rule 4: a milestone cannot depend on itself.
                if (milestoneId > 0 && dependsOnMilestoneId.Value == milestoneId)
                {
                    return "A milestone cannot depend on itself.";
                }

                // Rule 4: the dependency must belong to the same project.
                var dependency = milestones.FirstOrDefault(m => m.MilestoneId == dependsOnMilestoneId.Value);
                if (dependency == null)
                {
                    return "The dependency must be a milestone in the same project.";
                }

                // Rule 5: walk back through the chain. Reaching this milestone again means a loop.
                var current = dependency;
                while (current != null)
                {
                    if (current.MilestoneId == milestoneId)
                    {
                        return "This would make the milestones depend on each other in a loop.";
                    }
                    current = current.DependsOnMilestoneId.HasValue
                        ? milestones.FirstOrDefault(m => m.MilestoneId == current.DependsOnMilestoneId.Value)
                        : null;
                }

                // Rule 6: a milestone cannot be due before the milestone it depends on.
                if (dueDate.Date < dependency.DueDate.Date)
                {
                    return $"This milestone cannot be due before \"{dependency.Title}\" because it depends on it.";
                }
            }

            if (checkDependents)
            {
                // Rule 6 on edit: a dependent milestone cannot become due before this one.
                foreach (var dependent in milestones.Where(m => m.DependsOnMilestoneId == milestoneId && m.MilestoneId != milestoneId))
                {
                    if (dependent.DueDate.Date < dueDate.Date)
                    {
                        return $"This milestone cannot be due after \"{dependent.Title}\", which depends on it.";
                    }
                }
            }

            return null;
        }

        private async Task NotifySubmittedAsync(Project project, Milestone milestone)
        {
            if (string.IsNullOrWhiteSpace(project.SupervisorId))
            {
                return;
            }

            await _notificationService.NotifyAsync(
                new[] { project.SupervisorId },
                NotificationTypes.Milestone,
                "Milestone submitted",
                $"{milestone.Title} has been submitted for your review.",
                $"/Milestones/Plan/{project.ProjectId}");
        }

        private async Task NotifyMembersAsync(Project project, string title, string message)
        {
            var memberIds = await _context.TeamMemberships
                .AsNoTracking()
                .Where(m => m.TeamId == project.TeamId && m.Status == "Accepted")
                .Select(m => m.StudentId)
                .ToListAsync();

            await _notificationService.NotifyAsync(
                memberIds,
                NotificationTypes.Milestone,
                title,
                message,
                $"/Milestones/Plan/{project.ProjectId}");
        }

        private static string? CleanText(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
