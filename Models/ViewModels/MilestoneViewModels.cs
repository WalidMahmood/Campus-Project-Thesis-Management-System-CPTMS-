using System.ComponentModel.DataAnnotations;
using CPTMS.Models.Entities;

namespace CPTMS.Models.ViewModels
{
    public class MilestoneIndexViewModel
    {
        public List<MilestoneProjectRowViewModel> Projects { get; set; } = new();
        public string? StudentMessage { get; set; }
    }

    public class MilestoneProjectRowViewModel
    {
        public int ProjectId { get; set; }
        public string ProjectTitle { get; set; } = string.Empty;
        public string ProjectType { get; set; } = "Project";
        public string TeamName { get; set; } = string.Empty;
        public string ProjectStatus { get; set; } = string.Empty;
        public string? SupervisorName { get; set; }
        public int MilestoneCount { get; set; }
        public int CompletedCount { get; set; }

        public string ProgressLabel => MilestoneCount == 0
            ? "No milestones yet"
            : $"{CompletedCount} of {MilestoneCount} completed";
    }

    public class MilestonePlanViewModel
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
        public bool CanEditPlan { get; set; }
        public string? PlanMessage { get; set; }
        public List<MilestonePlanItemViewModel> Milestones { get; set; } = new();
    }

    public class MilestonePlanItemViewModel
    {
        public int MilestoneId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ExpectedDeliverable { get; set; }
        public DateTime DueDate { get; set; }
        public string Status { get; set; } = MilestoneStatuses.Pending;
        public int? DependsOnMilestoneId { get; set; }
        public string? DependsOnTitle { get; set; }
        public string? BlockerReason { get; set; }
        public DateTime? BlockerReportedAt { get; set; }

        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
        public string? DeleteBlockedReason { get; set; }
        public bool CanStart { get; set; }
        public string? CannotStartReason { get; set; }
        public bool CanSubmit { get; set; }
        public string? CannotSubmitReason { get; set; }
        public bool CanComplete { get; set; }
        public bool CanSendBack { get; set; }

        public string DueDateLabel => DueDate.ToString("dd MMM yyyy");

        public string StatusLabel => Status == MilestoneStatuses.InProgress ? "In progress" : Status;

        public string StatusBadgeClass
        {
            get
            {
                if (Status == MilestoneStatuses.Completed) return "bg-success-subtle text-success-emphasis";
                if (Status == MilestoneStatuses.Submitted) return "bg-primary-subtle text-primary-emphasis";
                if (Status == MilestoneStatuses.InProgress) return "bg-info-subtle text-info-emphasis";
                return "bg-warning-subtle text-warning-emphasis";
            }
        }
    }

    public class MilestoneFormViewModel
    {
        public int ProjectId { get; set; }
        public int? MilestoneId { get; set; }
        public string ProjectTitle { get; set; } = string.Empty;
        public string ProjectStatus { get; set; } = string.Empty;
        public string? MilestoneStatus { get; set; }
        public bool CanChangeDependency { get; set; } = true;
        public string? CurrentDependencyTitle { get; set; }
        public List<MilestoneOptionViewModel> DependencyOptions { get; set; } = new();

        [Required(ErrorMessage = "Title is required.")]
        [StringLength(150, ErrorMessage = "Title cannot exceed 150 characters.")]
        [Display(Name = "Title")]
        public string Title { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "Description cannot exceed 1000 characters.")]
        [Display(Name = "Description (optional)")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Expected deliverable is required.")]
        [StringLength(300, ErrorMessage = "Expected deliverable cannot exceed 300 characters.")]
        [Display(Name = "Expected deliverable")]
        public string? ExpectedDeliverable { get; set; }

        [Required(ErrorMessage = "Due date is required.")]
        [DataType(DataType.Date)]
        [Display(Name = "Due date")]
        public DateTime? DueDate { get; set; }

        [Display(Name = "Depends on")]
        public int? DependsOnMilestoneId { get; set; }
    }

    public class MilestoneOptionViewModel
    {
        public int MilestoneId { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime DueDate { get; set; }

        public string Label => $"{Title} ({DueDate:dd MMM yyyy})";
    }

    public class MilestoneStatusChangeViewModel
    {
        [Range(1, int.MaxValue)]
        public int MilestoneId { get; set; }

        [Required]
        public string NewStatus { get; set; } = string.Empty;
    }
}
