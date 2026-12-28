using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;

namespace CPTMS.Services
{
    public interface IProposalService
    {
        Task<Proposal?> GetProposalAsync(int proposalId);
        bool IsLeader(Project project, string userId);
        bool CanView(Proposal proposal, string userId, bool isCoordinator);

        // These return an error message, or null when the change was saved.
        Task<string?> CreateDraftAsync(ProjectTeam team, ProposalFormViewModel model);
        Task<string?> UpdateDraftAsync(Proposal proposal, ProposalFormViewModel model);
        Task<string?> SubmitAsync(Proposal proposal, string userId);
    }
}
