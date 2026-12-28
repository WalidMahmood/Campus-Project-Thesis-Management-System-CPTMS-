using CPTMS.Data;
using CPTMS.Models.Entities;
using CPTMS.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CPTMS.Services
{
    // Only reads data. It never changes anything.
    public class DashboardService : IDashboardService
    {
        private readonly ApplicationDbContext _context;
        private readonly IProgressService _progressService;
        private readonly IProposalReviewService _reviewService;

        public DashboardService(
            ApplicationDbContext context,
            IProgressService progressService,
            IProposalReviewService reviewService)
        {
            _context = context;
            _progressService = progressService;
            _reviewService = reviewService;
        }

        public async Task<DashboardViewModel> GetForStudentAsync(string userId)
        {
            var memberships = await _context.TeamMemberships
                .AsNoTracking()
                .Include(m => m.Team)
                .Where(m => m.StudentId == userId)
                .ToListAsync();

            var membership = memberships.FirstOrDefault(m => m.Status == "Accepted");
            var team = membership?.Team;
            bool isLeader = membership?.MembershipRole == "Leader";

            Project? project = null;
            bool hasChoices = false;
            if (team != null)
            {
                project = await _context.Projects
                    .AsNoTracking()
                    .Include(p => p.Supervisor)
                    .Include(p => p.Proposals)
                    .Include(p => p.Milestones)
                    .FirstOrDefaultAsync(p => p.TeamId == team.TeamId);
                hasChoices = await _context.SupervisorPreferences.AnyAsync(p => p.TeamId == team.TeamId);
            }

            var proposal = project?.Proposals.OrderByDescending(p => p.VersionNo).FirstOrDefault();

            var model = new DashboardViewModel
            {
                Title = proposal?.Title ?? team?.Name ?? "Start your project",
                Subtitle = team == null
                    ? "You are not in a team yet."
                    : $"{team.Name}, supervisor: {project?.Supervisor?.FullName ?? "not assigned yet"}",
                Steps = BuildSteps(team, project, proposal),
                Updates = await GetUpdatesAsync(userId)
            };

            if (team == null)
            {
                model.NextStep = GetTeamStep(memberships);
            }
            else if (!team.IsApproved)
            {
                model.NextStep = Wait("The coordinator needs to approve your team.", "Open team", $"/Teams/Details/{team.TeamId}");
            }
            else if (project?.SupervisorId == null)
            {
                model.NextStep = GetSupervisorStep(isLeader, hasChoices);
            }
            else if (proposal?.DecisionStatus != ProposalStatuses.Approved)
            {
                model.NextStep = GetProposalStep(proposal, isLeader);
            }
            else
            {
                model.NextStep = GetStageStep(project);
            }

            return model;
        }

        public async Task<DashboardViewModel> GetForSupervisorAsync(string userId)
        {
            var projects = await GetProjectsAsync(userId);
            var milestones = projects.SelectMany(p => p.Milestones).ToList();

            return new DashboardViewModel
            {
                Title = "Your supervision",
                Subtitle = "What needs your decision, and how your teams are doing.",
                Waiting = new List<WaitingItemViewModel>
                {
                    new() { Title = "Proposals to review", Count = await _reviewService.CountWaitingAsync(userId, false), Url = "/ProposalReviews" },
                    new() { Title = "Stages to check", Count = milestones.Count(m => m.Status == MilestoneStatuses.Submitted), Url = "/Milestones" },
                    new() { Title = "Blocked stages", Count = milestones.Count(m => !string.IsNullOrWhiteSpace(m.BlockerReason)), Url = "/Progress" }
                },
                Projects = BuildProjectRows(projects),
                Updates = await GetUpdatesAsync(userId)
            };
        }

        public async Task<DashboardViewModel> GetForCoordinatorAsync(string userId)
        {
            int teamsToApprove = await _context.ProjectTeams
                .CountAsync(t => !t.IsApproved && t.Members.Any(m => m.Status == "Accepted"));

            int teamsWithoutSupervisor = await _context.ProjectTeams
                .CountAsync(t => t.IsApproved && !t.Projects.Any(p => p.SupervisorId != null));

            return new DashboardViewModel
            {
                Title = "Department overview",
                Subtitle = "What needs your decision, and how every project is doing.",
                Waiting = new List<WaitingItemViewModel>
                {
                    new() { Title = "Teams to approve", Count = teamsToApprove, Url = "/Teams" },
                    new() { Title = "Teams without a supervisor", Count = teamsWithoutSupervisor, Url = "/Assignments?filter=needs" },
                    new() { Title = "Proposals to review", Count = await _reviewService.CountWaitingAsync(userId, true), Url = "/ProposalReviews" }
                },
                Projects = BuildProjectRows(await GetProjectsAsync(null)),
                Updates = await GetUpdatesAsync(userId)
            };
        }

        // The six steps every team goes through: team, supervisor, proposal and the three stages.
        private static List<DashboardStepViewModel> BuildSteps(ProjectTeam? team, Project? project, Proposal? proposal)
        {
            var steps = new List<DashboardStepViewModel>
            {
                new()
                {
                    Title = "Team",
                    Status = team == null ? "Not started" : team.IsApproved ? "Approved" : "Waiting for approval",
                    IsDone = team != null && team.IsApproved,
                    Url = team == null ? "/Teams" : $"/Teams/Details/{team.TeamId}"
                },
                new()
                {
                    Title = "Supervisor",
                    Status = project?.SupervisorId == null ? "Not assigned" : "Assigned",
                    IsDone = project?.SupervisorId != null,
                    Url = "/Assignments"
                },
                new()
                {
                    Title = "Proposal",
                    Status = proposal == null ? "Not started" : ProposalStatuses.GetLabel(proposal.DecisionStatus),
                    IsDone = proposal?.DecisionStatus == ProposalStatuses.Approved,
                    Url = proposal == null ? "/Proposals" : $"/Proposals/Details/{proposal.ProposalId}"
                }
            };

            foreach (var title in ProjectStages.Titles)
            {
                var stage = project?.Milestones.FirstOrDefault(m => m.Title == title);
                string status = "Not started";
                if (stage != null && !string.IsNullOrWhiteSpace(stage.BlockerReason))
                {
                    status = "Blocked";
                }
                else if (stage != null && stage.Status != MilestoneStatuses.Pending)
                {
                    status = MilestoneStatuses.GetLabel(stage.Status);
                }

                steps.Add(new DashboardStepViewModel
                {
                    Title = title,
                    Status = status,
                    IsDone = stage?.Status == MilestoneStatuses.Completed,
                    Url = "/Milestones"
                });
            }

            // The first step that is not finished is where the team is now.
            var current = steps.FirstOrDefault(s => !s.IsDone);
            if (current != null)
            {
                current.IsCurrent = true;
            }
            return steps;
        }

        private static NextStepViewModel GetTeamStep(List<TeamMembership> memberships)
        {
            if (memberships.Any(m => m.Status == "Invited"))
            {
                return Act("You have a team invitation. Accept or decline it.", "See invitation", "/Teams");
            }
            if (memberships.Any(m => m.Status == "Requested"))
            {
                return Wait("The team leader needs to answer your request to join.", "Open teams", "/Teams");
            }
            return Act("Create a team or join one.", "Go to teams", "/Teams");
        }

        private static NextStepViewModel GetSupervisorStep(bool isLeader, bool hasChoices)
        {
            if (hasChoices)
            {
                return Wait("The coordinator needs to assign your supervisor.", "See your choices", "/Assignments");
            }
            if (isLeader)
            {
                return Act("Choose the supervisors your team would like.", "Choose supervisors", "/Assignments");
            }
            return Wait("Your team leader needs to choose supervisors.", "Open supervisors", "/Assignments");
        }

        private static NextStepViewModel GetProposalStep(Proposal? proposal, bool isLeader)
        {
            if (proposal == null || proposal.DecisionStatus == ProposalStatuses.Rejected)
            {
                string text = proposal == null ? "Write your project proposal." : "Your proposal was rejected. Read why, then write a new one.";
                return isLeader
                    ? Act(text, "Open proposals", "/Proposals")
                    : Wait("Your team leader needs to write the proposal.", "Open proposals", "/Proposals");
            }

            string url = $"/Proposals/Details/{proposal.ProposalId}";
            if (proposal.DecisionStatus == ProposalStatuses.SupervisorReview)
            {
                return Wait("Your supervisor is reviewing the proposal.", "Open proposal", url);
            }
            if (proposal.DecisionStatus == ProposalStatuses.DepartmentReview)
            {
                return Wait("Your supervisor approved it. The department is reviewing it now.", "Open proposal", url);
            }
            if (!isLeader)
            {
                return Wait("Your team leader needs to finish and submit the proposal.", "Open proposal", url);
            }
            if (proposal.DecisionStatus == ProposalStatuses.RevisionRequested)
            {
                return Act("A reviewer asked for changes. Fix them and send a new version.", "See the feedback", url);
            }
            return Act("Finish your proposal draft and submit it.", "Open draft", url);
        }

        private static NextStepViewModel GetStageStep(Project project)
        {
            var milestones = project.Milestones.OrderBy(m => m.DueDate).ToList();
            string planUrl = $"/Milestones/Plan/{project.ProjectId}";
            string progressUrl = $"/Progress/Details/{project.ProjectId}";

            var blocked = milestones.FirstOrDefault(m =>
                !string.IsNullOrWhiteSpace(m.BlockerReason) && m.Status != MilestoneStatuses.Completed);
            if (blocked != null)
            {
                return Act($"{blocked.Title} is blocked: {blocked.BlockerReason}", "Open progress", progressUrl);
            }

            var working = milestones.FirstOrDefault(m => m.Status == MilestoneStatuses.InProgress);
            if (working != null)
            {
                return Act($"Work on {working.Title} and submit it by {working.DueDate:dd MMM yyyy}.", "Open milestones", planUrl);
            }

            var submitted = milestones.FirstOrDefault(m => m.Status == MilestoneStatuses.Submitted);
            if (submitted != null)
            {
                return Wait($"Your supervisor is checking {submitted.Title}.", "Open milestones", planUrl);
            }

            var pending = milestones.FirstOrDefault(m => m.Status == MilestoneStatuses.Pending);
            if (pending != null)
            {
                return Act($"Start {pending.Title}. It is due {pending.DueDate:dd MMM yyyy}.", "Open milestones", planUrl);
            }

            return Wait("Every stage is completed. Well done!", "Open milestones", planUrl);
        }

        private static NextStepViewModel Act(string text, string buttonText, string url)
        {
            return new NextStepViewModel { Text = text, ButtonText = buttonText, Url = url, IsYourTurn = true };
        }

        private static NextStepViewModel Wait(string text, string buttonText, string url)
        {
            return new NextStepViewModel { Text = text, ButtonText = buttonText, Url = url, IsYourTurn = false };
        }

        // Pass a supervisor id for their projects only, or null for every project.
        private async Task<List<Project>> GetProjectsAsync(string? supervisorId)
        {
            return await _context.Projects
                .AsNoTracking()
                .Include(p => p.Team)
                .Include(p => p.Supervisor)
                .Include(p => p.Milestones)
                .Where(p => supervisorId == null || p.SupervisorId == supervisorId)
                .OrderBy(p => p.Title)
                .ToListAsync();
        }

        private List<DashboardProjectViewModel> BuildProjectRows(List<Project> projects)
        {
            var rows = new List<DashboardProjectViewModel>();
            foreach (var project in projects)
            {
                rows.Add(new DashboardProjectViewModel
                {
                    ProjectId = project.ProjectId,
                    Title = project.Title,
                    TeamName = project.Team!.Name,
                    SupervisorName = project.Supervisor?.FullName ?? "Not assigned",
                    Status = ProjectStatuses.GetLabel(project.Status),
                    Progress = _progressService.Calculate(project.Milestones, DateTime.Today)
                });
            }
            return rows;
        }

        private async Task<List<Notification>> GetUpdatesAsync(string userId)
        {
            return await _context.Notifications
                .AsNoTracking()
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .Take(5)
                .ToListAsync();
        }
    }
}
