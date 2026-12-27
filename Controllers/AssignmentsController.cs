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
    public class AssignmentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEligibilityService _eligibilityService;
        private readonly IAssignmentService _assignmentService;

        public AssignmentsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IEligibilityService eligibilityService,
            IAssignmentService assignmentService)
        {
            _context = context;
            _userManager = userManager;
            _eligibilityService = eligibilityService;
            _assignmentService = assignmentService;
        }

        // GET: /Assignments
        [HttpGet]
        public async Task<IActionResult> Index(string? filter)
        {
            if (User.IsInRole("Coordinator") || User.IsInRole("Administrator"))
            {
                return View(await BuildCoordinatorListAsync(filter));
            }

            if (User.IsInRole("Supervisor"))
            {
                var supervisorId = _userManager.GetUserId(User);
                if (supervisorId == null)
                {
                    return Challenge();
                }
                return View("Supervised", await BuildSupervisedListAsync(supervisorId));
            }

            return RedirectToAction(nameof(MyPreferences));
        }

        // GET: /Assignments/MyPreferences
        [HttpGet]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> MyPreferences()
        {
            var student = await _userManager.GetUserAsync(User);
            if (student == null)
            {
                return Challenge();
            }

            return View(await BuildMyPreferencesAsync(student));
        }

        // POST: /Assignments/SavePreferences
        [HttpPost]
        [Authorize(Roles = "Student")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePreferences(MyPreferencesViewModel model)
        {
            var student = await _userManager.GetUserAsync(User);
            if (student == null)
            {
                return Challenge();
            }

            // Check membership, approval and leadership on the server; hiding the form is not security.
            var membership = await _context.TeamMemberships
                .AsNoTracking()
                .Include(m => m.Team)
                .FirstOrDefaultAsync(m => m.StudentId == student.Id && m.Status == "Accepted");

            if (membership?.Team == null || !membership.Team.IsApproved || membership.MembershipRole != "Leader")
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                return View("MyPreferences", await BuildMyPreferencesAsync(student));
            }

            var choices = new List<SupervisorChoiceInput>
            {
                new SupervisorChoiceInput { SupervisorId = model.Choice1Id ?? string.Empty, Reason = model.Reason1 },
                new SupervisorChoiceInput { SupervisorId = model.Choice2Id ?? string.Empty, Reason = model.Reason2 },
                new SupervisorChoiceInput { SupervisorId = model.Choice3Id ?? string.Empty, Reason = model.Reason3 }
            };

            var error = await _assignmentService.SavePreferencesAsync(membership.TeamId, student.Id, choices);
            if (error != null)
            {
                var pageModel = await BuildMyPreferencesAsync(student);
                if (pageModel.IsLocked || !pageModel.IsTeamApproved)
                {
                    TempData["ErrorMessage"] = error;
                    return RedirectToAction(nameof(MyPreferences));
                }

                ModelState.AddModelError(string.Empty, error);
                return View("MyPreferences", pageModel);
            }

            TempData["SuccessMessage"] = "Supervisor choices saved.";
            return RedirectToAction(nameof(MyPreferences));
        }

        // GET: /Assignments/Assign/{id} (the team id)
        [HttpGet]
        [Authorize(Roles = "Coordinator,Administrator")]
        public async Task<IActionResult> Assign(int id)
        {
            var team = await _context.ProjectTeams
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.TeamId == id);

            if (team == null)
            {
                return NotFound();
            }

            if (!team.IsApproved)
            {
                TempData["WarningMessage"] = "Only approved teams can be assigned a supervisor.";
                return RedirectToAction(nameof(Index));
            }

            var model = await BuildAssignViewModelAsync(id);
            if (model == null)
            {
                return NotFound();
            }

            return View(model);
        }

        // POST: /Assignments/Assign
        [HttpPost]
        [Authorize(Roles = "Coordinator,Administrator")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Assign(AssignSupervisorViewModel model)
        {
            var coordinatorId = _userManager.GetUserId(User);
            if (coordinatorId == null)
            {
                return Challenge();
            }

            // Load the team from the database; never trust names or status sent by the form.
            var team = await _context.ProjectTeams
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.TeamId == model.TeamId);

            if (team == null)
            {
                return NotFound();
            }

            if (!team.IsApproved)
            {
                TempData["WarningMessage"] = "Only approved teams can be assigned a supervisor.";
                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
            {
                var invalidModel = await BuildAssignViewModelAsync(model.TeamId);
                if (invalidModel == null)
                {
                    return NotFound();
                }
                invalidModel.SupervisorId = model.SupervisorId;
                invalidModel.DecisionNote = model.DecisionNote;
                invalidModel.ConditionsChecked = model.ConditionsChecked;
                return View(invalidModel);
            }

            var error = await _assignmentService.AssignAsync(
                team.TeamId,
                model.SupervisorId!,
                coordinatorId,
                model.DecisionNote,
                model.ConditionsChecked);

            if (error != null)
            {
                TempData["ErrorMessage"] = error;
                return RedirectToAction(nameof(Assign), new { id = team.TeamId });
            }

            TempData["SuccessMessage"] = $"Supervisor assignment saved for {team.Name}.";
            return RedirectToAction(nameof(Index));
        }

        private async Task<AssignmentsIndexViewModel> BuildCoordinatorListAsync(string? filter)
        {
            var teams = await _context.ProjectTeams
                .AsNoTracking()
                .Include(t => t.Members)
                    .ThenInclude(m => m.Student)
                .Where(t => t.IsApproved)
                .ToListAsync();

            var projects = await _context.Projects
                .AsNoTracking()
                .Include(p => p.Supervisor)
                .ToListAsync();
            var projectByTeam = projects.ToDictionary(p => p.TeamId);

            var preferenceCounts = await _context.SupervisorPreferences
                .AsNoTracking()
                .GroupBy(p => p.TeamId)
                .Select(g => new { TeamId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TeamId, x => x.Count);

            var rows = new List<AssignmentTeamRowViewModel>();
            foreach (var team in teams)
            {
                projectByTeam.TryGetValue(team.TeamId, out var project);
                var acceptedMembers = team.Members.Where(m => m.Status == "Accepted").ToList();
                var leader = acceptedMembers
                    .FirstOrDefault(m => m.MembershipRole == "Leader")?.Student?.FullName ?? "Unassigned";

                rows.Add(new AssignmentTeamRowViewModel
                {
                    TeamId = team.TeamId,
                    TeamName = team.Name,
                    Department = team.Department,
                    ProjectType = team.ProjectType,
                    LeaderName = leader,
                    AcceptedMemberCount = acceptedMembers.Count,
                    ProjectTitle = project?.Title,
                    ProjectStatus = project?.Status,
                    SupervisorName = project?.Supervisor?.FullName,
                    PreferenceCount = preferenceCounts.TryGetValue(team.TeamId, out var count) ? count : 0
                });
            }

            string normalizedFilter = (filter ?? "all").ToLower();
            if (normalizedFilter != "needs" && normalizedFilter != "assigned")
            {
                normalizedFilter = "all";
            }

            var filteredRows = rows.AsEnumerable();
            if (normalizedFilter == "needs")
            {
                filteredRows = filteredRows.Where(r => r.NeedsSupervisor);
            }
            if (normalizedFilter == "assigned")
            {
                filteredRows = filteredRows.Where(r => !r.NeedsSupervisor);
            }

            return new AssignmentsIndexViewModel
            {
                Filter = normalizedFilter,
                AllCount = rows.Count,
                NeedsSupervisorCount = rows.Count(r => r.NeedsSupervisor),
                AssignedCount = rows.Count(r => !r.NeedsSupervisor),
                // Teams that need a supervisor come first.
                Teams = filteredRows
                    .OrderByDescending(r => r.NeedsSupervisor)
                    .ThenBy(r => r.TeamName)
                    .ToList()
            };
        }

        private async Task<SupervisedAssignmentsViewModel> BuildSupervisedListAsync(string supervisorId)
        {
            var projects = await _context.Projects
                .AsNoTracking()
                .Include(p => p.Team)
                    .ThenInclude(t => t!.Members)
                        .ThenInclude(m => m.Student)
                .Where(p => p.SupervisorId == supervisorId)
                .ToListAsync();

            var openAssignments = await _context.SupervisorAssignments
                .AsNoTracking()
                .Where(a => a.SupervisorId == supervisorId && a.EndedAt == null)
                .ToListAsync();

            var model = new SupervisedAssignmentsViewModel();
            foreach (var project in projects)
            {
                if (project.Team == null)
                {
                    continue;
                }

                var assignment = openAssignments.FirstOrDefault(a => a.ProjectId == project.ProjectId);
                model.Teams.Add(new SupervisedTeamItemViewModel
                {
                    TeamId = project.TeamId,
                    TeamName = project.Team.Name,
                    ProjectTitle = project.Title,
                    ProjectType = project.Type,
                    ProjectStatus = project.Status,
                    Department = project.Team.Department,
                    MemberNames = project.Team.Members
                        .Where(m => m.Status == "Accepted")
                        .OrderByDescending(m => m.MembershipRole == "Leader")
                        .ThenBy(m => m.Student?.FullName)
                        .Select(m => m.Student?.FullName ?? "Unknown student")
                        .ToList(),
                    AssignedAt = assignment?.AssignedAt
                });
            }

            model.Teams = model.Teams.OrderBy(t => t.TeamName).ToList();
            return model;
        }

        private async Task<MyPreferencesViewModel> BuildMyPreferencesAsync(ApplicationUser student)
        {
            var model = new MyPreferencesViewModel();
            var membership = await _context.TeamMemberships
                .AsNoTracking()
                .Include(m => m.Team)
                .FirstOrDefaultAsync(m => m.StudentId == student.Id && m.Status == "Accepted");

            if (membership?.Team == null)
            {
                return model;
            }

            var team = membership.Team;
            model.HasAcceptedTeam = true;
            model.IsTeamApproved = team.IsApproved;
            model.TeamId = team.TeamId;
            model.TeamName = team.Name;
            model.Department = team.Department;
            model.ProjectType = team.ProjectType;
            model.IsLeader = membership.MembershipRole == "Leader";

            if (!team.IsApproved)
            {
                return model;
            }

            var project = await _context.Projects
                .AsNoTracking()
                .Include(p => p.Supervisor)
                .FirstOrDefaultAsync(p => p.TeamId == team.TeamId);
            model.IsLocked = project != null && project.SupervisorId != null;
            model.CurrentSupervisorName = model.IsLocked
                ? (project!.Supervisor?.FullName ?? "Assigned supervisor")
                : null;

            var savedPreferences = await _context.SupervisorPreferences
                .AsNoTracking()
                .Where(p => p.TeamId == team.TeamId)
                .OrderBy(p => p.Rank)
                .ToListAsync();

            var supervisors = await _userManager.GetUsersInRoleAsync("Supervisor");
            var supervisorById = supervisors.ToDictionary(s => s.Id);
            var profiles = await _context.FacultyProfiles.AsNoTracking().ToListAsync();
            var profileByUserId = profiles.ToDictionary(p => p.UserId);

            foreach (var preference in savedPreferences)
            {
                supervisorById.TryGetValue(preference.SupervisorId, out var supervisor);
                profileByUserId.TryGetValue(preference.SupervisorId, out var profile);
                model.SavedChoices.Add(BuildPreferenceItem(preference, supervisor, profile, team.Department));
            }

            // Full supervisors stay selectable here because space may open up later.
            foreach (var supervisor in supervisors.OrderBy(s => s.FullName))
            {
                if (!profileByUserId.TryGetValue(supervisor.Id, out var profile))
                {
                    continue;
                }
                if (!profile.Department.Equals(team.Department, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                model.SupervisorOptions.Add(BuildSupervisorOption(supervisor, profile, 0));
            }

            FillPreferenceForm(model, savedPreferences);
            return model;
        }

        private async Task<AssignSupervisorViewModel?> BuildAssignViewModelAsync(int teamId)
        {
            var team = await _context.ProjectTeams
                .AsNoTracking()
                .Include(t => t.Members)
                    .ThenInclude(m => m.Student)
                .FirstOrDefaultAsync(t => t.TeamId == teamId);

            if (team == null)
            {
                return null;
            }

            var acceptedMembers = team.Members
                .Where(m => m.Status == "Accepted")
                .OrderByDescending(m => m.MembershipRole == "Leader")
                .ThenBy(m => m.Student?.FullName)
                .ToList();

            var model = new AssignSupervisorViewModel
            {
                TeamId = team.TeamId,
                TeamName = team.Name,
                Department = team.Department,
                ProjectType = team.ProjectType,
                Description = team.Description,
                LeaderName = acceptedMembers
                    .FirstOrDefault(m => m.MembershipRole == "Leader")?.Student?.FullName ?? "Unassigned",
                AcceptedMemberNames = acceptedMembers
                    .Select(m => m.Student?.FullName ?? "Unknown student")
                    .ToList(),
                Eligibility = await _eligibilityService.EvaluateTeamAsync(teamId)
            };

            var project = await _context.Projects
                .AsNoTracking()
                .Include(p => p.Supervisor)
                .FirstOrDefaultAsync(p => p.TeamId == teamId);
            if (project != null)
            {
                model.ProjectTitle = project.Title;
                model.ProjectStatus = project.Status;
                if (project.SupervisorId != null)
                {
                    model.CurrentSupervisorId = project.SupervisorId;
                    model.CurrentSupervisorName = project.Supervisor?.FullName ?? "Assigned supervisor";
                }
            }

            var preferences = await _context.SupervisorPreferences
                .AsNoTracking()
                .Where(p => p.TeamId == teamId)
                .OrderBy(p => p.Rank)
                .ToListAsync();

            var supervisors = await _userManager.GetUsersInRoleAsync("Supervisor");
            var supervisorById = supervisors.ToDictionary(s => s.Id);
            var profiles = await _context.FacultyProfiles.AsNoTracking().ToListAsync();
            var profileByUserId = profiles.ToDictionary(p => p.UserId);

            var rankBySupervisor = new Dictionary<string, int>();
            foreach (var preference in preferences)
            {
                rankBySupervisor[preference.SupervisorId] = preference.Rank;
                supervisorById.TryGetValue(preference.SupervisorId, out var supervisor);
                profileByUserId.TryGetValue(preference.SupervisorId, out var profile);
                model.SavedChoices.Add(BuildPreferenceItem(preference, supervisor, profile, team.Department));
            }

            var choiceOptions = new List<SupervisorOptionViewModel>();
            var otherOptions = new List<SupervisorOptionViewModel>();
            foreach (var supervisor in supervisors)
            {
                if (!profileByUserId.TryGetValue(supervisor.Id, out var profile))
                {
                    continue;
                }
                if (!profile.Department.Equals(team.Department, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                rankBySupervisor.TryGetValue(supervisor.Id, out int preferenceRank);
                var option = BuildSupervisorOption(supervisor, profile, preferenceRank);
                if (option.IsInTeamChoices)
                {
                    choiceOptions.Add(option);
                }
                else
                {
                    otherOptions.Add(option);
                }
            }

            // Team choices come first in rank order, then other supervisors by most free slots.
            model.SupervisorOptions = choiceOptions
                .OrderBy(o => o.PreferenceRank)
                .Concat(otherOptions
                    .OrderByDescending(o => o.RemainingSlots)
                    .ThenBy(o => o.FullName))
                .ToList();

            return model;
        }

        private static void FillPreferenceForm(MyPreferencesViewModel model, List<SupervisorPreference> savedPreferences)
        {
            if (savedPreferences.Count > 0)
            {
                model.Choice1Id = savedPreferences[0].SupervisorId;
                model.Reason1 = savedPreferences[0].Reason;
            }
            if (savedPreferences.Count > 1)
            {
                model.Choice2Id = savedPreferences[1].SupervisorId;
                model.Reason2 = savedPreferences[1].Reason;
            }
            if (savedPreferences.Count > 2)
            {
                model.Choice3Id = savedPreferences[2].SupervisorId;
                model.Reason3 = savedPreferences[2].Reason;
            }
        }

        private static PreferenceItemViewModel BuildPreferenceItem(
            SupervisorPreference preference,
            ApplicationUser? supervisor,
            FacultyProfile? profile,
            string teamDepartment)
        {
            return new PreferenceItemViewModel
            {
                Rank = preference.Rank,
                SupervisorId = preference.SupervisorId,
                SupervisorName = supervisor?.FullName ?? "Unknown supervisor",
                Department = profile?.Department ?? teamDepartment,
                ResearchInterests = profile?.ResearchInterests ?? "Not specified",
                EligibilityConditions = profile?.EligibilityConditions,
                Reason = preference.Reason,
                CurrentLoad = profile?.CurrentSupervisionLoad ?? 0,
                UsableMaximum = profile == null ? 0 : Math.Min(profile.MaxSupervisionLoad, profile.ApprovedCapacityLimit)
            };
        }

        private static SupervisorOptionViewModel BuildSupervisorOption(
            ApplicationUser supervisor,
            FacultyProfile profile,
            int preferenceRank)
        {
            return new SupervisorOptionViewModel
            {
                UserId = supervisor.Id,
                FullName = supervisor.FullName,
                Designation = supervisor.Designation,
                Department = profile.Department,
                ResearchInterests = profile.ResearchInterests,
                EligibilityConditions = profile.EligibilityConditions,
                CurrentLoad = profile.CurrentSupervisionLoad,
                DeclaredMaximum = profile.MaxSupervisionLoad,
                ApprovedLimit = profile.ApprovedCapacityLimit,
                PreferenceRank = preferenceRank
            };
        }
    }
}
