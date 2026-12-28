using CPTMS.Data;
using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Services
{
    public class ProposalService : IProposalService
    {
        private readonly ApplicationDbContext _context;
        private readonly IProjectService _projectService;
        private readonly IEligibilityService _eligibilityService;
        private readonly INotificationService _notificationService;

        public ProposalService(
            ApplicationDbContext context,
            IProjectService projectService,
            IEligibilityService eligibilityService,
            INotificationService notificationService)
        {
            _context = context;
            _projectService = projectService;
            _eligibilityService = eligibilityService;
            _notificationService = notificationService;
        }

        // Loads a proposal with everything the pages need.
        public async Task<Proposal?> GetProposalAsync(int proposalId)
        {
            return await _context.Proposals
                .Include(p => p.SubmittedBy)
                .Include(p => p.Reviews)
                    .ThenInclude(r => r.Reviewer)
                .Include(p => p.Project)
                    .ThenInclude(pr => pr!.Supervisor)
                .Include(p => p.Project)
                    .ThenInclude(pr => pr!.Team)
                        .ThenInclude(t => t!.Members)
                            .ThenInclude(m => m.Student)
                .FirstOrDefaultAsync(p => p.ProposalId == proposalId);
        }

        public bool IsLeader(Project project, string userId)
        {
            return project.Team!.Members.Any(m =>
                m.StudentId == userId && m.Status == "Accepted" && m.MembershipRole == "Leader");
        }

        // Team members see everything. Reviewers see a proposal only after it was submitted.
        public bool CanView(Proposal proposal, string userId, bool isCoordinator)
        {
            bool isMember = proposal.Project!.Team!.Members.Any(m => m.StudentId == userId && m.Status == "Accepted");
            if (isMember)
            {
                return true;
            }

            bool isReviewer = isCoordinator || proposal.Project.SupervisorId == userId;
            return isReviewer && proposal.DecisionStatus != ProposalStatuses.Draft;
        }

        public async Task<string?> CreateDraftAsync(ProjectTeam team, ProposalFormViewModel model)
        {
            if (!team.IsApproved)
            {
                return "The coordinator must approve your team before you can write a proposal.";
            }

            var project = await _projectService.GetOrCreateForTeamAsync(team.TeamId);

            var latest = await _context.Proposals
                .Where(p => p.ProjectId == project.ProjectId)
                .OrderByDescending(p => p.VersionNo)
                .FirstOrDefaultAsync();

            // A team works on one proposal at a time. It can start again only after a rejection.
            if (latest != null && latest.DecisionStatus != ProposalStatuses.Rejected)
            {
                return "Your team already has an active proposal.";
            }

            var proposal = new Proposal
            {
                ProjectId = project.ProjectId,
                VersionNo = latest == null ? 1 : latest.VersionNo + 1,
                DecisionStatus = ProposalStatuses.Draft
            };
            CopyFormToProposal(model, proposal);

            _context.Proposals.Add(proposal);
            await _context.SaveChangesAsync();

            // The controller needs the new id to open the details page.
            model.ProposalId = proposal.ProposalId;
            return null;
        }

        public async Task<string?> UpdateDraftAsync(Proposal proposal, ProposalFormViewModel model)
        {
            // A submitted version must stay exactly as the reviewer saw it.
            if (proposal.DecisionStatus != ProposalStatuses.Draft)
            {
                return "Only a draft can be edited.";
            }

            CopyFormToProposal(model, proposal);
            await _context.SaveChangesAsync();
            return null;
        }

        public async Task<string?> SubmitAsync(Proposal proposal, string userId)
        {
            var project = proposal.Project!;
            var team = project.Team!;

            if (proposal.DecisionStatus != ProposalStatuses.Draft)
            {
                return "This proposal has already been submitted.";
            }

            if (!team.IsApproved)
            {
                return "The coordinator must approve your team before you can submit.";
            }

            if (project.SupervisorId == null)
            {
                return "Your team needs a supervisor before you can submit. Ask the coordinator to assign one.";
            }

            // Check again, because the rules or the team may have changed since the team was approved.
            var eligibility = await _eligibilityService.EvaluateTeamAsync(team.TeamId);
            if (!eligibility.IsEligible)
            {
                return "Your team does not meet the eligibility rules: " + string.Join(" ", eligibility.FailureReasons);
            }

            // Keep the member list as it was on the day of submission.
            var memberNames = team.Members
                .Where(m => m.Status == "Accepted")
                .OrderBy(m => m.MembershipRole)
                .Select(m => $"{m.Student!.FullName} ({m.Student.StudentIdNumber})");

            proposal.TeamDetails = string.Join(", ", memberNames);
            proposal.SubmittedById = userId;
            proposal.SubmittedAt = DateTime.UtcNow;
            proposal.DecisionStatus = ProposalStatuses.SupervisorReview;
            project.Title = proposal.Title;
            project.Status = ProjectStatuses.Submitted;
            await _context.SaveChangesAsync();

            await _notificationService.NotifyAsync(
                new[] { project.SupervisorId },
                NotificationTypes.ReviewDecision,
                "Proposal waiting for your review",
                $"{team.Name} submitted \"{proposal.Title}\" (version {proposal.VersionNo}).",
                $"/ProposalReviews/Review/{proposal.ProposalId}");

            return null;
        }

        private static void CopyFormToProposal(ProposalFormViewModel model, Proposal proposal)
        {
            proposal.Title = model.Title.Trim();
            proposal.Abstract = model.Abstract.Trim();
            proposal.ProblemStatement = model.ProblemStatement.Trim();
            proposal.Objectives = model.Objectives.Trim();
            proposal.Methodology = model.Methodology.Trim();
            proposal.ExpectedOutcomes = model.ExpectedOutcomes.Trim();
            proposal.TechnologyStack = model.TechnologyStack.Trim();
            proposal.UpdatedAt = DateTime.UtcNow;
        }
    }
}
