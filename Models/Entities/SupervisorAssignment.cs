using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CPTMS.Models.Entities
{
    // A supervisor a team would like to work with. Rank 1 is the first choice.
    public class SupervisorPreference
    {
        [Key]
        public int PreferenceId { get; set; }

        public int TeamId { get; set; }
        [ForeignKey("TeamId")]
        public virtual ProjectTeam? Team { get; set; }

        [Required]
        public string SupervisorId { get; set; } = string.Empty;
        [ForeignKey("SupervisorId")]
        public virtual ApplicationUser? Supervisor { get; set; }

        [Range(1, 3)]
        public int Rank { get; set; } = 1;

        [StringLength(300)]
        public string? Reason { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    // One row per coordinator decision. The open row (EndedAt == null) is the current assignment.
    public class SupervisorAssignment
    {
        [Key]
        public int AssignmentId { get; set; }

        public int ProjectId { get; set; }
        [ForeignKey("ProjectId")]
        public virtual Project? Project { get; set; }

        [Required]
        public string SupervisorId { get; set; } = string.Empty;
        [ForeignKey("SupervisorId")]
        public virtual ApplicationUser? Supervisor { get; set; }

        [Required]
        public string AssignedById { get; set; } = string.Empty;
        [ForeignKey("AssignedById")]
        public virtual ApplicationUser? AssignedBy { get; set; }

        [StringLength(500)]
        public string? DecisionNote { get; set; }

        public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

        public DateTime? EndedAt { get; set; }
    }
}
