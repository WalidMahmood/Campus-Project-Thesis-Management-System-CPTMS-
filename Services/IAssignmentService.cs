using CPTMS.Models.ViewModels;

namespace CPTMS.Services
{
    public interface IAssignmentService
    {
        // Returns null when the choices were saved, or a clear error message when a rule failed.
        Task<string?> SavePreferencesAsync(int teamId, string studentId, List<SupervisorChoiceInput> choices);

        // Returns null when the supervisor was assigned, or a clear error message when a rule failed.
        Task<string?> AssignAsync(
            int teamId,
            string supervisorId,
            string coordinatorId,
            string? decisionNote,
            bool conditionsChecked);
    }
}
