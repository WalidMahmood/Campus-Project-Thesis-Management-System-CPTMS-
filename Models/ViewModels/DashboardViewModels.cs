using CPTMS.Models.Entities;

namespace CPTMS.Models.ViewModels
{
    // What a signed-in user sees first. Students get steps, staff get waiting items and projects.
    public class DashboardViewModel
    {
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;

        public NextStepViewModel? NextStep { get; set; }
        public List<DashboardStepViewModel> Steps { get; set; } = new();

        public List<WaitingItemViewModel> Waiting { get; set; } = new();
        public List<DashboardProjectViewModel> Projects { get; set; } = new();

        public List<Notification> Updates { get; set; } = new();
    }

    public class NextStepViewModel
    {
        public string Text { get; set; } = string.Empty;
        public string ButtonText { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;

        // True when the user can do something now, false when they are waiting for someone else.
        public bool IsYourTurn { get; set; }
    }

    public class DashboardStepViewModel
    {
        public string Title { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public bool IsDone { get; set; }
        public bool IsCurrent { get; set; }
    }

    public class WaitingItemViewModel
    {
        public string Title { get; set; } = string.Empty;
        public int Count { get; set; }
        public string Url { get; set; } = string.Empty;
    }

    public class DashboardProjectViewModel
    {
        public int ProjectId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string TeamName { get; set; } = string.Empty;
        public string SupervisorName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public ProgressSnapshotViewModel Progress { get; set; } = new();
    }
}
