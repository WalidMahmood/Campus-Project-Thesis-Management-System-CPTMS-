using CPTMS.Models.Entities;

namespace CPTMS.Models.ViewModels
{
    // Calculated groups. Overdue and blocked are never saved to the database.
    public static class ProgressGroups
    {
        public const string Completed = "Completed";
        public const string AwaitingReview = "Awaiting review";
        public const string Overdue = "Overdue";
        public const string Blocked = "Blocked";
        public const string InProgress = "In progress";
        public const string Pending = "Pending";
    }

    // Project-level summaries, checked in this order until one matches.
    public static class ProgressSummaries
    {
        public const string NoPlanYet = "No plan yet";
        public const string Complete = "Complete";
        public const string AtRisk = "At risk";
        public const string Blocked = "Blocked";
        public const string OnTrack = "On track";

        public static readonly string[] All =
        {
            NoPlanYet, Complete, AtRisk, Blocked, OnTrack
        };
    }

    public class ProgressIndexViewModel
    {
        public List<ProgressProjectRowViewModel> Projects { get; set; } = new();
        public string? StudentMessage { get; set; }
        public string? SelectedSummary { get; set; }
        public bool CanFilter { get; set; }
    }

    public class ProgressProjectRowViewModel
    {
        public int ProjectId { get; set; }
        public string ProjectTitle { get; set; } = string.Empty;
        public string ProjectType { get; set; } = "Project";
        public string TeamName { get; set; } = string.Empty;
        public string ProjectStatus { get; set; } = string.Empty;
        public string? SupervisorName { get; set; }
        public ProgressSnapshotViewModel Progress { get; set; } = new();
    }

    public class ProgressSnapshotViewModel
    {
        public List<ProgressMilestoneItemViewModel> Milestones { get; set; } = new();
        public int CompletedCount { get; set; }
        public int AwaitingReviewCount { get; set; }
        public int OverdueCount { get; set; }
        public int BlockedCount { get; set; }
        public int InProgressCount { get; set; }
        public int PendingCount { get; set; }
        public string Summary { get; set; } = ProgressSummaries.NoPlanYet;

        public int TotalCount =>
            CompletedCount + AwaitingReviewCount + OverdueCount + BlockedCount + InProgressCount + PendingCount;

        public int CompletionPercent => TotalCount == 0
            ? 0
            : (int)Math.Round(CompletedCount * 100.0 / TotalCount, MidpointRounding.AwayFromZero);

        public string SummaryBadgeClass
        {
            get
            {
                if (Summary == ProgressSummaries.AtRisk) return "bg-danger-subtle text-danger-emphasis";
                if (Summary == ProgressSummaries.Blocked) return "bg-warning-subtle text-warning-emphasis";
                if (Summary == ProgressSummaries.OnTrack) return "bg-info-subtle text-info-emphasis";
                if (Summary == ProgressSummaries.Complete) return "bg-success-subtle text-success-emphasis";
                return "bg-secondary-subtle text-secondary-emphasis";
            }
        }
    }

    public class ProgressMilestoneItemViewModel
    {
        public int MilestoneId { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime DueDate { get; set; }
        public string Status { get; set; } = MilestoneStatuses.Pending;
        public int? DependsOnMilestoneId { get; set; }
        public string? DependsOnTitle { get; set; }
        public string? BlockerReason { get; set; }
        public DateTime? BlockerReportedAt { get; set; }
        public string Group { get; set; } = ProgressGroups.Pending;
        public string? Reason { get; set; }

        public bool CanReportBlocker { get; set; }
        public bool CanResolveBlocker { get; set; }

        public string DueDateLabel => DueDate.ToString("dd MMM yyyy");

        public string StatusLabel => Status == MilestoneStatuses.InProgress ? "In progress" : Status;

        public string GroupBadgeClass
        {
            get
            {
                if (Group == ProgressGroups.Completed) return "bg-success-subtle text-success-emphasis";
                if (Group == ProgressGroups.AwaitingReview) return "bg-primary-subtle text-primary-emphasis";
                if (Group == ProgressGroups.Overdue) return "bg-danger-subtle text-danger-emphasis";
                if (Group == ProgressGroups.Blocked) return "bg-warning-subtle text-warning-emphasis";
                if (Group == ProgressGroups.InProgress) return "bg-info-subtle text-info-emphasis";
                return "bg-secondary-subtle text-secondary-emphasis";
            }
        }

        public bool HasOpenBlocker => !string.IsNullOrWhiteSpace(BlockerReason);

        public bool IsBlockedByOwnBlocker =>
            Group == ProgressGroups.Blocked && HasOpenBlocker;

        public string? BlockerReportedLabel => BlockerReportedAt?.ToString("dd MMM yyyy");
    }

    public class ProgressDetailsViewModel
    {
        public int ProjectId { get; set; }
        public string ProjectTitle { get; set; } = string.Empty;
        public string ProjectType { get; set; } = "Project";
        public string TeamName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string ProjectStatus { get; set; } = ProjectStatuses.Draft;
        public string? SupervisorName { get; set; }
        public bool IsAcceptedMember { get; set; }
        public bool IsLeader { get; set; }
        public bool IsSupervisor { get; set; }
        public bool IsCoordinatorOrAdmin { get; set; }
        public ProgressSnapshotViewModel Progress { get; set; } = new();

        public bool ShowBackToProgress => IsCoordinatorOrAdmin || IsSupervisor;
    }

    public class ReportBlockerViewModel
    {
        public int MilestoneId { get; set; }
        public string? Reason { get; set; }
    }

    public class ResolveBlockerViewModel
    {
        public int MilestoneId { get; set; }
    }
}
