using CPTMS.Models.Entities;

namespace CPTMS.Services
{
    public interface IProposalReviewService
    {
        // The stage this user can decide right now, or null if it is not their turn.
        string? GetStageForUser(Proposal proposal, string userId, bool isCoordinator);

        // How many proposals are waiting for this user's decision.
        Task<int> CountWaitingAsync(string userId, bool isCoordinator);

        // Returns an error message, or null when the decision was saved.
        Task<string?> DecideAsync(Proposal proposal, string stage, string reviewerId, string decision, string? feedback, List<string> sections);
    }
}
