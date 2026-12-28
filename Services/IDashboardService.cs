using CPTMS.Models.ViewModels;

namespace CPTMS.Services
{
    public interface IDashboardService
    {
        Task<DashboardViewModel> GetForStudentAsync(string userId);

        Task<DashboardViewModel> GetForSupervisorAsync(string userId);

        Task<DashboardViewModel> GetForCoordinatorAsync(string userId);
    }
}
