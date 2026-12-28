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
                    .ThenInclude(pr => pr!.Milestones)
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

        public async Task<List<Proposal>> GetVersionsAsync(int projectId)
        {
            return await _context.Proposals
                .Include(p => p.SubmittedBy)
                .Include(p => p.Reviews)
                    .ThenInclude(r => r.Reviewer)
                .Include(p => p.Project)
                    .ThenInclude(pr => pr!.Team)
                        .ThenInclude(t => t!.Members)
                .Where(p => p.ProjectId == projectId)
                .OrderByDescending(p => p.VersionNo)
                .ToListAsync();
        }

        public async Task<Proposal?> GetPreviousVersionAsync(Proposal proposal)
        {
            return await _context.Proposals
                .Include(p => p.Reviews)
                    .ThenInclude(r => r.Reviewer)
                .FirstOrDefaultAsync(p => p.ProjectId == proposal.ProjectId && p.VersionNo == proposal.VersionNo - 1);
        }

        public async Task<int?> GetNewerVersionIdAsync(Proposal proposal)
        {
            var newer = await _context.Proposals
                .FirstOrDefaultAsync(p => p.ProjectId == proposal.ProjectId && p.VersionNo == proposal.VersionNo + 1);
            return newer?.ProposalId;
        }

        // The review that sent this version back, or null if it was not sent back.
        public ProposalReview? GetRevisionRequest(Proposal? proposal)
        {
            return proposal?.Reviews.FirstOrDefault(r => r.Decision == ProposalStatuses.RevisionRequested);
        }

        public RevisionNoteViewModel? BuildRevisionNote(Proposal? previous, Proposal current)
        {
            var request = GetRevisionRequest(previous);
            if (previous == null || request == null)
            {
                return null;
            }

            var changed = ProposalSections.GetChanged(previous, current);
            var requested = (request.SectionsToChange ?? string.Empty)
                .Split(", ", StringSplitOptions.RemoveEmptyEntries);

            return new RevisionNoteViewModel
            {
                PreviousVersionNo = previous.VersionNo,
                Response = current.ResponseToFeedback ?? string.Empty,
                Changed = changed,
                NotChanged = requested.Where(s => !changed.Contains(s)).ToList()
            };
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

            // A revision must keep its answer to the reviewer.
            var previous = await GetPreviousVersionAsync(proposal);
            if (GetRevisionRequest(previous) != null)
            {
                if (!HasResponse(model))
                {
                    return "Tell the reviewer what you changed (at least 10 characters).";
                }
                proposal.ResponseToFeedback = model.ResponseToFeedback!.Trim();
            }

            CopyFormToProposal(model, proposal);
            await _context.SaveChangesAsync();
            return null;
        }

        // Saves the changes as a new version. The old version and its reviews are not touched.
        public async Task<string?> CreateRevisionAsync(Proposal oldVersion, ProposalFormViewModel model)
        {
            if (oldVersion.DecisionStatus != ProposalStatuses.RevisionRequested)
            {
                return "No revision was requested for this version.";
            }

            if (await GetNewerVersionIdAsync(oldVersion) != null)
            {
                return "A newer version already exists.";
            }

            if (!HasResponse(model))
            {
                return "Tell the reviewer what you changed (at least 10 characters).";
            }

            var newVersion = new Proposal
            {
                ProjectId = oldVersion.ProjectId,
                VersionNo = oldVersion.VersionNo + 1,
                DecisionStatus = ProposalStatuses.Draft,
                ResponseToFeedback = model.ResponseToFeedback!.Trim()
            };
            CopyFormToProposal(model, newVersion);

            _context.Proposals.Add(newVersion);
            await _context.SaveChangesAsync();

            model.ProposalId = newVersion.ProposalId;
            return null;
        }

        private static bool HasResponse(ProposalFormViewModel model)
        {
            return model.ResponseToFeedback != null && model.ResponseToFeedback.Trim().Length >= 10;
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

            // Sending back the same text would waste the reviewer's time.
            var previous = await GetPreviousVersionAsync(proposal);
            if (GetRevisionRequest(previous) != null && ProposalSections.GetChanged(previous!, proposal).Count == 0)
            {
                return "Nothing has changed since the last version. Edit the draft before you submit.";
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
