using CPTMS.Models.ViewModels;

namespace CPTMS.Services
{
    public interface IMilestoneService
    {
        // Returns null when the milestone was created, or a clear error message when a rule failed.
        Task<string?> CreateAsync(int projectId, MilestoneFormViewModel model);

        // Returns null when the milestone was updated, or a clear error message when a rule failed.
        Task<string?> EditAsync(int milestoneId, MilestoneFormViewModel model);

        // Returns null when the milestone was deleted, or a clear error message when a rule failed.
        Task<string?> DeleteAsync(int milestoneId);

        // Returns null when the status changed, or a clear error message when a rule failed.
        Task<string?> ChangeStatusAsync(int milestoneId, string newStatus);
    }
}
