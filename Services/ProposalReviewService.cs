using CPTMS.Data;
using CPTMS.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Services
{
    // Workflow: Draft -> SupervisorReview -> DepartmentReview -> Approved.
    // Either reviewer can also reject, or ask for a revision. A revised version starts again at the supervisor.
    public class ProposalReviewService : IProposalReviewService
    {
        private readonly ApplicationDbContext _context;
        private readonly INotificationService _notificationService;

        public ProposalReviewService(ApplicationDbContext context, INotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public string? GetStageForUser(Proposal proposal, string userId, bool isCoordinator)
        {
            // Stage 1: only the supervisor assigned to this project.
            if (proposal.DecisionStatus == ProposalStatuses.SupervisorReview && proposal.Project!.SupervisorId == userId)
            {
                return ReviewStages.Supervisor;
            }

            // Stage 2: the department, after the supervisor has approved.
            if (proposal.DecisionStatus == ProposalStatuses.DepartmentReview && isCoordinator)
            {
                return ReviewStages.Department;
            }

            return null;
        }

        public async Task<int> CountWaitingAsync(string userId, bool isCoordinator)
        {
            if (isCoordinator)
            {
                return await _context.Proposals.CountAsync(p => p.DecisionStatus == ProposalStatuses.DepartmentReview);
            }

            return await _context.Proposals.CountAsync(p =>
                p.DecisionStatus == ProposalStatuses.SupervisorReview && p.Project!.SupervisorId == userId);
        }

        public async Task<string?> DecideAsync(Proposal proposal, string stage, string reviewerId, string decision, string? feedback, List<string> sections)
        {
            var project = proposal.Project!;
            feedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();

            if (decision != ProposalStatuses.Approved &&
                decision != ProposalStatuses.RevisionRequested &&
                decision != ProposalStatuses.Rejected)
            {
                return "Choose a valid decision.";
            }

            // A team must always be told why its proposal was not approved.
            if (decision != ProposalStatuses.Approved && (feedback == null || feedback.Length < 10))
            {
                return "Write at least 10 characters of feedback so the team knows why.";
            }

            // Keep only real section names, and point the team to at least one.
            var sectionsToChange = ProposalSections.All.Where(s => sections.Contains(s)).ToList();
            if (decision == ProposalStatuses.RevisionRequested && sectionsToChange.Count == 0)
            {
                return "Tick at least one section the team should change.";
            }

            if (decision == ProposalStatuses.RevisionRequested)
            {
                proposal.DecisionStatus = ProposalStatuses.RevisionRequested;
                project.Status = ProjectStatuses.Draft;
            }
            else if (decision == ProposalStatuses.Rejected)
            {
                proposal.DecisionStatus = ProposalStatuses.Rejected;
                project.Status = ProjectStatuses.Draft;
            }
            else if (stage == ReviewStages.Supervisor)
            {
                proposal.DecisionStatus = ProposalStatuses.DepartmentReview;
                project.Status = ProjectStatuses.UnderReview;
            }
            else
            {
                proposal.DecisionStatus = ProposalStatuses.Approved;
                project.Status = ProjectStatuses.Approved;

                // The project now starts its three BRACU stages.
                _context.Milestones.AddRange(ProjectStages.Create(project, DateTime.UtcNow.Date));
            }

            proposal.UpdatedAt = DateTime.UtcNow;
            _context.ProposalReviews.Add(new ProposalReview
            {
                ProposalId = proposal.ProposalId,
                ReviewerId = reviewerId,
                Stage = stage,
                Decision = decision,
                Feedback = feedback,
                SectionsToChange = decision == ProposalStatuses.RevisionRequested ? string.Join(", ", sectionsToChange) : null
            });

            // One save, so the status and its review record can never disagree.
            await _context.SaveChangesAsync();
            await NotifyTeamAsync(proposal, stage, decision);
            if (proposal.DecisionStatus == ProposalStatuses.DepartmentReview)
            {
                await NotifyCoordinatorsAsync(proposal);
            }
            return null;
        }

        private async Task NotifyCoordinatorsAsync(Proposal proposal)
        {
            var coordinatorIds = await _context.Users
                .Where(u => u.UserRole == "Coordinator")
                .Select(u => u.Id)
                .ToListAsync();

            await _notificationService.NotifyAsync(
                coordinatorIds,
                NotificationTypes.ReviewDecision,
                "Proposal waiting for your review",
                $"The supervisor approved \"{proposal.Title}\". It now needs the department's decision.",
                $"/ProposalReviews/Review/{proposal.ProposalId}");
        }

        private async Task NotifyTeamAsync(Proposal proposal, string stage, string decision)
        {
            var memberIds = proposal.Project!.Team!.Members
                .Where(m => m.Status == "Accepted")
                .Select(m => m.StudentId);

            string message;
            string type = NotificationTypes.ReviewDecision;
            if (decision == ProposalStatuses.RevisionRequested)
            {
                type = NotificationTypes.RevisionRequested;
                message = $"\"{proposal.Title}\" needs changes. Read the feedback, then send a new version.";
            }
            else if (decision == ProposalStatuses.Rejected)
            {
                message = $"\"{proposal.Title}\" was rejected. Read the feedback for the reason.";
            }
            else if (stage == ReviewStages.Supervisor)
            {
                message = $"Your supervisor approved \"{proposal.Title}\". It is now with the department.";
            }
            else
            {
                message = $"The department approved \"{proposal.Title}\". You can start planning milestones.";
            }

            await _notificationService.NotifyAsync(
                memberIds,
                type,
                "Decision on your proposal",
                message,
                $"/Proposals/Details/{proposal.ProposalId}");
        }
    }
}
