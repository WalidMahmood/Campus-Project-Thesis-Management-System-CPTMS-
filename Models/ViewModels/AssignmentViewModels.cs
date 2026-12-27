using System.ComponentModel.DataAnnotations;

namespace CPTMS.Models.ViewModels
{
    public class AssignmentsIndexViewModel
    {
        public string Filter { get; set; } = "all";
        public List<AssignmentTeamRowViewModel> Teams { get; set; } = new();
        public int AllCount { get; set; }
        public int NeedsSupervisorCount { get; set; }
        public int AssignedCount { get; set; }
    }

    public class AssignmentTeamRowViewModel
    {
        public int TeamId { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string ProjectType { get; set; } = "Project";
        public string LeaderName { get; set; } = "Unassigned";
        public int AcceptedMemberCount { get; set; }
        public string? ProjectTitle { get; set; }
        public string? ProjectStatus { get; set; }
        public string? SupervisorName { get; set; }
        public int PreferenceCount { get; set; }
        public bool NeedsSupervisor => string.IsNullOrWhiteSpace(SupervisorName);

        public string AcceptedMembersLabel => AcceptedMemberCount == 1
            ? "1 accepted member"
            : $"{AcceptedMemberCount} accepted members";

        public string PreferenceCountLabel => PreferenceCount == 1
            ? "1 choice"
            : $"{PreferenceCount} choices";
    }

    public class MyPreferencesViewModel
    {
        public bool HasAcceptedTeam { get; set; }
        public bool IsTeamApproved { get; set; }
        public int TeamId { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string ProjectType { get; set; } = "Project";
        public bool IsLeader { get; set; }
        public bool IsLocked { get; set; }
        public string? CurrentSupervisorName { get; set; }
        public List<PreferenceItemViewModel> SavedChoices { get; set; } = new();
        public List<SupervisorOptionViewModel> SupervisorOptions { get; set; } = new();

        [Required(ErrorMessage = "Choose a first-choice supervisor.")]
        [Display(Name = "1st choice")]
        public string? Choice1Id { get; set; }

        [StringLength(300, ErrorMessage = "Reason cannot exceed 300 characters.")]
        [Display(Name = "Reason for 1st choice (optional)")]
        public string? Reason1 { get; set; }

        [Display(Name = "2nd choice (optional)")]
        public string? Choice2Id { get; set; }

        [StringLength(300, ErrorMessage = "Reason cannot exceed 300 characters.")]
        [Display(Name = "Reason for 2nd choice (optional)")]
        public string? Reason2 { get; set; }

        [Display(Name = "3rd choice (optional)")]
        public string? Choice3Id { get; set; }

        [StringLength(300, ErrorMessage = "Reason cannot exceed 300 characters.")]
        [Display(Name = "Reason for 3rd choice (optional)")]
        public string? Reason3 { get; set; }
    }

    public class PreferenceItemViewModel
    {
        public int Rank { get; set; }
        public string SupervisorId { get; set; } = string.Empty;
        public string SupervisorName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string ResearchInterests { get; set; } = string.Empty;
        public string? EligibilityConditions { get; set; }
        public string? Reason { get; set; }
        public int CurrentLoad { get; set; }
        public int UsableMaximum { get; set; }
        public bool IsFull => CurrentLoad >= UsableMaximum;

        public string RankLabel
        {
            get
            {
                if (Rank == 1) return "1st choice";
                if (Rank == 2) return "2nd choice";
                if (Rank == 3) return "3rd choice";
                return $"Choice {Rank}";
            }
        }
    }

    public class SupervisorOptionViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? Designation { get; set; }
        public string Department { get; set; } = string.Empty;
        public string ResearchInterests { get; set; } = string.Empty;
        public string? EligibilityConditions { get; set; }
        public int CurrentLoad { get; set; }
        public int DeclaredMaximum { get; set; }
        public int ApprovedLimit { get; set; }
        public int PreferenceRank { get; set; }

        // The usable maximum is the lower of the declared load and the approved ceiling.
        public int UsableMaximum => Math.Min(DeclaredMaximum, ApprovedLimit);

        public bool IsFull => CurrentLoad >= DeclaredMaximum || CurrentLoad >= ApprovedLimit;

        public int RemainingSlots => Math.Max(0, UsableMaximum - CurrentLoad);

        public bool IsInTeamChoices => PreferenceRank > 0;

        public string PreferenceLabel
        {
            get
            {
                if (PreferenceRank == 1) return "1st choice";
                if (PreferenceRank == 2) return "2nd choice";
                if (PreferenceRank == 3) return "3rd choice";
                return string.Empty;
            }
        }

        public string SelectLabel
        {
            get
            {
                string label = $"{FullName} ({CurrentLoad} of {UsableMaximum} slots)";
                if (IsFull)
                {
                    label += " - Currently full";
                }
                return label;
            }
        }
    }

    public class AssignSupervisorViewModel
    {
        public int TeamId { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string ProjectType { get; set; } = "Project";
        public string? Description { get; set; }
        public string LeaderName { get; set; } = "Unassigned";
        public List<string> AcceptedMemberNames { get; set; } = new();
        public EligibilityCheckResult Eligibility { get; set; } = new();

        public string? ProjectTitle { get; set; }
        public string? ProjectStatus { get; set; }
        public string? CurrentSupervisorId { get; set; }
        public string? CurrentSupervisorName { get; set; }
        public bool HasCurrentSupervisor => !string.IsNullOrWhiteSpace(CurrentSupervisorName);

        public List<PreferenceItemViewModel> SavedChoices { get; set; } = new();
        public List<SupervisorOptionViewModel> SupervisorOptions { get; set; } = new();

        [Required(ErrorMessage = "Choose a supervisor.")]
        [Display(Name = "Supervisor")]
        public string? SupervisorId { get; set; }

        [StringLength(500, ErrorMessage = "Decision note cannot exceed 500 characters.")]
        [Display(Name = "Decision note")]
        public string? DecisionNote { get; set; }

        [Display(Name = "I have checked this supervisor's conditions")]
        public bool ConditionsChecked { get; set; }
    }

    public class SupervisedAssignmentsViewModel
    {
        public List<SupervisedTeamItemViewModel> Teams { get; set; } = new();
    }

    public class SupervisedTeamItemViewModel
    {
        public int TeamId { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public string ProjectTitle { get; set; } = string.Empty;
        public string ProjectType { get; set; } = "Project";
        public string ProjectStatus { get; set; } = "Draft";
        public string Department { get; set; } = string.Empty;
        public List<string> MemberNames { get; set; } = new();
        public DateTime? AssignedAt { get; set; }
    }

    public class SupervisorChoiceInput
    {
        public string SupervisorId { get; set; } = string.Empty;
        public string? Reason { get; set; }
    }
}
