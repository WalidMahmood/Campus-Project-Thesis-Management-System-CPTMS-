using CPTMS.Data;
using CPTMS.Models.Entities;

namespace CPTMS.Services
{
    // Workflow: Draft -> SupervisorReview -> DepartmentReview -> Approved.
    // Either reviewer can also reject.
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

        public async Task<string?> DecideAsync(Proposal proposal, string stage, string reviewerId, string decision, string? feedback)
        {
            var project = proposal.Project!;
            feedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();

            if (decision != ProposalStatuses.Approved && decision != ProposalStatuses.Rejected)
            {
                return "Choose a valid decision.";
            }

            // A team must always be told why it was turned down.
            if (decision == ProposalStatuses.Rejected && (feedback == null || feedback.Length < 10))
            {
                return "Write at least 10 characters of feedback so the team knows why.";
            }

            if (decision == ProposalStatuses.Rejected)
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
            }

            proposal.UpdatedAt = DateTime.UtcNow;
            _context.ProposalReviews.Add(new ProposalReview
            {
                ProposalId = proposal.ProposalId,
                ReviewerId = reviewerId,
                Stage = stage,
                Decision = decision,
                Feedback = feedback
            });

            // One save, so the status and its review record can never disagree.
            await _context.SaveChangesAsync();
            await NotifyTeamAsync(proposal, stage, decision);
            return null;
        }

        private async Task NotifyTeamAsync(Proposal proposal, string stage, string decision)
        {
            var memberIds = proposal.Project!.Team!.Members
                .Where(m => m.Status == "Accepted")
                .Select(m => m.StudentId);

            string message;
            if (decision == ProposalStatuses.Rejected)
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
                NotificationTypes.ReviewDecision,
                "Decision on your proposal",
                message,
                $"/Proposals/Details/{proposal.ProposalId}");
        }
    }
}
