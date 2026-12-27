using CPTMS.Models.Entities;

namespace CPTMS.Services
{
    public interface IProjectService
    {
        // Returns the team's project, creating a Draft one the first time it is needed.
        // Throws InvalidOperationException if the team does not exist or is not approved.
        Task<Project> GetOrCreateForTeamAsync(int teamId);
    }
}
