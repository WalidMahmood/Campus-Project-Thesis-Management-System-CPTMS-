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
    [Authorize(Roles = "Supervisor,Coordinator,Administrator")]
    public class ProposalReviewsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IProposalService _proposalService;
        private readonly IProposalReviewService _reviewService;

        public ProposalReviewsController(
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

        // GET: /ProposalReviews
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User)!;

            var waiting = _context.Proposals
                .AsNoTracking()
                .Include(p => p.Project)
                    .ThenInclude(pr => pr!.Team)
                .AsQueryable();

            if (IsCoordinator())
            {
                waiting = waiting.Where(p => p.DecisionStatus == ProposalStatuses.DepartmentReview);
            }
            else
            {
                waiting = waiting.Where(p =>
                    p.DecisionStatus == ProposalStatuses.SupervisorReview && p.Project!.SupervisorId == userId);
            }

            var model = new ReviewQueueViewModel
            {
                // Longest wait first
                Waiting = await waiting.OrderBy(p => p.UpdatedAt).ToListAsync(),
                MyDecisions = await _context.ProposalReviews
                    .AsNoTracking()
                    .Include(r => r.Proposal)
                    .Where(r => r.ReviewerId == userId)
                    .OrderByDescending(r => r.ReviewedAt)
                    .Take(20)
                    .ToListAsync()
            };
            return View(model);
        }

        // GET: /ProposalReviews/Review/5
        [HttpGet]
        public async Task<IActionResult> Review(int id)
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

            var stage = _reviewService.GetStageForUser(proposal, userId, IsCoordinator());
            if (stage == null)
            {
                TempData["WarningMessage"] = "This proposal is not waiting for your decision.";
                return RedirectToAction("Details", "Proposals", new { id });
            }

            return View(new ReviewDecisionViewModel { ProposalId = id, Proposal = proposal, Stage = stage });
        }

        // POST: /ProposalReviews/Review/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Review(int id, ReviewDecisionViewModel model)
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

            var stage = _reviewService.GetStageForUser(proposal, userId, IsCoordinator());
            if (stage == null)
            {
                TempData["WarningMessage"] = "This proposal is not waiting for your decision.";
                return RedirectToAction("Details", "Proposals", new { id });
            }

            if (ModelState.IsValid)
            {
                var error = await _reviewService.DecideAsync(proposal, stage, userId, model.Decision, model.Feedback);
                if (error == null)
                {
                    TempData["SuccessMessage"] = "Your decision was saved and the team was notified.";
                    return RedirectToAction(nameof(Index));
                }
                ModelState.AddModelError(string.Empty, error);
            }

            model.ProposalId = id;
            model.Proposal = proposal;
            model.Stage = stage;
            return View(model);
        }

        private bool IsCoordinator()
        {
            return User.IsInRole("Coordinator") || User.IsInRole("Administrator");
        }
    }
}
