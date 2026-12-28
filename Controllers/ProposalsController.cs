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
    [Authorize(Roles = "Student,Supervisor,Coordinator,Administrator")]
    public class ProposalsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IProposalService _proposalService;
        private readonly IProposalReviewService _reviewService;

        public ProposalsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IProposalService proposalService,
            IProposalReviewService reviewService)
        {
            _context = context;
            _userManager = userManager;
            _proposalService = proposalService;
            _reviewService = reviewService;
        }

        // GET: /Proposals
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User)!;
            var model = new ProposalListViewModel { IsStudent = User.IsInRole("Student") };

            var query = _context.Proposals
                .AsNoTracking()
                .Include(p => p.Project)
                    .ThenInclude(pr => pr!.Team)
                .AsQueryable();

            if (model.IsStudent)
            {
                model.Team = await GetMyTeamAsync(userId);
                if (model.Team == null)
                {
                    return View(model);
                }

                var project = await _context.Projects
                    .AsNoTracking()
                    .Include(p => p.Supervisor)
                    .FirstOrDefaultAsync(p => p.TeamId == model.Team.TeamId);

                model.IsLeader = IsTeamLeader(model.Team, userId);
                model.SupervisorName = project?.Supervisor?.FullName;
                query = query.Where(p => p.Project!.TeamId == model.Team.TeamId);
            }
            else
            {
                // Drafts are private to the team.
                query = query.Where(p => p.DecisionStatus != ProposalStatuses.Draft);
                if (!IsCoordinator())
                {
                    query = query.Where(p => p.Project!.SupervisorId == userId);
                }
            }

            model.Proposals = await query
                .OrderByDescending(p => p.UpdatedAt)
                .ToListAsync();

            if (model.IsStudent)
            {
                model.Latest = model.Proposals.OrderByDescending(p => p.VersionNo).FirstOrDefault();
            }

            return View(model);
        }

        // GET: /Proposals/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var proposal = await _proposalService.GetProposalAsync(id);
            if (proposal == null)
            {
                return NotFound();
            }

            if (!_proposalService.CanView(proposal, userId, IsCoordinator()))
            {
                return Forbid();
            }

            var previous = await _proposalService.GetPreviousVersionAsync(proposal);
            var newerId = await _proposalService.GetNewerVersionIdAsync(proposal);
            if (newerId != null)
            {
                // Do not link reviewers to a newer version that is still a private draft.
                var newer = await _proposalService.GetProposalAsync(newerId.Value);
                if (!_proposalService.CanView(newer!, userId, IsCoordinator()))
                {
                    newerId = null;
                }
            }

            var model = new ProposalDetailsViewModel
            {
                Proposal = proposal,
                IsLeader = _proposalService.IsLeader(proposal.Project!, userId),
                CanReview = _reviewService.GetStageForUser(proposal, userId, IsCoordinator()) != null,
                NewerVersionId = newerId,
                RevisionNote = _proposalService.BuildRevisionNote(previous, proposal)
            };
            return View(model);
        }

        // GET: /Proposals/History/5 (project id)
        [HttpGet]
        public async Task<IActionResult> History(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var versions = await _proposalService.GetVersionsAsync(id);
            if (versions.Count == 0)
            {
                return NotFound();
            }

            // Reviewers do not see drafts, so leave out what this user may not open.
            var visible = versions.Where(p => _proposalService.CanView(p, userId, IsCoordinator())).ToList();
            if (visible.Count == 0)
            {
                return Forbid();
            }

            var model = new ProposalHistoryViewModel
            {
                TeamName = visible[0].Project!.Team!.Name,
                ProjectTitle = visible[0].Title
            };

            foreach (var proposal in visible)
            {
                var item = new ProposalVersionViewModel { Proposal = proposal };
                var previous = versions.FirstOrDefault(p => p.VersionNo == proposal.VersionNo - 1);
                if (previous != null)
                {
                    item.Changed = ProposalSections.GetChanged(previous, proposal);
                }
                model.Versions.Add(item);
            }

            return View(model);
        }

        // GET: /Proposals/Compare/5 (proposal id, compared with the version before it)
        [HttpGet]
        public async Task<IActionResult> Compare(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var newer = await _proposalService.GetProposalAsync(id);
            if (newer == null)
            {
                return NotFound();
            }

            if (!_proposalService.CanView(newer, userId, IsCoordinator()))
            {
                return Forbid();
            }

            var older = await _proposalService.GetPreviousVersionAsync(newer);
            if (older == null)
            {
                return RedirectToAction(nameof(History), new { id = newer.ProjectId });
            }

            return View(new ProposalCompareViewModel
            {
                Older = older,
                Newer = newer,
                Changed = ProposalSections.GetChanged(older, newer)
            });
        }

        // GET: /Proposals/Create
        [HttpGet]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> Create()
        {
            var userId = _userManager.GetUserId(User)!;
            var team = await GetMyTeamAsync(userId);
            if (team == null || !team.IsApproved || !IsTeamLeader(team, userId))
            {
                TempData["ErrorMessage"] = "Only the leader of an approved team can write a proposal.";
                return RedirectToAction(nameof(Index));
            }

            return View(new ProposalFormViewModel { TeamName = team.Name, ProjectType = team.ProjectType });
        }

        // POST: /Proposals/Create
        [HttpPost]
        [Authorize(Roles = "Student")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProposalFormViewModel model)
        {
            var userId = _userManager.GetUserId(User)!;
            var team = await GetMyTeamAsync(userId);
            if (team == null || !IsTeamLeader(team, userId))
            {
                return Forbid();
            }

            if (ModelState.IsValid)
            {
                var error = await _proposalService.CreateDraftAsync(team, model);
                if (error == null)
                {
                    TempData["SuccessMessage"] = "Draft saved. Check it, then submit it for review.";
                    return RedirectToAction(nameof(Details), new { id = model.ProposalId });
                }
                ModelState.AddModelError(string.Empty, error);
            }

            model.TeamName = team.Name;
            model.ProjectType = team.ProjectType;
            return View(model);
        }

        // GET: /Proposals/Edit/5
        [HttpGet]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> Edit(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var proposal = await _proposalService.GetProposalAsync(id);
            if (proposal == null)
            {
                return NotFound();
            }

            if (!_proposalService.IsLeader(proposal.Project!, userId))
            {
                return Forbid();
            }

            if (proposal.DecisionStatus != ProposalStatuses.Draft)
            {
                TempData["ErrorMessage"] = "Only a draft can be edited.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var form = BuildForm(proposal);
            var previous = await _proposalService.GetPreviousVersionAsync(proposal);
            form.RevisionRequest = _proposalService.GetRevisionRequest(previous);
            return View(form);
        }

        // POST: /Proposals/Edit/5
        [HttpPost]
        [Authorize(Roles = "Student")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProposalFormViewModel model)
        {
            var userId = _userManager.GetUserId(User)!;
            var proposal = await _proposalService.GetProposalAsync(id);
            if (proposal == null)
            {
                return NotFound();
            }

            if (!_proposalService.IsLeader(proposal.Project!, userId))
            {
                return Forbid();
            }

            if (ModelState.IsValid)
            {
                var error = await _proposalService.UpdateDraftAsync(proposal, model);
                if (error == null)
                {
                    TempData["SuccessMessage"] = "Draft updated.";
                    return RedirectToAction(nameof(Details), new { id });
                }
                ModelState.AddModelError(string.Empty, error);
            }

            var previous = await _proposalService.GetPreviousVersionAsync(proposal);
            model.RevisionRequest = _proposalService.GetRevisionRequest(previous);
            model.ProposalId = id;
            model.TeamName = proposal.Project!.Team!.Name;
            model.ProjectType = proposal.Project.Type;
            return View(model);
        }

        // GET: /Proposals/Revise/5
        [HttpGet]
        [Authorize(Roles = "Student")]
        public async Task<IActionResult> Revise(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var proposal = await _proposalService.GetProposalAsync(id);
            if (proposal == null)
            {
                return NotFound();
            }

            if (!_proposalService.IsLeader(proposal.Project!, userId))
            {
                return Forbid();
            }

            var newerId = await _proposalService.GetNewerVersionIdAsync(proposal);
            if (proposal.DecisionStatus != ProposalStatuses.RevisionRequested || newerId != null)
            {
                TempData["WarningMessage"] = "This version is not waiting for changes.";
                return RedirectToAction(nameof(Details), new { id = newerId ?? id });
            }

            var form = BuildForm(proposal);
            form.ResponseToFeedback = null;
            form.RevisionRequest = _proposalService.GetRevisionRequest(proposal);
            return View(form);
        }

        // POST: /Proposals/Revise/5
        [HttpPost]
        [Authorize(Roles = "Student")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Revise(int id, ProposalFormViewModel model)
        {
            var userId = _userManager.GetUserId(User)!;
            var proposal = await _proposalService.GetProposalAsync(id);
            if (proposal == null)
            {
                return NotFound();
            }

            if (!_proposalService.IsLeader(proposal.Project!, userId))
            {
                return Forbid();
            }

            if (ModelState.IsValid)
            {
                var error = await _proposalService.CreateRevisionAsync(proposal, model);
                if (error == null)
                {
                    TempData["SuccessMessage"] = "New version saved as a draft. Check it, then submit it for review.";
                    return RedirectToAction(nameof(Details), new { id = model.ProposalId });
                }
                ModelState.AddModelError(string.Empty, error);
            }

            model.ProposalId = id;
            model.TeamName = proposal.Project!.Team!.Name;
            model.ProjectType = proposal.Project.Type;
            model.RevisionRequest = _proposalService.GetRevisionRequest(proposal);
            return View(model);
        }

        // POST: /Proposals/Submit/5
        [HttpPost]
        [Authorize(Roles = "Student")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Submit(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var proposal = await _proposalService.GetProposalAsync(id);
            if (proposal == null)
            {
                return NotFound();
            }

            if (!_proposalService.IsLeader(proposal.Project!, userId))
            {
                return Forbid();
            }

            var error = await _proposalService.SubmitAsync(proposal, userId);
            if (error == null)
            {
                TempData["SuccessMessage"] = $"Proposal sent to {proposal.Project!.Supervisor!.FullName} for review.";
            }
            else
            {
                TempData["ErrorMessage"] = error;
            }
            return RedirectToAction(nameof(Details), new { id });
        }

        private bool IsCoordinator()
        {
            return User.IsInRole("Coordinator") || User.IsInRole("Administrator");
        }

        private static bool IsTeamLeader(ProjectTeam team, string userId)
        {
            return team.Members.Any(m =>
                m.StudentId == userId && m.Status == "Accepted" && m.MembershipRole == "Leader");
        }

        private async Task<ProjectTeam?> GetMyTeamAsync(string userId)
        {
            return await _context.ProjectTeams
                .AsNoTracking()
                .Include(t => t.Members)
                .FirstOrDefaultAsync(t => t.Members.Any(m => m.StudentId == userId && m.Status == "Accepted"));
        }

        private static ProposalFormViewModel BuildForm(Proposal proposal)
        {
            return new ProposalFormViewModel
            {
                ProposalId = proposal.ProposalId,
                Title = proposal.Title,
                Abstract = proposal.Abstract,
                ProblemStatement = proposal.ProblemStatement,
                Objectives = proposal.Objectives,
                Methodology = proposal.Methodology,
                ExpectedOutcomes = proposal.ExpectedOutcomes,
                TechnologyStack = proposal.TechnologyStack,
                ResponseToFeedback = proposal.ResponseToFeedback,
                TeamName = proposal.Project!.Team!.Name,
                ProjectType = proposal.Project.Type
            };
        }
    }
}
