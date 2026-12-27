using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CPTMS.Models.Entities
{
    public class Project
    {
        [Key]
        public int ProjectId { get; set; }

        public int TeamId { get; set; }
        [ForeignKey("TeamId")]
        public virtual ProjectTeam? Team { get; set; }

        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Type { get; set; } = "Project"; // Project or Thesis

        public string Status { get; set; } = "Draft"; // Draft, Submitted, UnderReview, Approved, InProgress, Completed, Archived

        public string? SupervisorId { get; set; }
        [ForeignKey("SupervisorId")]
        public virtual ApplicationUser? Supervisor { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public virtual ICollection<Proposal> Proposals { get; set; } = new List<Proposal>();
        public virtual ICollection<Milestone> Milestones { get; set; } = new List<Milestone>();
    }

    public class Proposal
    {
        [Key]
        public int ProposalId { get; set; }

        public int ProjectId { get; set; }
        [ForeignKey("ProjectId")]
        public virtual Project? Project { get; set; }

        public int VersionNo { get; set; } = 1;

        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(2000)]
        public string Abstract { get; set; } = string.Empty;

        [Required]
        public string ProblemStatement { get; set; } = string.Empty;

        [Required]
        public string Objectives { get; set; } = string.Empty;

        public string Methodology { get; set; } = string.Empty;

        public string ExpectedOutcomes { get; set; } = string.Empty;

        public string TechnologyStack { get; set; } = string.Empty;

        // Names and IDs of the members on the day it was submitted.
        [StringLength(1000)]
        public string? TeamDetails { get; set; }

        // What the team changed after a revision request.
        [StringLength(2000)]
        public string? ResponseToFeedback { get; set; }

        [Required]
        [StringLength(30)]
        public string DecisionStatus { get; set; } = ProposalStatuses.Draft;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? SubmittedAt { get; set; }

        public string? SubmittedById { get; set; }
        [ForeignKey("SubmittedById")]
        public virtual ApplicationUser? SubmittedBy { get; set; }

        public virtual ICollection<ProposalReview> Reviews { get; set; } = new List<ProposalReview>();
    }

    public class Milestone
    {
        [Key]
        public int MilestoneId { get; set; }

        public int ProjectId { get; set; }
        [ForeignKey("ProjectId")]
        public virtual Project? Project { get; set; }

        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        [StringLength(300)]
        public string? ExpectedDeliverable { get; set; }

        public DateTime DueDate { get; set; }

        public string Status { get; set; } = MilestoneStatuses.Pending;

        // This milestone cannot start until the one it depends on is completed.
        public int? DependsOnMilestoneId { get; set; }
        [ForeignKey("DependsOnMilestoneId")]
        public virtual Milestone? DependsOn { get; set; }

        // Set while the team is stuck on something outside the plan.
        [StringLength(500)]
        public string? BlockerReason { get; set; }

        public DateTime? BlockerReportedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? SubmittedAt { get; set; }

        public DateTime? CompletedAt { get; set; }
    }
}
