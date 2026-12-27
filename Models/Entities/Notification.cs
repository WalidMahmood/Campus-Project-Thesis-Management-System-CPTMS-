using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CPTMS.Models.Entities
{
    public class Notification
    {
        [Key]
        public int NotificationId { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;
        [ForeignKey("UserId")]
        public virtual ApplicationUser? User { get; set; }

        [Required]
        [StringLength(40)]
        public string Type { get; set; } = NotificationTypes.Milestone;

        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string Message { get; set; } = string.Empty;

        [StringLength(300)]
        public string? LinkUrl { get; set; }

        // Unique per user when set, so a repeated reminder is stored only once.
        [StringLength(150)]
        public string? DedupeKey { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ReadAt { get; set; }
    }

    public static class NotificationTypes
    {
        public const string Assignment = "Assignment";
        public const string ReviewDecision = "ReviewDecision";
        public const string RevisionRequested = "RevisionRequested";
        public const string Milestone = "Milestone";
        public const string Deadline = "Deadline";
        public const string Overdue = "Overdue";
    }
}
