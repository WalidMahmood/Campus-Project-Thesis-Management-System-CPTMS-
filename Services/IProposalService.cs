using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;

namespace CPTMS.Services
{
    public interface IProposalService
    {
        Task<Proposal?> GetProposalAsync(int proposalId);
        bool IsLeader(Project project, string userId);
        bool CanView(Proposal proposal, string userId, bool isCoordinator);

        // Every version of a project's proposal, newest first.
        Task<List<Proposal>> GetVersionsAsync(int projectId);

        // The version before this one, or null for the first version.
        Task<Proposal?> GetPreviousVersionAsync(Proposal proposal);
        Task<int?> GetNewerVersionIdAsync(Proposal proposal);
        ProposalReview? GetRevisionRequest(Proposal? proposal);
        RevisionNoteViewModel? BuildRevisionNote(Proposal? previous, Proposal current);

        // These return an error message, or null when the change was saved.
        Task<string?> CreateDraftAsync(ProjectTeam team, ProposalFormViewModel model);
        Task<string?> UpdateDraftAsync(Proposal proposal, ProposalFormViewModel model);
        Task<string?> CreateRevisionAsync(Proposal oldVersion, ProposalFormViewModel model);
        Task<string?> SubmitAsync(Proposal proposal, string userId);
    }
}
