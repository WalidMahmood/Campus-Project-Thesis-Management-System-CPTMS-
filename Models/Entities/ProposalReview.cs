using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CPTMS.Models.Entities
{
    // One row per decision. Rows are only added, never edited, so the history stays complete.
    public class ProposalReview
    {
        [Key]
        public int ReviewId { get; set; }

        public int ProposalId { get; set; }
        [ForeignKey("ProposalId")]
        public virtual Proposal? Proposal { get; set; }

        [Required]
        public string ReviewerId { get; set; } = string.Empty;
        [ForeignKey("ReviewerId")]
        public virtual ApplicationUser? Reviewer { get; set; }

        [Required]
        [StringLength(30)]
        public string Stage { get; set; } = string.Empty; // Supervisor or Department

        [Required]
        [StringLength(30)]
        public string Decision { get; set; } = string.Empty; // Approved, RevisionRequested, Rejected

        [StringLength(2000)]
        public string? Feedback { get; set; }

        // Comma-separated section names, used when a revision is requested.
        [StringLength(300)]
        public string? SectionsToChange { get; set; }

        public DateTime ReviewedAt { get; set; } = DateTime.UtcNow;
    }

    // Values stored in Proposal.DecisionStatus.
    public static class ProposalStatuses
    {
        public const string Draft = "Draft";
        public const string SupervisorReview = "SupervisorReview";
        public const string DepartmentReview = "DepartmentReview";
        public const string RevisionRequested = "RevisionRequested";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
    }

    public static class ReviewStages
    {
        public const string Supervisor = "Supervisor";
        public const string Department = "Department";
    }
}
