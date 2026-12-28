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
    public class MilestonesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IMilestoneService _milestoneService;

        public MilestonesController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IMilestoneService milestoneService)
        {
            _context = context;
            _userManager = userManager;
            _milestoneService = milestoneService;
        }

        // GET: /Milestones
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            if (User.IsInRole("Coordinator") || User.IsInRole("Administrator") || User.IsInRole("Supervisor"))
            {
                var query = _context.Projects
                    .AsNoTracking()
                    .Include(p => p.Team)
                    .Include(p => p.Supervisor)
                    .Include(p => p.Milestones)
                    .AsQueryable();

                // Supervisors see only their own projects; coordinators and administrators see all.
                if (!User.IsInRole("Coordinator") && !User.IsInRole("Administrator"))
                {
                    query = query.Where(p => p.SupervisorId == userId);
                }

                var projects = await query.OrderBy(p => p.Title).ToListAsync();
                var rows = new List<MilestoneProjectRowViewModel>();
                foreach (var project in projects)
                {
                    rows.Add(new MilestoneProjectRowViewModel
                    {
                        ProjectId = project.ProjectId,
                        ProjectTitle = project.Title,
                        ProjectType = project.Type,
                        TeamName = project.Team?.Name ?? "Unknown team",
                        ProjectStatus = project.Status,
                        SupervisorName = project.Supervisor?.FullName,
                        MilestoneCount = project.Milestones.Count,
                        CompletedCount = project.Milestones.Count(m => m.Status == MilestoneStatuses.Completed)
                    });
                }

                return View(new MilestoneIndexViewModel { Projects = rows });
            }

            if (User.IsInRole("Student"))
            {
                // Students go straight to their project's plan.
                var membership = await _context.TeamMemberships
                    .AsNoTracking()
                    .FirstOrDefaultAsync(m => m.StudentId == userId && m.Status == "Accepted");

                if (membership != null)
                {
                    var project = await _context.Projects
                        .AsNoTracking()
                        .FirstOrDefaultAsync(p => p.TeamId == membership.TeamId);
                    if (project != null)
                    {
                        return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
                    }
                }

                string? message = membership == null
                    ? "You are not in an accepted team yet. Join or create a team to start a project plan."
                    : "Your team does not have a project plan yet. Once a supervisor is assigned to your team, your project plan will appear here.";

                return View(new MilestoneIndexViewModel { StudentMessage = message });
            }

            return Forbid();
        }

        // GET: /Milestones/Plan/{id}
        [HttpGet]
        public async Task<IActionResult> Plan(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var project = await _context.Projects
                .AsNoTracking()
                .Include(p => p.Team)
                    .ThenInclude(t => t!.Members)
                .Include(p => p.Supervisor)
                .FirstOrDefaultAsync(p => p.ProjectId == id);

            if (project?.Team == null)
            {
                return NotFound();
            }

            var membership = project.Team.Members
                .FirstOrDefault(m => m.StudentId == userId && m.Status == "Accepted");
            bool isMember = membership != null;
            bool isLeader = membership != null && membership.MembershipRole == "Leader";
            bool isSupervisor = project.SupervisorId == userId;
            bool isCoordinatorOrAdmin = User.IsInRole("Coordinator") || User.IsInRole("Administrator");

            // Only accepted members, the project's supervisor, coordinator and administrator can open the plan.
            if (!isMember && !isSupervisor && !isCoordinatorOrAdmin)
            {
                return Forbid();
            }

            var milestones = await _context.Milestones
                .AsNoTracking()
                .Where(m => m.ProjectId == id)
                .OrderBy(m => m.DueDate)
                .ThenBy(m => m.MilestoneId)
                .ToListAsync();

            var model = BuildPlanViewModel(project, milestones, isMember, isLeader, isSupervisor, isCoordinatorOrAdmin);
            return View(model);
        }

        // GET: /Milestones/Create?projectId=1
        [HttpGet]
        public async Task<IActionResult> Create(int projectId)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var project = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProjectId == projectId);
            if (project == null)
            {
                return NotFound();
            }

            // Only the team leader or the project's supervisor can add milestones.
            if (!await CanManagePlanAsync(project, userId))
            {
                return Forbid();
            }

            if (!IsPlanEditable(project.Status))
            {
                return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
            }

            var model = new MilestoneFormViewModel
            {
                ProjectId = project.ProjectId,
                ProjectTitle = project.Title,
                ProjectStatus = project.Status
            };
            await PrepareCreateFormAsync(model, project);
            return View(model);
        }

        // POST: /Milestones/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(MilestoneFormViewModel model)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var project = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProjectId == model.ProjectId);
            if (project == null)
            {
                return NotFound();
            }

            // Check leadership or supervision again on POST; never trust a hidden field.
            if (!await CanManagePlanAsync(project, userId))
            {
                return Forbid();
            }

            if (!IsPlanEditable(project.Status))
            {
                TempData["ErrorMessage"] = GetPlanMessage(project.Status);
                return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
            }

            if (!ModelState.IsValid)
            {
                await PrepareCreateFormAsync(model, project);
                return View(model);
            }

            var error = await _milestoneService.CreateAsync(project.ProjectId, model);
            if (error != null)
            {
                ModelState.AddModelError(string.Empty, error);
                await PrepareCreateFormAsync(model, project);
                return View(model);
            }

            TempData["SuccessMessage"] = "Milestone added.";
            return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
        }

        // GET: /Milestones/Edit/{id}
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var milestone = await _context.Milestones
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.MilestoneId == id);
            if (milestone == null)
            {
                return NotFound();
            }

            var project = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProjectId == milestone.ProjectId);
            if (project == null)
            {
                return NotFound();
            }

            if (!await CanManagePlanAsync(project, userId))
            {
                return Forbid();
            }

            if (!IsPlanEditable(project.Status))
            {
                return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
            }

            // Only Pending and InProgress milestones can be edited.
            if (milestone.Status != MilestoneStatuses.Pending && milestone.Status != MilestoneStatuses.InProgress)
            {
                TempData["WarningMessage"] = "Only pending or in-progress milestones can be edited.";
                return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
            }

            var model = new MilestoneFormViewModel
            {
                ProjectId = project.ProjectId,
                MilestoneId = milestone.MilestoneId,
                ProjectTitle = project.Title,
                ProjectStatus = project.Status,
                MilestoneStatus = milestone.Status,
                Title = milestone.Title,
                Description = milestone.Description,
                ExpectedDeliverable = milestone.ExpectedDeliverable,
                DueDate = milestone.DueDate,
                DependsOnMilestoneId = milestone.DependsOnMilestoneId
            };
            await PrepareEditFormAsync(model, milestone, project);
            return View(model);
        }

        // POST: /Milestones/Edit/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, MilestoneFormViewModel model)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var milestone = await _context.Milestones
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.MilestoneId == id);
            if (milestone == null)
            {
                return NotFound();
            }

            var project = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProjectId == milestone.ProjectId);
            if (project == null)
            {
                return NotFound();
            }

            if (!await CanManagePlanAsync(project, userId))
            {
                return Forbid();
            }

            if (!IsPlanEditable(project.Status))
            {
                TempData["ErrorMessage"] = GetPlanMessage(project.Status);
                return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
            }

            if (milestone.Status != MilestoneStatuses.Pending && milestone.Status != MilestoneStatuses.InProgress)
            {
                TempData["ErrorMessage"] = "Only pending or in-progress milestones can be edited.";
                return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
            }

            // Use the route id and the milestone's real project; ignore tampered hidden values.
            model.MilestoneId = milestone.MilestoneId;
            model.ProjectId = project.ProjectId;

            if (!ModelState.IsValid)
            {
                await PrepareEditFormAsync(model, milestone, project);
                return View(model);
            }

            var error = await _milestoneService.EditAsync(milestone.MilestoneId, model);
            if (error != null)
            {
                ModelState.AddModelError(string.Empty, error);
                await PrepareEditFormAsync(model, milestone, project);
                return View(model);
            }

            TempData["SuccessMessage"] = "Milestone updated.";
            return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
        }

        // POST: /Milestones/Delete/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var milestone = await _context.Milestones
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.MilestoneId == id);
            if (milestone == null)
            {
                return NotFound();
            }

            var project = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProjectId == milestone.ProjectId);
            if (project == null)
            {
                return NotFound();
            }

            if (!await CanManagePlanAsync(project, userId))
            {
                return Forbid();
            }

            var error = await _milestoneService.DeleteAsync(milestone.MilestoneId);
            if (error != null)
            {
                TempData["ErrorMessage"] = error;
            }
            else
            {
                TempData["SuccessMessage"] = "Milestone deleted.";
            }

            return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
        }

        // POST: /Milestones/ChangeStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeStatus(MilestoneStatusChangeViewModel model)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var milestone = await _context.Milestones
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.MilestoneId == model.MilestoneId);
            if (milestone == null)
            {
                return NotFound();
            }

            var project = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProjectId == milestone.ProjectId);
            if (project == null)
            {
                return NotFound();
            }

            bool isMember = await IsAcceptedMemberAsync(project.TeamId, userId);
            bool isSupervisor = project.SupervisorId == userId;

            // Only accepted members or the project's supervisor can change milestone status.
            if (!isMember && !isSupervisor)
            {
                return Forbid();
            }

            // Check who may make this transition before calling the service.
            bool isMemberTransition =
                (milestone.Status == MilestoneStatuses.Pending && model.NewStatus == MilestoneStatuses.InProgress) ||
                (milestone.Status == MilestoneStatuses.InProgress && model.NewStatus == MilestoneStatuses.Submitted);
            bool isSupervisorTransition =
                milestone.Status == MilestoneStatuses.Submitted &&
                (model.NewStatus == MilestoneStatuses.Completed || model.NewStatus == MilestoneStatuses.InProgress);

            if (isMemberTransition && !isMember)
            {
                return Forbid();
            }
            if (isSupervisorTransition && !isSupervisor)
            {
                return Forbid();
            }

            var error = await _milestoneService.ChangeStatusAsync(milestone.MilestoneId, model.NewStatus);
            if (error != null)
            {
                TempData["ErrorMessage"] = error;
            }
            else
            {
                TempData["SuccessMessage"] = "Milestone status updated.";
            }

            return RedirectToAction(nameof(Plan), new { id = project.ProjectId });
        }

        private async Task<bool> CanManagePlanAsync(Project project, string userId)
        {
            if (project.SupervisorId == userId)
            {
                return true;
            }

            // Only an accepted team leader can manage plan items for the team.
            return await _context.TeamMemberships
                .AsNoTracking()
                .AnyAsync(m => m.TeamId == project.TeamId &&
                               m.StudentId == userId &&
                               m.Status == "Accepted" &&
                               m.MembershipRole == "Leader");
        }

        private async Task<bool> IsAcceptedMemberAsync(int teamId, string userId)
        {
            return await _context.TeamMemberships
                .AsNoTracking()
                .AnyAsync(m => m.TeamId == teamId && m.StudentId == userId && m.Status == "Accepted");
        }

        private async Task PrepareCreateFormAsync(MilestoneFormViewModel model, Project project)
        {
            model.ProjectId = project.ProjectId;
            model.ProjectTitle = project.Title;
            model.ProjectStatus = project.Status;
            model.MilestoneId = null;
            model.MilestoneStatus = null;
            model.CanChangeDependency = true;
            model.CurrentDependencyTitle = null;
            await FillDependencyOptionsAsync(model, project.ProjectId, null);
        }

        private async Task PrepareEditFormAsync(MilestoneFormViewModel model, Milestone milestone, Project project)
        {
            model.ProjectId = project.ProjectId;
            model.MilestoneId = milestone.MilestoneId;
            model.ProjectTitle = project.Title;
            model.ProjectStatus = project.Status;
            model.MilestoneStatus = milestone.Status;
            model.CanChangeDependency = milestone.Status == MilestoneStatuses.Pending;
            if (!model.CanChangeDependency)
            {
                model.DependsOnMilestoneId = milestone.DependsOnMilestoneId;
            }

            await FillDependencyOptionsAsync(model, project.ProjectId, milestone.MilestoneId);
            model.CurrentDependencyTitle = milestone.DependsOnMilestoneId.HasValue
                ? model.DependencyOptions.FirstOrDefault(o => o.MilestoneId == milestone.DependsOnMilestoneId.Value)?.Title
                : null;
        }

        private async Task FillDependencyOptionsAsync(MilestoneFormViewModel model, int projectId, int? excludeMilestoneId)
        {
            var query = _context.Milestones
                .AsNoTracking()
                .Where(m => m.ProjectId == projectId);

            if (excludeMilestoneId.HasValue)
            {
                query = query.Where(m => m.MilestoneId != excludeMilestoneId.Value);
            }

            var milestones = await query
                .OrderBy(m => m.DueDate)
                .ThenBy(m => m.Title)
                .ToListAsync();

            model.DependencyOptions = milestones.Select(m => new MilestoneOptionViewModel
            {
                MilestoneId = m.MilestoneId,
                Title = m.Title,
                DueDate = m.DueDate
            }).ToList();
        }

        private static bool IsPlanEditable(string projectStatus)
        {
            return projectStatus == ProjectStatuses.Approved || projectStatus == ProjectStatuses.InProgress;
        }

        private static string GetPlanMessage(string projectStatus)
        {
            if (projectStatus == ProjectStatuses.Draft ||
                projectStatus == ProjectStatuses.Submitted ||
                projectStatus == ProjectStatuses.UnderReview)
            {
                return "You can add milestones once the proposal is approved.";
            }
            if (projectStatus == ProjectStatuses.Completed)
            {
                return "This project is completed, so the plan is read-only.";
            }
            if (projectStatus == ProjectStatuses.Archived)
            {
                return "This project is archived, so the plan is read-only.";
            }
            return "This project is read-only.";
        }

        private static MilestonePlanViewModel BuildPlanViewModel(
            Project project,
            List<Milestone> milestones,
            bool isMember,
            bool isLeader,
            bool isSupervisor,
            bool isCoordinatorOrAdmin)
        {
            string? planMessage = IsPlanEditable(project.Status) ? null : GetPlanMessage(project.Status);
            bool planEditable = planMessage == null;
            bool canEditPlan = planEditable && (isLeader || isSupervisor);
            var milestoneById = milestones.ToDictionary(m => m.MilestoneId);

            var model = new MilestonePlanViewModel
            {
                ProjectId = project.ProjectId,
                ProjectTitle = project.Title,
                ProjectType = project.Type,
                TeamName = project.Team?.Name ?? "Unknown team",
                Department = project.Team?.Department ?? string.Empty,
                ProjectStatus = project.Status,
                SupervisorName = project.Supervisor?.FullName,
                IsAcceptedMember = isMember,
                IsLeader = isLeader,
                IsSupervisor = isSupervisor,
                IsCoordinatorOrAdmin = isCoordinatorOrAdmin,
                CanEditPlan = canEditPlan,
                PlanMessage = planMessage
            };

            foreach (var milestone in milestones)
            {
                Milestone? dependency = null;
                if (milestone.DependsOnMilestoneId.HasValue)
                {
                    milestoneById.TryGetValue(milestone.DependsOnMilestoneId.Value, out dependency);
                }

                bool isPending = milestone.Status == MilestoneStatuses.Pending;
                bool isInProgress = milestone.Status == MilestoneStatuses.InProgress;
                bool isSubmitted = milestone.Status == MilestoneStatuses.Submitted;
                bool hasDependency = milestone.DependsOnMilestoneId.HasValue;
                bool dependencyCompleted = dependency != null && dependency.Status == MilestoneStatuses.Completed;
                var dependents = milestones
                    .Where(m => m.DependsOnMilestoneId == milestone.MilestoneId && m.MilestoneId != milestone.MilestoneId)
                    .ToList();
                bool hasOpenBlocker = !string.IsNullOrWhiteSpace(milestone.BlockerReason);

                var item = new MilestonePlanItemViewModel
                {
                    MilestoneId = milestone.MilestoneId,
                    Title = milestone.Title,
                    Description = milestone.Description,
                    ExpectedDeliverable = milestone.ExpectedDeliverable,
                    DueDate = milestone.DueDate,
                    Status = milestone.Status,
                    DependsOnMilestoneId = milestone.DependsOnMilestoneId,
                    DependsOnTitle = dependency?.Title,
                    BlockerReason = milestone.BlockerReason,
                    BlockerReportedAt = milestone.BlockerReportedAt
                };

                // Only the team leader or the project's supervisor can edit or delete plan items.
                item.CanEdit = canEditPlan && (isPending || isInProgress);
                bool isMainStage = ProjectStages.IsMainStage(milestone.Title);
                item.CanDelete = canEditPlan && isPending && dependents.Count == 0 && !isMainStage;
                if (canEditPlan && isPending && dependents.Count > 0 && !isMainStage)
                {
                    string names = string.Join(", ", dependents.Select(d => $"\"{d.Title}\""));
                    item.DeleteBlockedReason = dependents.Count == 1
                        ? $"Cannot delete: {names} depends on it."
                        : $"Cannot delete: {names} depend on it.";
                }

                // A pending milestone can start only when its dependency is completed.
                if (isPending && hasDependency && !dependencyCompleted)
                {
                    string dependencyTitle = dependency?.Title ?? "the dependency";
                    item.CannotStartReason = $"Waiting on {dependencyTitle} to be completed.";
                }
                item.CanStart = planEditable && isMember && isPending && (!hasDependency || dependencyCompleted);

                // An open blocker stops the milestone being submitted.
                if (isInProgress && hasOpenBlocker)
                {
                    item.CannotSubmitReason = "Resolve the open blocker before submitting.";
                }
                item.CanSubmit = planEditable && isMember && isInProgress && !hasOpenBlocker;

                // Only the project's supervisor can complete or send back a submitted milestone.
                item.CanComplete = planEditable && isSupervisor && isSubmitted;
                item.CanSendBack = planEditable && isSupervisor && isSubmitted;

                model.Milestones.Add(item);
            }

            return model;
        }
    }
}
