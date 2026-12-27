using CPTMS.Data;
using CPTMS.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Services
{
    public class ProjectService : IProjectService
    {
        private readonly ApplicationDbContext _context;

        public ProjectService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<Project> GetOrCreateForTeamAsync(int teamId)
        {
            var existing = await _context.Projects.FirstOrDefaultAsync(p => p.TeamId == teamId);
            if (existing != null)
            {
                return existing;
            }

            var team = await _context.ProjectTeams.FirstOrDefaultAsync(t => t.TeamId == teamId);
            if (team == null || !team.IsApproved)
            {
                throw new InvalidOperationException("A project can only be opened for an approved team.");
            }

            var project = new Project
            {
                TeamId = team.TeamId,
                Title = $"{team.Name} (title pending)",
                Type = team.ProjectType,
                Status = ProjectStatuses.Draft
            };

            _context.Projects.Add(project);
            await _context.SaveChangesAsync();
            return project;
        }
    }
}
