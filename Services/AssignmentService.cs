using CPTMS.Data;
using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Services
{
    public class AssignmentService : IAssignmentService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEligibilityService _eligibilityService;
        private readonly IProjectService _projectService;
        private readonly INotificationService _notificationService;

        public AssignmentService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IEligibilityService eligibilityService,
            IProjectService projectService,
            INotificationService notificationService)
        {
            _context = context;
            _userManager = userManager;
            _eligibilityService = eligibilityService;
            _projectService = projectService;
            _notificationService = notificationService;
        }

        public async Task<string?> SavePreferencesAsync(int teamId, string studentId, List<SupervisorChoiceInput> choices)
        {
            var team = await _context.ProjectTeams
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.TeamId == teamId);

            // Rule 1: only an approved team can choose supervisors.
            if (team == null || !team.IsApproved)
            {
                return "Your team must be approved before you can choose supervisors.";
            }

            var accessError = await CheckPreferenceAccessAsync(teamId, studentId);
            if (accessError != null)
            {
                return accessError;
            }

            // Rule 3: the first choice is required and there can be at most three choices.
            if (choices == null || choices.Count == 0 || string.IsNullOrWhiteSpace(choices[0].SupervisorId))
            {
                return "Choose a first-choice supervisor.";
            }
            if (choices.Count > 3)
            {
                return "You can choose at most three supervisors.";
            }

            // Rule 4: blank slots are removed so the saved ranks have no gaps.
            var selectedChoices = GetSelectedChoices(choices);
            var validationError = await ValidateChoicesAsync(team, selectedChoices);
            if (validationError != null)
            {
                return validationError;
            }

            // Every check passed. Replace the team's choices and save once.
            await ReplacePreferencesAsync(teamId, selectedChoices);
            return null;
        }

        public async Task<string?> AssignAsync(
            int teamId,
            string supervisorId,
            string coordinatorId,
            string? decisionNote,
            bool conditionsChecked)
        {
            // Rules 1 to 9: every check runs before any record is changed.
            var error = await ValidateAssignmentAsync(teamId, supervisorId, decisionNote, conditionsChecked);
            if (error != null)
            {
                return error;
            }

            // Every check passed. Load the records and save all assignment changes together.
            var team = await _context.ProjectTeams
                .AsNoTracking()
                .Include(t => t.Members)
                .FirstAsync(t => t.TeamId == teamId);
            var supervisor = (await _userManager.FindByIdAsync(supervisorId))!;
            var profile = (await _context.FacultyProfiles.FirstOrDefaultAsync(p => p.UserId == supervisorId))!;
            var existingProject = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.TeamId == teamId);

            bool isChange = existingProject?.SupervisorId != null;
            string? cleanNote = string.IsNullOrWhiteSpace(decisionNote) ? null : decisionNote.Trim();

            await SaveAssignmentAsync(team, supervisor, profile, coordinatorId, cleanNote, isChange);
            return null;
        }

        private async Task<string?> CheckPreferenceAccessAsync(int teamId, string studentId)
        {
            var membership = await _context.TeamMemberships
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.TeamId == teamId && m.StudentId == studentId && m.Status == "Accepted");

            // Rule 2: only an accepted team leader can change the team's choices.
            if (membership == null)
            {
                return "Only accepted members of this team can choose supervisors.";
            }
            if (membership.MembershipRole != "Leader")
            {
                return "Only the team leader can save supervisor choices.";
            }

            // Rule 7: choices are locked once a supervisor is assigned.
            var project = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.TeamId == teamId);
            if (project != null && project.SupervisorId != null)
            {
                return "Your team already has a supervisor, so supervisor choices are locked.";
            }

            return null;
        }

        private async Task<string?> ValidateAssignmentAsync(
            int teamId,
            string supervisorId,
            string? decisionNote,
            bool conditionsChecked)
        {
            var team = await _context.ProjectTeams
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.TeamId == teamId);

            // Rule 1: the team must exist and be approved.
            if (team == null || !team.IsApproved)
            {
                return "The team does not exist or is not approved.";
            }

            // Rule 2: the team must pass the active eligibility rule.
            var eligibility = await _eligibilityService.EvaluateTeamAsync(teamId);
            if (!eligibility.IsEligible)
            {
                return $"This team is not eligible for supervisor assignment: {string.Join(" ", eligibility.FailureReasons)}";
            }

            // Rule 3: the chosen user must have the Supervisor role and a faculty profile.
            var supervisor = await _userManager.FindByIdAsync(supervisorId);
            if (supervisor == null || !await _userManager.IsInRoleAsync(supervisor, "Supervisor"))
            {
                return "The chosen user is not a registered supervisor.";
            }
            var profile = await _context.FacultyProfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.UserId == supervisorId);
            if (profile == null)
            {
                return "The chosen supervisor does not have a faculty profile.";
            }

            // Rule 4: the supervisor must belong to the team's department.
            if (!profile.Department.Equals(team.Department, StringComparison.OrdinalIgnoreCase))
            {
                return $"This supervisor is in {profile.Department}, which does not match the team's department ({team.Department}).";
            }

            // Rule 5: free-text eligibility conditions must be confirmed by the coordinator.
            if (!string.IsNullOrWhiteSpace(profile.EligibilityConditions) && !conditionsChecked)
            {
                return "Tick \"I have checked this supervisor's conditions\" before assigning this supervisor.";
            }

            return await ValidateProjectAndCapacityAsync(teamId, supervisorId, profile, decisionNote);
        }

        private async Task<string?> ValidateProjectAndCapacityAsync(
            int teamId,
            string supervisorId,
            FacultyProfile profile,
            string? decisionNote)
        {
            // Rules 6 and 7 need the existing project, so look it up before creating or changing anything.
            var existingProject = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.TeamId == teamId);

            // Rule 6: completed and archived projects cannot change supervisor.
            if (existingProject != null &&
                (existingProject.Status == ProjectStatuses.Completed || existingProject.Status == ProjectStatuses.Archived))
            {
                return "This project is completed or archived, so its supervisor cannot be changed.";
            }

            // Rule 7: the same supervisor cannot be assigned twice to one team.
            if (existingProject != null && existingProject.SupervisorId == supervisorId)
            {
                return "This supervisor is already assigned to this team.";
            }

            // Rule 8: changing a supervisor needs a decision note of at least 10 characters; 500 is the maximum.
            bool isChange = existingProject?.SupervisorId != null;
            string? cleanNote = string.IsNullOrWhiteSpace(decisionNote) ? null : decisionNote.Trim();
            if (isChange && (cleanNote == null || cleanNote.Length < 10))
            {
                return "A decision note of at least 10 characters is required when changing a supervisor.";
            }
            if (cleanNote != null && cleanNote.Length > 500)
            {
                return "The decision note cannot exceed 500 characters.";
            }

            // Rule 9: the supervisor needs a free slot under both limits.
            if (profile.CurrentSupervisionLoad >= profile.MaxSupervisionLoad ||
                profile.CurrentSupervisionLoad >= profile.ApprovedCapacityLimit)
            {
                return "This supervisor has no free slots.";
            }

            return null;
        }

        private static List<SupervisorChoiceInput> GetSelectedChoices(List<SupervisorChoiceInput> choices)
        {
            var selected = new List<SupervisorChoiceInput>();
            foreach (var choice in choices)
            {
                if (string.IsNullOrWhiteSpace(choice.SupervisorId))
                {
                    continue;
                }

                selected.Add(new SupervisorChoiceInput
                {
                    SupervisorId = choice.SupervisorId.Trim(),
                    Reason = string.IsNullOrWhiteSpace(choice.Reason) ? null : choice.Reason.Trim()
                });
            }
            return selected;
        }

        private async Task<string?> ValidateChoicesAsync(ProjectTeam team, List<SupervisorChoiceInput> selectedChoices)
        {
            // Rule 3: the same supervisor cannot be chosen twice.
            var chosenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var choice in selectedChoices)
            {
                if (!chosenIds.Add(choice.SupervisorId))
                {
                    return "The same supervisor cannot be chosen twice.";
                }
            }

            // Rule 8: each reason is optional, up to 300 characters.
            foreach (var choice in selectedChoices)
            {
                if (choice.Reason != null && choice.Reason.Length > 300)
                {
                    return "A reason cannot exceed 300 characters.";
                }
            }

            // Rule 5: each supervisor must have the Supervisor role, a profile, and the team's department.
            foreach (var choice in selectedChoices)
            {
                var supervisor = await _userManager.FindByIdAsync(choice.SupervisorId);
                if (supervisor == null || !await _userManager.IsInRoleAsync(supervisor, "Supervisor"))
                {
                    return "Each choice must be a registered supervisor.";
                }

                var profile = await _context.FacultyProfiles
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.UserId == choice.SupervisorId);
                if (profile == null)
                {
                    return $"{supervisor.FullName} does not have a faculty profile yet.";
                }
                if (!profile.Department.Equals(team.Department, StringComparison.OrdinalIgnoreCase))
                {
                    return $"{supervisor.FullName} is in {profile.Department}, which does not match your team's department ({team.Department}).";
                }
            }

            return null;
        }

        private async Task ReplacePreferencesAsync(int teamId, List<SupervisorChoiceInput> selectedChoices)
        {
            var existingPreferences = await _context.SupervisorPreferences
                .Where(p => p.TeamId == teamId)
                .ToListAsync();

            for (int index = 0; index < selectedChoices.Count; index++)
            {
                var choice = selectedChoices[index];
                int rank = index + 1;

                // Update an existing row in place so a unique (TeamId, SupervisorId) row is never duplicated.
                var existing = existingPreferences.FirstOrDefault(p => p.SupervisorId == choice.SupervisorId);
                if (existing != null)
                {
                    existing.Rank = rank;
                    existing.Reason = choice.Reason;
                    existing.CreatedAt = DateTime.UtcNow;
                    existingPreferences.Remove(existing);
                }
                else
                {
                    _context.SupervisorPreferences.Add(new SupervisorPreference
                    {
                        TeamId = teamId,
                        SupervisorId = choice.SupervisorId,
                        Rank = rank,
                        Reason = choice.Reason,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            _context.SupervisorPreferences.RemoveRange(existingPreferences);
            await _context.SaveChangesAsync();
        }

        private async Task SaveAssignmentAsync(
            ProjectTeam team,
            ApplicationUser supervisor,
            FacultyProfile newProfile,
            string coordinatorId,
            string? decisionNote,
            bool isChange)
        {
            var project = await _projectService.GetOrCreateForTeamAsync(team.TeamId);
            var previousSupervisorId = project.SupervisorId;

            // If the team already had a supervisor, free that slot and close the open assignment row.
            if (previousSupervisorId != null)
            {
                var previousProfile = await _context.FacultyProfiles
                    .FirstOrDefaultAsync(p => p.UserId == previousSupervisorId);
                if (previousProfile != null)
                {
                    previousProfile.CurrentSupervisionLoad = Math.Max(0, previousProfile.CurrentSupervisionLoad - 1);
                }

                var openAssignments = await _context.SupervisorAssignments
                    .Where(a => a.ProjectId == project.ProjectId && a.EndedAt == null)
                    .ToListAsync();
                foreach (var openAssignment in openAssignments)
                {
                    openAssignment.EndedAt = DateTime.UtcNow;
                }
            }

            project.SupervisorId = supervisor.Id;
            newProfile.CurrentSupervisionLoad += 1;
            _context.SupervisorAssignments.Add(new SupervisorAssignment
            {
                ProjectId = project.ProjectId,
                SupervisorId = supervisor.Id,
                AssignedById = coordinatorId,
                DecisionNote = decisionNote,
                AssignedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await SendAssignmentNotificationsAsync(team, supervisor, previousSupervisorId, isChange);
        }

        private async Task SendAssignmentNotificationsAsync(
            ProjectTeam team,
            ApplicationUser supervisor,
            string? previousSupervisorId,
            bool isChange)
        {
            var memberIds = team.Members
                .Where(m => m.Status == "Accepted")
                .Select(m => m.StudentId)
                .ToList();

            string title = isChange ? "Supervisor changed" : "Supervisor assigned";
            string memberMessage = isChange
                ? $"{team.Name}'s supervisor has been changed to {supervisor.FullName}."
                : $"{supervisor.FullName} has been assigned as supervisor for {team.Name}.";

            await _notificationService.NotifyAsync(
                memberIds,
                NotificationTypes.Assignment,
                title,
                memberMessage,
                "/Assignments");

            await _notificationService.NotifyAsync(
                new[] { supervisor.Id },
                NotificationTypes.Assignment,
                title,
                $"You have been assigned as supervisor for {team.Name}.",
                "/Assignments");

            if (previousSupervisorId != null)
            {
                await _notificationService.NotifyAsync(
                    new[] { previousSupervisorId },
                    NotificationTypes.Assignment,
                    title,
                    $"You are no longer the supervisor for {team.Name}.",
                    "/Assignments");
            }
        }
    }
}
