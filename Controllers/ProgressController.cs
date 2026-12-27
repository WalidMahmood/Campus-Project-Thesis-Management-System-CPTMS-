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
    public class ProgressController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IProgressService _progressService;

        public ProgressController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IProgressService progressService)
        {
            _context = context;
            _userManager = userManager;
            _progressService = progressService;
        }

        // GET: /Progress
        [HttpGet]
        public async Task<IActionResult> Index(string? summary)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            if (User.IsInRole("Coordinator") || User.IsInRole("Administrator"))
            {
                return View(await BuildProjectListAsync(null, summary, true));
            }

            if (User.IsInRole("Supervisor"))
            {
                return View(await BuildProjectListAsync(userId, null, false));
            }

            if (User.IsInRole("Student"))
            {
                // Students go straight to their own accepted team's project.
                var membership = await _context.TeamMemberships
                    .AsNoTracking()
                    .FirstOrDefaultAsync(m => m.StudentId == userId && m.Status == "Accepted");

                if (membership == null)
                {
                    return View(new ProgressIndexViewModel
                    {
                        StudentMessage = "You are not in an accepted team yet. Join or create a team to start tracking progress."
                    });
                }

                var project = await _context.Projects
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.TeamId == membership.TeamId);

                if (project == null)
                {
                    return View(new ProgressIndexViewModel
                    {
                        StudentMessage = "Your team does not have a project yet. Progress will appear here once your team has a project."
                    });
                }

                if (!IsTrackedProjectStatus(project.Status))
                {
                    return View(new ProgressIndexViewModel
                    {
                        StudentMessage = "Progress tracking will appear here once your project is approved."
                    });
                }

                return RedirectToAction(nameof(Details), new { id = project.ProjectId });
            }

            return Forbid();
        }

        // GET: /Progress/Details/{id}
        [HttpGet]
        public async Task<IActionResult> Details(int id)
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
                .Include(p => p.Milestones)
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

            // Only accepted members, the project's supervisor, coordinator and administrator can open progress.
            if (!isMember && !isSupervisor && !isCoordinatorOrAdmin)
            {
                return Forbid();
            }

            var progress = _progressService.Calculate(project.Milestones, DateTime.Today);
            bool projectActive = project.Status == ProjectStatuses.Approved || project.Status == ProjectStatuses.InProgress;

            foreach (var item in progress.Milestones)
            {
                bool milestoneActive = item.Status == MilestoneStatuses.Pending || item.Status == MilestoneStatuses.InProgress;
                bool canChangeBlocker = projectActive && milestoneActive;

                // Accepted members can report blockers; leaders and the project's supervisor can resolve them.
                item.CanReportBlocker = canChangeBlocker && isMember && !item.HasOpenBlocker;
                item.CanResolveBlocker = canChangeBlocker && (isLeader || isSupervisor) && item.HasOpenBlocker;
            }

            var model = new ProgressDetailsViewModel
            {
                ProjectId = project.ProjectId,
                ProjectTitle = project.Title,
                ProjectType = project.Type,
                TeamName = project.Team.Name,
                Department = project.Team.Department ?? string.Empty,
                ProjectStatus = project.Status,
                SupervisorName = project.Supervisor?.FullName,
                IsAcceptedMember = isMember,
                IsLeader = isLeader,
                IsSupervisor = isSupervisor,
                IsCoordinatorOrAdmin = isCoordinatorOrAdmin,
                Progress = progress
            };

            return View(model);
        }

        // POST: /Progress/ReportBlocker
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReportBlocker(ReportBlockerViewModel model)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var milestone = await _context.Milestones
                .AsNoTracking()
                .Include(m => m.Project)
                .FirstOrDefaultAsync(m => m.MilestoneId == model.MilestoneId);

            if (milestone?.Project == null)
            {
                return NotFound();
            }

            // Only accepted members of the milestone's project team can report a blocker.
            if (!await IsAcceptedMemberAsync(milestone.Project.TeamId, userId))
            {
                return Forbid();
            }

            var error = await _progressService.ReportBlockerAsync(milestone.MilestoneId, model.Reason);
            if (error != null)
            {
                TempData["ErrorMessage"] = error;
            }
            else
            {
                TempData["SuccessMessage"] = "Blocker reported.";
            }

            return RedirectToAction(nameof(Details), new { id = milestone.ProjectId });
        }

        // POST: /Progress/ResolveBlocker
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResolveBlocker(ResolveBlockerViewModel model)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var milestone = await _context.Milestones
                .AsNoTracking()
                .Include(m => m.Project)
                .FirstOrDefaultAsync(m => m.MilestoneId == model.MilestoneId);

            if (milestone?.Project == null)
            {
                return NotFound();
            }

            // Only the team leader or the project's supervisor can resolve a blocker.
            bool isSupervisor = milestone.Project.SupervisorId == userId;
            bool isLeader = await _context.TeamMemberships
                .AsNoTracking()
                .AnyAsync(m => m.TeamId == milestone.Project.TeamId &&
                               m.StudentId == userId &&
                               m.Status == "Accepted" &&
                               m.MembershipRole == "Leader");

            if (!isSupervisor && !isLeader)
            {
                return Forbid();
            }

            var error = await _progressService.ResolveBlockerAsync(milestone.MilestoneId);
            if (error != null)
            {
                TempData["ErrorMessage"] = error;
            }
            else
            {
                TempData["SuccessMessage"] = "Blocker resolved.";
            }

            return RedirectToAction(nameof(Details), new { id = milestone.ProjectId });
        }

        private async Task<ProgressIndexViewModel> BuildProjectListAsync(
            string? supervisorId,
            string? summary,
            bool canFilter)
        {
            var query = _context.Projects
                .AsNoTracking()
                .Include(p => p.Team)
                .Include(p => p.Supervisor)
                .Include(p => p.Milestones)
                .Where(p => p.Status == ProjectStatuses.Approved ||
                            p.Status == ProjectStatuses.InProgress ||
                            p.Status == ProjectStatuses.Completed);

            if (supervisorId != null)
            {
                query = query.Where(p => p.SupervisorId == supervisorId);
            }

            var projects = await query.ToListAsync();
            var rows = new List<ProgressProjectRowViewModel>();
            foreach (var project in projects)
            {
                rows.Add(new ProgressProjectRowViewModel
                {
                    ProjectId = project.ProjectId,
                    ProjectTitle = project.Title,
                    ProjectType = project.Type,
                    TeamName = project.Team?.Name ?? "Unknown team",
                    ProjectStatus = project.Status,
                    SupervisorName = project.Supervisor?.FullName,
                    Progress = _progressService.Calculate(project.Milestones, DateTime.Today)
                });
            }

            string? selectedSummary = null;
            if (canFilter && !string.IsNullOrWhiteSpace(summary))
            {
                selectedSummary = ProgressSummaries.All
                    .FirstOrDefault(s => s.Equals(summary.Trim(), StringComparison.OrdinalIgnoreCase));
                if (selectedSummary != null)
                {
                    rows = rows.Where(r => r.Progress.Summary == selectedSummary).ToList();
                }
            }

            // Worst first: at risk, blocked, no plan yet, on track, complete.
            rows = rows
                .OrderBy(r => SummaryOrder(r.Progress.Summary))
                .ThenBy(r => r.ProjectTitle)
                .ToList();

            return new ProgressIndexViewModel
            {
                Projects = rows,
                CanFilter = canFilter,
                SelectedSummary = selectedSummary
            };
        }

        private async Task<bool> IsAcceptedMemberAsync(int teamId, string userId)
        {
            return await _context.TeamMemberships
                .AsNoTracking()
                .AnyAsync(m => m.TeamId == teamId && m.StudentId == userId && m.Status == "Accepted");
        }

        private static bool IsTrackedProjectStatus(string status)
        {
            return status == ProjectStatuses.Approved ||
                   status == ProjectStatuses.InProgress ||
                   status == ProjectStatuses.Completed;
        }

        private static int SummaryOrder(string summary)
        {
            if (summary == ProgressSummaries.AtRisk) return 0;
            if (summary == ProgressSummaries.Blocked) return 1;
            if (summary == ProgressSummaries.NoPlanYet) return 2;
            if (summary == ProgressSummaries.OnTrack) return 3;
            return 4;
        }
    }
}
