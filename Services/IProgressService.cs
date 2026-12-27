using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;

namespace CPTMS.Services
{
    public interface IProgressService
    {
        // Groups are calculated in memory from the milestones and are never saved.
        ProgressSnapshotViewModel Calculate(IEnumerable<Milestone> milestones, DateTime today);

        Task<string?> ReportBlockerAsync(int milestoneId, string? reason);

        Task<string?> ResolveBlockerAsync(int milestoneId);
    }
}
